using AkersSeptics.Core.Texting;
using AkersSeptics.Data;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Tests.Texting;

public class EfTextingStoreTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task AddThreadAndMessage_RoundTripsThroughFindByPhone()
    {
        await using var db = CreateContext();
        var store = new EfTextingStore(db);

        var thread = new TextThread { CustomerPhone = "5551234567" };
        await store.AddThreadAsync(thread);

        var message = new TextMessage { ThreadId = thread.Id, Direction = TextMessageDirection.Inbound, Body = "Help!" };
        await store.AddMessageAsync(message);

        var reloadedThread = await store.FindThreadByPhoneAsync("5551234567");
        var messages = await store.GetMessagesAsync(thread.Id);

        Assert.NotNull(reloadedThread);
        Assert.Single(messages);
        Assert.Equal("Help!", messages[0].Body);
    }

    [Fact]
    public async Task GetThreadsAsync_OrdersByMostRecentMessageFirst()
    {
        await using var db = CreateContext();
        var store = new EfTextingStore(db);

        var older = new TextThread { CustomerPhone = "5550000001", LastMessageAt = DateTimeOffset.UtcNow.AddHours(-2) };
        var newer = new TextThread { CustomerPhone = "5550000002", LastMessageAt = DateTimeOffset.UtcNow };
        await store.AddThreadAsync(older);
        await store.AddThreadAsync(newer);

        var threads = await store.GetThreadsAsync();

        Assert.Equal(newer.Id, threads[0].Id);
        Assert.Equal(older.Id, threads[1].Id);
    }
}
