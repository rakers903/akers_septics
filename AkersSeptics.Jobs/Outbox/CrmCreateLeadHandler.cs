using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;

namespace AkersSeptics.Jobs.Outbox;

/// <summary>
/// Processes queued lead creations against <see cref="ICrmClient"/>
/// (Features/03-lead-capture-consent-outbox.md). Mirrors
/// <see cref="CrmUpsertCustomerHandler"/>: a failed/throwing CRM call
/// bubbles up so <see cref="OutboxProcessor"/> owns retry/backoff/manual-review.
/// On success, also records the returned Zoho CRM record ID back onto the
/// originating local <see cref="Lead"/> via <see cref="ILeadStore"/> so the
/// site itself reflects the sync (Features/docs/zoho-credential-retrofit-roadmap.md
/// Step 1) instead of that fact being visible only in Zoho's own UI.
/// </summary>
public class CrmCreateLeadHandler : IOutboxMessageHandler
{
    public const string Type = LeadSubmissionService.OutboxMessageType;

    private readonly ICrmClient _crmClient;
    private readonly ILeadStore _leadStore;

    public CrmCreateLeadHandler(ICrmClient crmClient, ILeadStore leadStore)
    {
        _crmClient = crmClient;
        _leadStore = leadStore;
    }

    public string MessageType => Type;

    public async Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Deserialize<LeadOutboxPayload>(message.Payload)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unparseable {Type} payload.");

        var result = await _crmClient.CreateLeadAsync(payload.Crm, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "Zoho CRM lead creation failed.");
        }

        await _leadStore.MarkSyncedToCrmAsync(payload.LeadId, result.RemoteId ?? string.Empty, cancellationToken);
    }
}

