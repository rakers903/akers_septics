using System.Text.Json;
using System.Text.RegularExpressions;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Outbox;

namespace AkersSeptics.Core.Leads;

/// <summary>
/// Validates and stores a contact/quick-quote form submission, then queues
/// the Markate lead creation via the outbox so the form never blocks or
/// fails on a Markate outage (Features/03-lead-capture-consent-outbox.md).
/// </summary>
public class LeadSubmissionService
{
    public const string OutboxMessageType = "crm.create-lead";

    private static readonly Regex PhoneDigits = new("[^0-9]", RegexOptions.Compiled);

    private readonly ILeadStore _leadStore;
    private readonly IConsentStore _consentStore;
    private readonly IOutboxStore _outboxStore;

    public LeadSubmissionService(ILeadStore leadStore, IConsentStore consentStore, IOutboxStore outboxStore)
    {
        _leadStore = leadStore;
        _consentStore = consentStore;
        _outboxStore = outboxStore;
    }

    public async Task<LeadSubmissionResult> SubmitAsync(LeadSubmissionRequest request, CancellationToken cancellationToken = default)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return LeadSubmissionResult.ValidationFailed(errors);
        }

        var lead = new Lead
        {
            Name = request.Name.Trim(),
            Phone = NormalizePhone(request.Phone),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(),
            ServiceType = request.ServiceType,
            Source = request.Source,
        };

        if (request.SmsConsentGiven)
        {
            var consent = new Consent
            {
                Phone = lead.Phone,
                ConsentText = ConsentLanguage.SmsConsentText,
                Source = request.Source,
                IpAddress = request.IpAddress,
            };
            await _consentStore.AddAsync(consent, cancellationToken);
            lead.ConsentId = consent.Id;
        }

        // Local write happens first and unconditionally — the lead exists
        // regardless of whether the Markate outbox write below ever
        // succeeds (project_start_revised.md Section 5).
        await _leadStore.AddAsync(lead, cancellationToken);

        var crmLead = new CrmLead(
            lead.Name,
            lead.Phone,
            lead.Email,
            lead.Source,
            lead.ConsentId?.ToString(),
            lead.Message);

        await _outboxStore.EnqueueAsync(new OutboxMessage
        {
            MessageType = OutboxMessageType,
            Payload = JsonSerializer.Serialize(new LeadOutboxPayload(lead.Id, crmLead)),
            IdempotencyKey = $"lead:{lead.Id}",
        }, cancellationToken);

        return LeadSubmissionResult.Ok(lead.Id, LeadConfirmation.Message);
    }

    private static List<string> Validate(LeadSubmissionRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add("Name is required.");
        }
        else if (request.Name.Trim().Length > 200)
        {
            errors.Add("Name must be 200 characters or fewer.");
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

        if (!string.IsNullOrWhiteSpace(request.Message) && request.Message.Length > 2000)
        {
            errors.Add("Message must be 2000 characters or fewer.");
        }

        return errors;
    }

    private static string NormalizePhone(string phone) => PhoneDigits.Replace(phone, string.Empty);
}
