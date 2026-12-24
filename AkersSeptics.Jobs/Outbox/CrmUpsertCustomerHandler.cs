using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Outbox;

namespace AkersSeptics.Jobs.Outbox;

/// <summary>
/// Example outbox handler wiring: processes queued customer upserts against
/// <see cref="ICrmClient"/>. A failed/throwing CRM call bubbles the
/// exception back to <see cref="OutboxProcessor"/>, which owns retry/backoff/
/// manual-review decisions — handlers should not swallow failures.
/// </summary>
public class CrmUpsertCustomerHandler : IOutboxMessageHandler
{
    public const string Type = "crm.upsert-customer";

    private readonly ICrmClient _crmClient;

    public CrmUpsertCustomerHandler(ICrmClient crmClient)
    {
        _crmClient = crmClient;
    }

    public string MessageType => Type;

    public async Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var customer = JsonSerializer.Deserialize<CrmCustomer>(message.Payload)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unparseable {Type} payload.");

        var result = await _crmClient.UpsertCustomerAsync(customer, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "Markate customer upsert failed.");
        }
    }
}
