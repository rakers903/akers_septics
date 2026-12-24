using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Jobs.Outbox;

namespace AkersSeptics.Tests.Texting;

/// <summary>Covers Features/06-two-way-texting-compliance/02-inbox-logging.md's "texts are logged to the customer's Zoho CRM record" criterion at the outbox-handler level.</summary>
public class CrmLogTextMessageHandlerTests
{
    private sealed class FakeCrmClient : ICrmClient
    {
        public CrmWriteResult LogResult { get; set; } = CrmWriteResult.Ok(string.Empty);

        public Task<CrmWriteResult> UpsertCustomerAsync(CrmCustomer customer, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok("remote-customer"));

        public Task<CrmWriteResult> CreateLeadAsync(CrmLead lead, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok("remote-lead"));

        public Task<CrmWriteResult> CreateOrUpdateJobAsync(CrmJob job, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok("remote-job"));

        public Task<CrmWriteResult> CreateOrUpdateContractAsync(CrmContract contract, CancellationToken cancellationToken = default) =>
            Task.FromResult(CrmWriteResult.Ok("remote-contract"));

        public Task<IReadOnlyList<CrmAvailabilitySlot>> GetAvailabilityAsync(string serviceAreaZip, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CrmAvailabilitySlot>>([]);

        public Task<CrmWriteResult> LogTextMessageAsync(CrmTextMessageLog log, CancellationToken cancellationToken = default) =>
            Task.FromResult(LogResult);
    }

    private static OutboxMessage BuildMessage(CrmTextMessageLog log) => new()
    {
        MessageType = CrmLogTextMessageHandler.Type,
        Payload = JsonSerializer.Serialize(log),
    };

    [Fact]
    public async Task SuccessfulLog_CompletesWithoutThrowing()
    {
        var crmClient = new FakeCrmClient { LogResult = CrmWriteResult.Ok(string.Empty) };
        var handler = new CrmLogTextMessageHandler(crmClient);
        var log = new CrmTextMessageLog("5551234567", "Inbound", "Help!", DateTimeOffset.UtcNow);

        await handler.HandleAsync(BuildMessage(log));
    }

    [Fact]
    public async Task FailedLog_Throws()
    {
        var crmClient = new FakeCrmClient { LogResult = CrmWriteResult.Failed("Zoho note write failed") };
        var handler = new CrmLogTextMessageHandler(crmClient);
        var log = new CrmTextMessageLog("5551234567", "Inbound", "Help!", DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(BuildMessage(log)));
    }
}
