using AkersSeptics.Core.Staffing;
using AkersSeptics.Core.Texting;
using AkersSeptics.Tests.Outbox;

namespace AkersSeptics.Tests.Texting;

/// <summary>
/// Covers Features/06-two-way-texting-compliance/02-inbox-logging.md's
/// acceptance criteria: inbound/outbound messages are logged against a
/// thread, outbound sends and Zoho CRM note-logs are queued via the outbox
/// (never blocked by a provider outage), and assign/resolve work.
/// </summary>
public class TextingServiceTests
{
    private static (TextingService Service, FakeTextingStore Store, FakeOutboxStore Outbox, FakeTextMessageNotifier Notifier) CreateService()
    {
        var store = new FakeTextingStore();
        var outbox = new FakeOutboxStore();
        var notifier = new FakeTextMessageNotifier();
        var service = new TextingService(store, outbox, notifier);
        return (service, store, outbox, notifier);
    }

    [Fact]
    public async Task RecordInboundAsync_FirstMessageFromPhone_CreatesThreadAndQueuesZohoLog()
    {
        var (service, store, outbox, notifier) = CreateService();

        var message = await service.RecordInboundAsync("5551234567", "My alarm is going off", "SM123");

        Assert.Single(store.Threads);
        Assert.Equal(TextThreadStatus.Open, store.Threads[0].Status);
        Assert.Equal(message.ThreadId, store.Threads[0].Id);
        Assert.Contains(outbox.Messages, m => m.MessageType == TextingService.ZohoLogMessageType);
        Assert.Single(notifier.Messages);
    }

    [Fact]
    public async Task RecordInboundAsync_SecondMessageFromSamePhone_ReusesThread()
    {
        var (service, store, _, _) = CreateService();

        await service.RecordInboundAsync("5551234567", "First message", "SM1");
        await service.RecordInboundAsync("5551234567", "Second message", "SM2");

        Assert.Single(store.Threads);
        Assert.Equal(2, store.Messages.Count);
    }

    [Fact]
    public async Task RecordInboundAsync_ToResolvedThread_ReopensIt()
    {
        var (service, store, _, _) = CreateService();
        var message = await service.RecordInboundAsync("5551234567", "First", "SM1");
        await service.ResolveAsync(message.ThreadId);

        await service.RecordInboundAsync("5551234567", "Follow-up", "SM2");

        Assert.Equal(TextThreadStatus.Open, store.Threads[0].Status);
    }

    [Fact]
    public async Task SendReplyAsync_QueuesOutboundSmsAndZohoLog()
    {
        var (service, store, outbox, notifier) = CreateService();
        var inbound = await service.RecordInboundAsync("5551234567", "Help", "SM1");

        var reply = await service.SendReplyAsync(inbound.ThreadId, "On our way", cannedReplyName: null);

        Assert.Equal(TextMessageDirection.Outbound, reply.Direction);
        Assert.Contains(outbox.Messages, m => m.MessageType == TextingService.SmsSendMessageType);
        // One Zoho-log write from the earlier inbound message plus one from this outbound reply.
        Assert.Equal(2, outbox.Messages.Count(m => m.MessageType == TextingService.ZohoLogMessageType));
        Assert.Single(outbox.Messages, m => m.MessageType == TextingService.SmsSendMessageType);
        Assert.Equal(2, notifier.Messages.Count);
    }

    [Fact]
    public async Task AssignAsync_OpenThread_MovesToAssignedWithStaffName()
    {
        var (service, store, _, notifier) = CreateService();
        var message = await service.RecordInboundAsync("5551234567", "Help", "SM1");
        var staffUser = new StaffUser { Username = "dispatcher1", PasswordHash = "x", DisplayName = "Dana Dispatch", Role = StaffRole.Dispatch };

        await service.AssignAsync(message.ThreadId, staffUser);

        var thread = store.Threads.Single();
        Assert.Equal(TextThreadStatus.Assigned, thread.Status);
        Assert.Equal("Dana Dispatch", thread.AssignedToDisplayName);
        Assert.Single(notifier.ThreadUpdates);
    }

    [Fact]
    public async Task ResolveAsync_SetsResolvedStatusAndTimestamp()
    {
        var (service, store, _, _) = CreateService();
        var message = await service.RecordInboundAsync("5551234567", "Help", "SM1");

        await service.ResolveAsync(message.ThreadId);

        var thread = store.Threads.Single();
        Assert.Equal(TextThreadStatus.Resolved, thread.Status);
        Assert.NotNull(thread.ResolvedAt);
    }
}
