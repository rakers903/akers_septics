namespace AkersSeptics.Core.Texting;

/// <summary>Persistence abstraction for text threads/messages, kept separate from EF Core so <see cref="TextingService"/> is unit-testable without a database.</summary>
public interface ITextingStore
{
    Task<TextThread?> FindThreadByPhoneAsync(string customerPhone, CancellationToken cancellationToken = default);

    Task<TextThread?> FindThreadByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddThreadAsync(TextThread thread, CancellationToken cancellationToken = default);

    Task UpdateThreadAsync(TextThread thread, CancellationToken cancellationToken = default);

    Task AddMessageAsync(TextMessage message, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TextThread>> GetThreadsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TextMessage>> GetMessagesAsync(Guid threadId, CancellationToken cancellationToken = default);

    /// <summary>Messages not yet mirrored to Zoho CRM (<see cref="TextMessage.ZohoSyncedAt"/> null), oldest first — used by the Zoho-logging outbox handler.</summary>
    Task MarkZohoSyncedAsync(Guid messageId, CancellationToken cancellationToken = default);
}

/// <summary>Persistence abstraction for canned replies.</summary>
public interface ICannedReplyStore
{
    Task<IReadOnlyList<CannedReply>> GetActiveAsync(CancellationToken cancellationToken = default);
}
