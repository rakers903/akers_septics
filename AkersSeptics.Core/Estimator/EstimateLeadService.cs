using System.Text.Json;
using System.Text.RegularExpressions;
using AkersSeptics.Core.Integrations.Sms;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Core.Estimator;

/// <summary>
/// Persists a completed estimator run and turns it into a lead once the
/// customer shares contact info from the result screen
/// (Features/05-repair-estimator-rules-engine/04-lead-outbox-integration.md).
/// Reuses <see cref="LeadSubmissionService"/> (Feature 03) for validation,
/// consent capture, and the Markate outbox write, so the estimate-to-lead
/// path gets the same reliability guarantees (local write first, Markate
/// write queued) without duplicating that logic. Contains no contract or
/// customer-status lookup — repairs are billed the same regardless of
/// contract status (project_start_revised.md Section 2).
/// </summary>
public class EstimateLeadService
{
    /// <summary>Mirrors <c>AkersSeptics.Jobs.Outbox.SmsSendHandler.Type</c> — kept as a literal here since Core cannot reference Jobs.</summary>
    public const string SmsSendMessageType = SchedulingService.SmsSendMessageType;

    private static readonly Regex PhoneDigits = new("[^0-9]", RegexOptions.Compiled);

    private readonly IEstimateStore _estimateStore;
    private readonly LeadSubmissionService _leadSubmissionService;
    private readonly IOutboxStore _outboxStore;

    public EstimateLeadService(IEstimateStore estimateStore, LeadSubmissionService leadSubmissionService, IOutboxStore outboxStore)
    {
        _estimateStore = estimateStore;
        _leadSubmissionService = leadSubmissionService;
        _outboxStore = outboxStore;
    }

    public async Task<EstimateLeadResult> SubmitAsync(EstimateLeadRequest request, CancellationToken cancellationToken = default)
    {
        // The estimate is saved locally the moment the customer shares
        // contact info, regardless of whether the lead submission below
        // validates/succeeds — the office should never lose a completed
        // estimator run (Features/05 acceptance criterion).
        var estimate = new Estimate
        {
            RepairType = request.RepairType,
            AnswersJson = request.AnswersJson,
            Low = request.Low,
            High = request.High,
            EstimateRuleId = request.EstimateRuleId,
            AppliedModifierIds = request.AppliedModifierIds,
        };
        await _estimateStore.AddAsync(estimate, cancellationToken);

        if (request.Action == EstimateLeadAction.TextMeThisEstimate && !request.SmsConsentGiven)
        {
            return EstimateLeadResult.ValidationFailed(
                estimate.Id,
                ["SMS consent is required to text you this estimate."]);
        }

        var leadResult = await _leadSubmissionService.SubmitAsync(
            new LeadSubmissionRequest(
                request.Name,
                request.Phone,
                request.Email,
                BuildLeadMessage(request),
                LeadServiceType.Repair,
                request.SmsConsentGiven,
                "website-estimator",
                request.IpAddress),
            cancellationToken);

        if (!leadResult.Success)
        {
            return EstimateLeadResult.ValidationFailed(estimate.Id, leadResult.ValidationErrors);
        }

        await _estimateStore.AttachLeadAsync(estimate.Id, leadResult.LeadId!.Value, cancellationToken);

        if (request.Action == EstimateLeadAction.TextMeThisEstimate)
        {
            await EnqueueEstimateTextAsync(estimate.Id, request, cancellationToken);
        }

        return EstimateLeadResult.Ok(estimate.Id, leadResult.LeadId.Value, leadResult.ConfirmationMessage);
    }

    private static string BuildLeadMessage(EstimateLeadRequest request) =>
        request.Action == EstimateLeadAction.BookThisVisit
            ? $"Wants to book a visit for a {FormatRepairType(request.RepairType)} repair. Estimated range: {request.Low:C0}-{request.High:C0}."
            : $"Requested the estimate by text for a {FormatRepairType(request.RepairType)} repair. Estimated range: {request.Low:C0}-{request.High:C0}.";

    private async Task EnqueueEstimateTextAsync(Guid estimateId, EstimateLeadRequest request, CancellationToken cancellationToken)
    {
        var body = $"Akers Septics: your estimated price range for a {FormatRepairType(request.RepairType)} repair is " +
                   $"{request.Low:C0}-{request.High:C0}. A technician confirms the final price on-site before any work " +
                   "starts. Reply STOP to opt out.";

        await _outboxStore.EnqueueAsync(new OutboxMessage
        {
            MessageType = SmsSendMessageType,
            Payload = JsonSerializer.Serialize(new SmsMessage(NormalizePhone(request.Phone), body)),
            IdempotencyKey = $"estimate:{estimateId}:text-me-estimate",
        }, cancellationToken);
    }

    private static string FormatRepairType(RepairType repairType) => repairType switch
    {
        RepairType.SprayHead => "spray head",
        RepairType.Aerator => "aerator",
        RepairType.Pump => "pump",
        RepairType.FloatSwitch => "float switch",
        RepairType.Alarm => "alarm",
        RepairType.CrackedPipe => "cracked/broken pipe",
        _ => "repair",
    };

    private static string NormalizePhone(string phone) => PhoneDigits.Replace(phone, string.Empty);
}
