using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Texting;

namespace AkersSeptics.Jobs.Outbox;

/// <summary>
/// Processes queued Zoho CRM note-log writes for two-way text messages
/// (Features/06-two-way-texting-compliance/02-inbox-logging.md). A
/// failed/throwing CRM call bubbles up so <see cref="OutboxProcessor"/> owns
/// retry/backoff/manual-review, same pattern as every other CRM-write
/// handler in this folder.
/// </summary>
public class CrmLogTextMessageHandler : IOutboxMessageHandler
{
    public const string Type = TextingService.ZohoLogMessageType;

    private readonly ICrmClient _crmClient;

    public CrmLogTextMessageHandler(ICrmClient crmClient)
    {
        _crmClient = crmClient;
    }

    public string MessageType => Type;

    public async Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var log = JsonSerializer.Deserialize<CrmTextMessageLog>(message.Payload)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unparseable {Type} payload.");

        var result = await _crmClient.LogTextMessageAsync(log, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "Zoho CRM text-message logging failed.");
        }
    }
}
