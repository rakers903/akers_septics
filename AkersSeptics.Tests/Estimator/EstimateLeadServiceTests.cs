using System.Text.Json;
using AkersSeptics.Core.Estimator;
using AkersSeptics.Core.Integrations.Sms;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Tests.Leads;
using AkersSeptics.Tests.Outbox;

namespace AkersSeptics.Tests.Estimator;

/// <summary>
/// Covers Features/05-repair-estimator-rules-engine/04-lead-outbox-integration.md
/// acceptance criteria end-to-end for every repair type: the estimate is
/// saved locally, a lead is created via the Feature 03 outbox pipeline once
/// contact info is shared, "Text me this estimate" queues an SMS with the
/// range, and no contract/customer-status check gates any of it.
/// </summary>
public class EstimateLeadServiceTests
{
    private static (EstimateLeadService Service, FakeEstimateStore Estimates, FakeLeadStore Leads, FakeOutboxStore Outbox) CreateService()
    {
        var estimates = new FakeEstimateStore();
        var leads = new FakeLeadStore();
        var consents = new FakeConsentStore();
        var outbox = new FakeOutboxStore();
        var leadSubmissionService = new LeadSubmissionService(leads, consents, outbox);
        var service = new EstimateLeadService(estimates, leadSubmissionService, outbox);
        return (service, estimates, leads, outbox);
    }

    private static EstimateLeadRequest BookRequest(RepairType repairType, bool smsConsent = false) => new(
        repairType,
        JsonSerializer.Serialize(new { repairType }),
        200m,
        500m,
        Guid.NewGuid(),
        Guid.NewGuid().ToString(),
        EstimateLeadAction.BookThisVisit,
        "Jane Homeowner",
        "(555) 123-4567",
        "jane@example.com",
        smsConsent,
        "203.0.113.5");

    public static IEnumerable<object[]> AllRepairTypes() =>
        Enum.GetValues<RepairType>().Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(AllRepairTypes))]
    public async Task BookThisVisit_EveryRepairType_SavesEstimateAndCreatesLeadViaOutbox(RepairType repairType)
    {
        var (service, estimates, leads, outbox) = CreateService();
        var request = BookRequest(repairType);

        var result = await service.SubmitAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.EstimateId);
        Assert.NotNull(result.LeadId);

        var estimate = Assert.Single(estimates.Estimates);
        Assert.Equal(repairType, estimate.RepairType);
        Assert.Equal(200m, estimate.Low);
        Assert.Equal(500m, estimate.High);
        Assert.Equal(request.EstimateRuleId, estimate.EstimateRuleId);
        Assert.Equal(request.AppliedModifierIds, estimate.AppliedModifierIds);
        // The estimate is attached to the lead once contact info is shared.
        Assert.Equal(result.LeadId, estimate.LeadId);

        var lead = Assert.Single(leads.Leads);
        Assert.Equal(LeadServiceType.Repair, lead.ServiceType);
        Assert.Equal("5551234567", lead.Phone);

        var leadMessage = Assert.Single(outbox.Messages, m => m.MessageType == LeadSubmissionService.OutboxMessageType);
        Assert.Equal($"lead:{lead.Id}", leadMessage.IdempotencyKey);
    }

    [Fact]
    public async Task EstimateIsSaved_EvenWhenContactInfoValidationFails()
    {
        var (service, estimates, leads, outbox) = CreateService();
        var request = BookRequest(RepairType.Pump) with { Name = "", Phone = "" };

        var result = await service.SubmitAsync(request);

        Assert.False(result.Success);
        Assert.NotNull(result.EstimateId);
        Assert.Null(result.LeadId);
        Assert.NotEmpty(result.ValidationErrors);

        // The estimate still exists so the office never loses a completed
        // estimator run, even though no lead/outbox write happened.
        Assert.Single(estimates.Estimates);
        Assert.Null(estimates.Estimates[0].LeadId);
        Assert.Empty(leads.Leads);
        Assert.Empty(outbox.Messages);
    }

    [Fact]
    public async Task TextMeThisEstimate_WithoutConsent_FailsValidationButStillSavesEstimate()
    {
        var (service, estimates, leads, outbox) = CreateService();
        var request = BookRequest(RepairType.Alarm) with { Action = EstimateLeadAction.TextMeThisEstimate, SmsConsentGiven = false };

        var result = await service.SubmitAsync(request);

        Assert.False(result.Success);
        Assert.Contains("SMS consent is required to text you this estimate.", result.ValidationErrors);
        Assert.Single(estimates.Estimates);
        Assert.Empty(leads.Leads);
        Assert.Empty(outbox.Messages);
    }

    [Fact]
    public async Task TextMeThisEstimate_WithConsent_QueuesSmsWithRange()
    {
        var (service, _, _, outbox) = CreateService();
        var request = BookRequest(RepairType.SprayHead, smsConsent: true) with { Action = EstimateLeadAction.TextMeThisEstimate };

        var result = await service.SubmitAsync(request);

        Assert.True(result.Success);
        var smsMessage = Assert.Single(outbox.Messages, m => m.MessageType == EstimateLeadService.SmsSendMessageType);
        Assert.Equal($"estimate:{result.EstimateId}:text-me-estimate", smsMessage.IdempotencyKey);

        var sms = JsonSerializer.Deserialize<SmsMessage>(smsMessage.Payload);
        Assert.NotNull(sms);
        Assert.Equal("5551234567", sms!.ToPhone);
        Assert.Contains("$200", sms.Body);
        Assert.Contains("$500", sms.Body);
    }

    [Fact]
    public async Task BookThisVisit_DoesNotQueueAnSms()
    {
        var (service, _, _, outbox) = CreateService();
        var request = BookRequest(RepairType.CrackedPipe, smsConsent: true);

        await service.SubmitAsync(request);

        Assert.DoesNotContain(outbox.Messages, m => m.MessageType == EstimateLeadService.SmsSendMessageType);
    }

    [Fact]
    public async Task Submit_NeverChecksContractOrCustomerStatus()
    {
        // Guardrail per Features/05: EstimateLeadService takes no contract/
        // customer-status dependency at all (only the estimate store, lead
        // submission service, and outbox), so repairs are billed/leaded the
        // same regardless of contract status.
        var (service, _, _, _) = CreateService();
        var request = BookRequest(RepairType.FloatSwitch);

        var result = await service.SubmitAsync(request);

        Assert.True(result.Success);
    }
}
