using System.Text.Json;
using System.Text.RegularExpressions;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Integrations.Sms;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Core.Scheduling;

/// <summary>
/// Drives the online scheduling flow (Features/04-online-scheduling.md):
/// slot holds backed by <see cref="ISlotHoldStore"/>/<see cref="ISlotHoldNotifier"/>
/// to prevent double-booking, service-area validation, and a final booking
/// write that lands locally immediately and queues the Markate job write
/// via the outbox — mirroring <c>LeadSubmissionService</c> from Feature 03.
/// </summary>
public class SchedulingService
{
    public const string OutboxMessageType = "crm.create-or-update-job";

    /// <summary>Mirrors <c>AkersSeptics.Jobs.Outbox.SmsSendHandler.Type</c> — kept as a literal here since Core cannot reference Jobs.</summary>
    public const string SmsSendMessageType = "sms.send";

    public static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(10);

    private static readonly Regex PhoneDigits = new("[^0-9]", RegexOptions.Compiled);

    private readonly ISlotHoldStore _slotHoldStore;
    private readonly ISlotHoldNotifier _slotHoldNotifier;
    private readonly IAppointmentStore _appointmentStore;
    private readonly IConsentStore _consentStore;
    private readonly IOutboxStore _outboxStore;
    private readonly IServiceAreaValidator _serviceAreaValidator;
    private readonly SiteOptions _siteOptions;
    private readonly TimeProvider _timeProvider;

    public SchedulingService(
        ISlotHoldStore slotHoldStore,
        ISlotHoldNotifier slotHoldNotifier,
        IAppointmentStore appointmentStore,
        IConsentStore consentStore,
        IOutboxStore outboxStore,
        IServiceAreaValidator serviceAreaValidator,
        IOptions<SiteOptions> siteOptions,
        TimeProvider? timeProvider = null)
    {
        _slotHoldStore = slotHoldStore;
        _slotHoldNotifier = slotHoldNotifier;
        _appointmentStore = appointmentStore;
        _consentStore = consentStore;
        _outboxStore = outboxStore;
        _serviceAreaValidator = serviceAreaValidator;
        _siteOptions = siteOptions.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Holds a time window for ~10 minutes so no other session can book it
    /// while the current customer finishes the flow. Returns a conflict if
    /// another (non-expired) session already holds an overlapping window.
    /// </summary>
    public async Task<SlotHoldResult> HoldSlotAsync(SlotHoldRequest request, CancellationToken cancellationToken = default)
    {
        var hasConflict = await _slotHoldStore.HasConflictingHoldAsync(
            request.ServiceAreaZip,
            request.WindowStart,
            request.WindowEnd,
            request.HolderSessionId,
            cancellationToken);

        if (hasConflict)
        {
            return SlotHoldResult.Conflict("That time window was just taken. Please pick another.");
        }

        var hold = new SlotHold
        {
            ServiceAreaZip = request.ServiceAreaZip,
            WindowStart = request.WindowStart,
            WindowEnd = request.WindowEnd,
            HolderSessionId = request.HolderSessionId,
            ExpiresAt = _timeProvider.GetUtcNow().Add(HoldDuration),
        };

        await _slotHoldStore.AddAsync(hold, cancellationToken);
        await _slotHoldNotifier.NotifySlotHeldAsync(request.ServiceAreaZip, request.WindowStart, request.WindowEnd, cancellationToken);

        return SlotHoldResult.Ok(hold.Id, hold.ExpiresAt);
    }

    /// <summary>Releases a hold early (customer navigated away or picked a different window).</summary>
    public async Task ReleaseHoldAsync(Guid holdId, CancellationToken cancellationToken = default)
    {
        var hold = await _slotHoldStore.GetAsync(holdId, cancellationToken);
        if (hold is null || hold.Released)
        {
            return;
        }

        await _slotHoldStore.ReleaseAsync(holdId, cancellationToken);
        await _slotHoldNotifier.NotifySlotReleasedAsync(hold.ServiceAreaZip, hold.WindowStart, hold.WindowEnd, cancellationToken);
    }

    /// <summary>
    /// Final booking step: re-validates service area and the hold, writes
    /// the appointment locally, and queues the Markate job write via the
    /// outbox. The request is always accepted locally even if Markate is
    /// unreachable (project_start_revised.md Section 5).
    /// </summary>
    public async Task<BookingResult> BookAsync(BookingRequest request, CancellationToken cancellationToken = default)
    {
        var errors = await ValidateAsync(request, cancellationToken);
        if (errors.Count > 0)
        {
            return BookingResult.ValidationFailed(errors);
        }

        var appointment = new Appointment
        {
            ServiceType = request.ServiceType,
            IsEmergency = request.IsEmergency,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Address = request.Address.Trim(),
            ServiceAreaZip = request.ServiceAreaZip.Trim(),
            LidOrPanelLocation = request.AccessQuestions?.LidOrPanelLocation,
            GateCode = request.AccessQuestions?.GateCode,
            HasPets = request.AccessQuestions?.HasPets,
            ParkingNotes = request.AccessQuestions?.ParkingNotes,
            WindowStart = request.WindowStart,
            WindowEnd = request.WindowEnd,
            Name = request.Name.Trim(),
            Phone = NormalizePhone(request.Phone),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Source = request.Source,
        };

        if (request.SmsConsentGiven)
        {
            var consent = new Consent
            {
                Phone = appointment.Phone,
                ConsentText = ConsentLanguage.SmsConsentText,
                Source = request.Source,
                IpAddress = request.IpAddress,
            };
            await _consentStore.AddAsync(consent, cancellationToken);
            appointment.ConsentId = consent.Id;
        }

        // Local write happens first and unconditionally, same pattern as
        // LeadSubmissionService — the booking exists regardless of whether
        // the Markate outbox write below ever succeeds.
        await _appointmentStore.AddAsync(appointment, cancellationToken);

        if (request.HoldId is { } holdId)
        {
            await ReleaseHoldAsync(holdId, cancellationToken);
        }

        await EnqueueJobWriteAsync(appointment, cancellationToken);

        if (request.SmsConsentGiven)
        {
            await EnqueueConfirmationSmsAsync(appointment, cancellationToken);
        }

        return BookingResult.Ok(appointment.Id, BookingConfirmation.Message);
    }

    private async Task EnqueueConfirmationSmsAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        var baseUrl = _siteOptions.BaseUrl.TrimEnd('/');
        var manageUrl = $"{baseUrl}/schedule/manage/{appointment.ManageToken}";
        var icsUrl = $"{baseUrl}/schedule/{appointment.Id}.ics";

        var body = $"Akers Septics: your {FormatServiceType(appointment.ServiceType)} request for " +
                   $"{appointment.WindowStart:ddd M/d h:mm tt} is received. Add to calendar: {icsUrl} " +
                   $"Reschedule/cancel: {manageUrl}. Reply STOP to opt out.";

        await _outboxStore.EnqueueAsync(new OutboxMessage
        {
            MessageType = SmsSendMessageType,
            Payload = JsonSerializer.Serialize(new SmsMessage(appointment.Phone, body)),
            IdempotencyKey = $"appointment:{appointment.Id}:confirmation-sms",
        }, cancellationToken);
    }

    private static string FormatServiceType(SchedulingServiceType serviceType) => serviceType switch
    {
        SchedulingServiceType.RepairDiagnostic => "repair diagnostic visit",
        SchedulingServiceType.MaintenanceContractMeeting => "maintenance contract meeting",
        _ => "appointment",
    };

    /// <summary>Marks an appointment cancelled via its manage-token link (confirmation text). Queues the Markate status update through the outbox.</summary>
    public async Task<bool> CancelAsync(string manageToken, CancellationToken cancellationToken = default)
    {
        var appointment = await _appointmentStore.GetByManageTokenAsync(manageToken, cancellationToken);
        if (appointment is null || appointment.Status == AppointmentStatus.Cancelled)
        {
            return false;
        }

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAt = _timeProvider.GetUtcNow();
        await _appointmentStore.UpdateAsync(appointment, cancellationToken);
        await EnqueueJobWriteAsync(appointment, cancellationToken, suffix: $":cancel:{appointment.CancelledAt:O}");

        return true;
    }

    private async Task EnqueueJobWriteAsync(Appointment appointment, CancellationToken cancellationToken, string suffix = "")
    {
        var crmJob = new CrmJob(
            appointment.MarkateJobId,
            appointment.Phone,
            appointment.ServiceType.ToString(),
            appointment.Description ?? appointment.ServiceType.ToString(),
            appointment.WindowStart,
            appointment.WindowEnd,
            appointment.Status.ToString(),
            Name: appointment.Name,
            Phone: appointment.Phone,
            Email: appointment.Email,
            Address: appointment.Address,
            ServiceAreaZip: appointment.ServiceAreaZip);

        await _outboxStore.EnqueueAsync(new OutboxMessage
        {
            MessageType = OutboxMessageType,
            Payload = JsonSerializer.Serialize(new SchedulingOutboxPayload(appointment.Id, crmJob)),
            IdempotencyKey = $"appointment:{appointment.Id}{suffix}",
        }, cancellationToken);
    }

    private async Task<List<string>> ValidateAsync(BookingRequest request, CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add("Name is required.");
        }

        var digits = PhoneDigits.Replace(request.Phone ?? string.Empty, string.Empty);
        if (digits.Length < 10 || digits.Length > 15)
        {
            errors.Add("A valid phone number is required.");
        }

        if (!string.IsNullOrWhiteSpace(request.Email) && !request.Email.Contains('@'))
        {
            errors.Add("Email address is not valid.");
        }

        if (string.IsNullOrWhiteSpace(request.Address))
        {
            errors.Add("Service address is required.");
        }

        if (string.IsNullOrWhiteSpace(request.ServiceAreaZip))
        {
            errors.Add("ZIP code is required.");
        }
        else if (!_serviceAreaValidator.IsInServiceArea(request.ServiceAreaZip))
        {
            errors.Add("Sorry, that address is outside our current service area.");
        }

        if (request.WindowEnd <= request.WindowStart)
        {
            errors.Add("Invalid time window.");
        }

        if (request.HoldId is { } holdId)
        {
            var hold = await _slotHoldStore.GetAsync(holdId, cancellationToken);
            if (hold is null || hold.Released || hold.ExpiresAt < _timeProvider.GetUtcNow())
            {
                errors.Add("Your held time window expired. Please choose a time again.");
            }
            else if (hold.WindowStart != request.WindowStart || hold.WindowEnd != request.WindowEnd)
            {
                errors.Add("The held time window does not match your selection. Please choose a time again.");
            }
        }
        else
        {
            // No hold reference (e.g. direct API call) — still re-check for
            // a conflicting hold from someone else before accepting.
            var hasConflict = await _slotHoldStore.HasConflictingHoldAsync(
                request.ServiceAreaZip,
                request.WindowStart,
                request.WindowEnd,
                excludingSessionId: string.Empty,
                cancellationToken);
            if (hasConflict)
            {
                errors.Add("That time window was just taken. Please pick another.");
            }
        }

        return errors;
    }

    private static string NormalizePhone(string phone) => PhoneDigits.Replace(phone, string.Empty);
}

/// <summary>Outbox payload for scheduling job writes — carries the local appointment ID so the handler can persist the returned Markate job ID back onto the appointment.</summary>
public sealed record SchedulingOutboxPayload(Guid AppointmentId, CrmJob Job);
