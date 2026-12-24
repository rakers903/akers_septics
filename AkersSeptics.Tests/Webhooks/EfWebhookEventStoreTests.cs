using AkersSeptics.Data;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Tests.Webhooks;

/// <summary>
/// Covers Feature 02 acceptance criterion: webhook endpoints store inbound
/// event IDs and ignore duplicates, verified with a replayed-event test.
/// </summary>
public class EfWebhookEventStoreTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task FirstDeliveryIsProcessed()
    {
        await using var db = CreateContext();
        var store = new EfWebhookEventStore(db);

        var result = await store.TryMarkProcessedAsync("markate", "evt_123");

        Assert.True(result);
        Assert.Single(db.WebhookEvents);
    }

    [Fact]
    public async Task ReplayedEventIsIgnored()
    {
        await using var db = CreateContext();
        var store = new EfWebhookEventStore(db);

        var first = await store.TryMarkProcessedAsync("markate", "evt_123");
        var replay = await store.TryMarkProcessedAsync("markate", "evt_123");

        Assert.True(first);
        Assert.False(replay);
        Assert.Single(db.WebhookEvents);
    }

    [Fact]
    public async Task SameEventIdFromDifferentSourcesAreDistinct()
    {
        await using var db = CreateContext();
        var store = new EfWebhookEventStore(db);

        var markateResult = await store.TryMarkProcessedAsync("markate", "evt_shared");
        var smsResult = await store.TryMarkProcessedAsync("sms", "evt_shared");

        Assert.True(markateResult);
        Assert.True(smsResult);
        Assert.Equal(2, db.WebhookEvents.Count());
    }
}
