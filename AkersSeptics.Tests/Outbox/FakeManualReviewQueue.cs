using AkersSeptics.Core.Outbox;

namespace AkersSeptics.Tests.Outbox;

public class FakeManualReviewQueue : IManualReviewQueue
{
    public List<ManualReviewItem> Items { get; } = [];

    public Task EnqueueAsync(ManualReviewItem item, CancellationToken cancellationToken = default)
    {
        Items.Add(item);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ManualReviewItem>> GetOpenItemsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ManualReviewItem>>(Items.Where(i => !i.Resolved).ToList());

    public Task ResolveAsync(Guid itemId, string resolvedBy, string resolutionNotes, CancellationToken cancellationToken = default)
    {
        var item = Items.First(i => i.Id == itemId);
        item.Resolved = true;
        item.ResolvedBy = resolvedBy;
        item.ResolutionNotes = resolutionNotes;
        return Task.CompletedTask;
    }
}

public class FakeAlertNotifier : IAlertNotifier
{
    public int BacklogAlertCount { get; private set; }

    public int ManualReviewAlertCount { get; private set; }

    public Task AlertOutboxBacklogAsync(int backlogCount, int threshold, CancellationToken cancellationToken = default)
    {
        BacklogAlertCount++;
        return Task.CompletedTask;
    }

    public Task AlertManualReviewItemAsync(ManualReviewItem item, CancellationToken cancellationToken = default)
    {
        ManualReviewAlertCount++;
        return Task.CompletedTask;
    }
}

public class FakeOutboxMessageHandler : IOutboxMessageHandler
{
    private readonly Queue<Exception?> _results;

    public FakeOutboxMessageHandler(string messageType, params Exception?[] results)
    {
        MessageType = messageType;
        _results = new Queue<Exception?>(results);
    }

    public string MessageType { get; }

    public int CallCount { get; private set; }

    public Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        CallCount++;
        var result = _results.Count > 0 ? _results.Dequeue() : null;
        if (result is not null)
        {
            throw result;
        }

        return Task.CompletedTask;
    }
}
