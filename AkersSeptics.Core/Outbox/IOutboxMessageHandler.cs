namespace AkersSeptics.Core.Outbox;

/// <summary>
/// Handles one outbox message type (e.g. "crm.upsert-customer").
/// Registered handlers are looked up by <see cref="MessageType"/> so the
/// dispatcher stays agnostic of individual integrations.
/// </summary>
public interface IOutboxMessageHandler
{
    string MessageType { get; }

    Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default);
}
