using AkersSeptics.Core.Outbox;
using Microsoft.Extensions.Logging.Abstractions;

namespace AkersSeptics.Tests.Outbox;

public class OutboxProcessorTests
{
    private static OutboxProcessor CreateProcessor(
        FakeOutboxStore store,
        FakeManualReviewQueue manualReviewQueue,
        FakeAlertNotifier alertNotifier,
        params IOutboxMessageHandler[] handlers)
    {
        return new OutboxProcessor(
            store,
            handlers,
            new ExponentialOutboxBackoffPolicy { BaseDelay = TimeSpan.FromMinutes(1) },
            manualReviewQueue,
            alertNotifier,
            NullLogger<OutboxProcessor>.Instance)
        {
            BacklogAlertThreshold = 25,
        };
    }

    [Fact]
    public async Task SuccessfulHandlerMarksMessageSucceeded()
    {
        var store = new FakeOutboxStore();
        var message = new OutboxMessage { MessageType = "test.ok", Payload = "{}" };
        store.Messages.Add(message);
        var handler = new FakeOutboxMessageHandler("test.ok");
        var processor = CreateProcessor(store, new FakeManualReviewQueue(), new FakeAlertNotifier(), handler);

        await processor.ProcessBatchAsync();

        Assert.Equal(OutboxStatus.Succeeded, message.Status);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task FailingHandlerReschedulesWithBackoffUntilMaxAttempts()
    {
        var store = new FakeOutboxStore();
        var message = new OutboxMessage { MessageType = "test.fail", Payload = "{}", MaxAttempts = 3 };
        store.Messages.Add(message);
        var handler = new FakeOutboxMessageHandler(
            "test.fail",
            new InvalidOperationException("boom-1"));
        var processor = CreateProcessor(store, new FakeManualReviewQueue(), new FakeAlertNotifier(), handler);

        await processor.ProcessBatchAsync();

        Assert.Equal(OutboxStatus.Failed, message.Status);
        Assert.Equal(1, message.AttemptCount);
        Assert.NotNull(message.NextAttemptAt);
        Assert.True(message.NextAttemptAt > DateTimeOffset.UtcNow);
        Assert.Equal("boom-1", message.LastError);
    }

    [Fact]
    public async Task ExhaustingMaxAttemptsEnqueuesManualReviewAndAlerts()
    {
        var store = new FakeOutboxStore();
        var message = new OutboxMessage { MessageType = "test.fail", Payload = "{}", MaxAttempts = 1 };
        store.Messages.Add(message);
        var handler = new FakeOutboxMessageHandler("test.fail", new InvalidOperationException("final-failure"));
        var manualReviewQueue = new FakeManualReviewQueue();
        var alertNotifier = new FakeAlertNotifier();
        var processor = CreateProcessor(store, manualReviewQueue, alertNotifier, handler);

        await processor.ProcessBatchAsync();

        Assert.Equal(OutboxStatus.ManualReview, message.Status);
        Assert.Single(manualReviewQueue.Items);
        Assert.Equal("final-failure", manualReviewQueue.Items[0].FailureReason);
        Assert.Equal(1, alertNotifier.ManualReviewAlertCount);
    }

    [Fact]
    public async Task MissingHandlerReschedulesRatherThanThrowing()
    {
        var store = new FakeOutboxStore();
        var message = new OutboxMessage { MessageType = "unregistered.type", Payload = "{}" };
        store.Messages.Add(message);
        var processor = CreateProcessor(store, new FakeManualReviewQueue(), new FakeAlertNotifier());

        await processor.ProcessBatchAsync();

        Assert.Equal(OutboxStatus.Failed, message.Status);
        Assert.Contains("No handler registered", message.LastError);
    }

    [Fact]
    public async Task BacklogAboveThresholdFiresAlert()
    {
        var store = new FakeOutboxStore();
        for (var i = 0; i < 30; i++)
        {
            store.Messages.Add(new OutboxMessage { MessageType = "test.ok", Payload = "{}" });
        }

        var handler = new FakeOutboxMessageHandler("test.ok");
        var alertNotifier = new FakeAlertNotifier();

        var processorWithLowThreshold = new OutboxProcessor(
            store,
            [handler],
            new ExponentialOutboxBackoffPolicy(),
            new FakeManualReviewQueue(),
            alertNotifier,
            NullLogger<OutboxProcessor>.Instance)
        {
            BacklogAlertThreshold = 5,
        };

        await processorWithLowThreshold.ProcessBatchAsync(batchSize: 10);

        Assert.Equal(1, alertNotifier.BacklogAlertCount);
    }
}
