using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Jobs.Outbox;
using AkersSeptics.Tests.Leads;

namespace AkersSeptics.Tests.Outbox;

/// <summary>
/// Covers Features/docs/zoho-credential-retrofit-roadmap.md Step 1: a
/// successful outbox-driven Zoho CRM lead creation must record the returned
/// remote ID back onto the originating local <see cref="Lead"/> so the
/// site's own data (and the matching <c>/webhooks/zoho</c> dispatch lookup)
/// reflects the sync, not just Zoho's own UI.
/// </summary>
public class CrmCreateLeadHandlerTests
{
    private sealed class FakeCrmClient : ICrmClient
    {
        public CrmWriteResult UpsertResult { get; set; } = CrmWriteResult.Ok("remote-customer");
        public CrmWriteResult CreateLeadResult { get; set; } = CrmWriteResult.Ok("remote-lead-123");

        public Task<CrmWriteResult> UpsertCustomerAsync(CrmCustomer customer, CancellationToken cancellationToken = default) =>
            Task.FromResult(UpsertResult);

        public Task<CrmWriteResult> CreateLeadAsync(CrmLead lead, CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateLeadResult);

        public Task<CrmWriteResult> CreateOrUpdateJobAsync(CrmJob job, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok("remote-job"));

        public Task<CrmWriteResult> CreateOrUpdateContractAsync(CrmContract contract, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok("remote-contract"));

        public Task<IReadOnlyList<CrmAvailabilitySlot>> GetAvailabilityAsync(string serviceAreaZip, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CrmAvailabilitySlot>>([]);

        public Task<CrmWriteResult> LogTextMessageAsync(CrmTextMessageLog log, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok(string.Empty));
    }

    private static OutboxMessage BuildMessage(Guid leadId, CrmLead crmLead) => new()
    {
        MessageType = CrmCreateLeadHandler.Type,
        Payload = JsonSerializer.Serialize(new LeadOutboxPayload(leadId, crmLead)),
        IdempotencyKey = $"lead:{leadId}",
    };

    [Fact]
    public async Task SuccessfulCreate_RecordsRemoteIdAndSyncedStatusOnLocalLead()
    {
        var leadStore = new FakeLeadStore();
        var lead = new Lead { Name = "Jane Homeowner", Phone = "5551234567", Source = "website-contact-form", ServiceType = LeadServiceType.Repair };
        leadStore.Leads.Add(lead);

        var crmClient = new FakeCrmClient { CreateLeadResult = CrmWriteResult.Ok("7555497000000817002") };
        var handler = new CrmCreateLeadHandler(crmClient, leadStore);

        var crmLead = new CrmLead(lead.Name, lead.Phone, lead.Email, lead.Source, null, null);
        await handler.HandleAsync(BuildMessage(lead.Id, crmLead));

        Assert.Equal("7555497000000817002", lead.MarkateLeadId);
        Assert.Equal(LeadStatus.SyncedToCrm, lead.Status);
    }

    [Fact]
    public async Task FailedCreate_ThrowsAndLeavesLocalLeadUnsynced()
    {
        var leadStore = new FakeLeadStore();
        var lead = new Lead { Name = "Jane Homeowner", Phone = "5551234567", Source = "website-contact-form", ServiceType = LeadServiceType.Repair };
        leadStore.Leads.Add(lead);

        var crmClient = new FakeCrmClient { CreateLeadResult = CrmWriteResult.Failed("MANDATORY_NOT_FOUND") };
        var handler = new CrmCreateLeadHandler(crmClient, leadStore);

        var crmLead = new CrmLead(lead.Name, lead.Phone, lead.Email, lead.Source, null, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(BuildMessage(lead.Id, crmLead)));

        Assert.Null(lead.MarkateLeadId);
        Assert.Equal(LeadStatus.New, lead.Status);
    }
}
