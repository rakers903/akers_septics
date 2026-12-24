using AkersSeptics.Core.Texting;

namespace AkersSeptics.Tests.Texting;

public class FakeTextingStore : ITextingStore
{
    public List<TextThread> Threads { get; } = [];
    public List<TextMessage> Messages { get; } = [];

    public Task<TextThread?> FindThreadByPhoneAsync(string customerPhone, CancellationToken cancellationToken = default) =>
        Task.FromResult(Threads.FirstOrDefault(t => t.CustomerPhone == customerPhone));

    public Task<TextThread?> FindThreadByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Threads.FirstOrDefault(t => t.Id == id));

    public Task AddThreadAsync(TextThread thread, CancellationToken cancellationToken = default)
    {
        Threads.Add(thread);
        return Task.CompletedTask;
    }

    public Task UpdateThreadAsync(TextThread thread, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task AddMessageAsync(TextMessage message, CancellationToken cancellationToken = default)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TextThread>> GetThreadsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TextThread>>(Threads.OrderByDescending(t => t.LastMessageAt).ToList());

    public Task<IReadOnlyList<TextMessage>> GetMessagesAsync(Guid threadId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TextMessage>>(Messages.Where(m => m.ThreadId == threadId).OrderBy(m => m.CreatedAt).ToList());

    public Task MarkZohoSyncedAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        var message = Messages.FirstOrDefault(m => m.Id == messageId);
        if (message is not null)
        {
            message.ZohoSyncedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }
}

public class FakeTextMessageNotifier : ITextMessageNotifier
{
    public List<(TextThread Thread, TextMessage Message)> Messages { get; } = [];
    public List<TextThread> ThreadUpdates { get; } = [];

    public Task NotifyMessageAsync(TextThread thread, TextMessage message, CancellationToken cancellationToken = default)
    {
        Messages.Add((thread, message));
        return Task.CompletedTask;
    }

    public Task NotifyThreadUpdatedAsync(TextThread thread, CancellationToken cancellationToken = default)
    {
        ThreadUpdates.Add(thread);
        return Task.CompletedTask;
    }
}
