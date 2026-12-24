using System.Text.Json;
using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Integrations.Sms;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Staffing;

namespace AkersSeptics.Core.Texting;

/// <summary>
/// Drives the two-way texting inbox (Features/06-two-way-texting-compliance/
/// 02-inbox-logging.md): records inbound/outbound messages against a
/// per-phone-number thread, queues the outbound SMS send and the Zoho CRM
/// note-log write through the existing outbox (same reliability pattern as
/// <c>LeadSubmissionService</c>/<c>SchedulingService</c>), and exposes
/// assign/resolve for the staff inbox UI.
/// </summary>
public class TextingService
{
    /// <summary>Outbox message type for the Zoho CRM note-log write — a secondary history/reporting copy, never the live thread.</summary>
    public const string ZohoLogMessageType = "crm.log-text-message";

    /// <summary>Mirrors <c>AkersSeptics.Jobs.Outbox.SmsSendHandler.Type</c> — Core cannot reference Jobs, same pattern as <c>SchedulingService.SmsSendMessageType</c>.</summary>
    public const string SmsSendMessageType = "sms.send";

    private readonly ITextingStore _textingStore;
    private readonly IOutboxStore _outboxStore;
    private readonly ITextMessageNotifier _notifier;
    private readonly TimeProvider _timeProvider;

    public TextingService(
        ITextingStore textingStore,
        IOutboxStore outboxStore,
        ITextMessageNotifier notifier,
        TimeProvider? timeProvider = null)
    {
        _textingStore = textingStore;
        _outboxStore = outboxStore;
        _notifier = notifier;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Records an inbound text (from the SMS provider's webhook) against the
    /// thread for <paramref name="fromPhone"/>, creating the thread if this
    /// is the first message from that number, and queues the Zoho CRM
    /// note-log write.
    /// </summary>
    public async Task<TextMessage> RecordInboundAsync(
        string fromPhone,
        string body,
        string? providerMessageId,
        CancellationToken cancellationToken = default)
    {
        var thread = await GetOrCreateThreadAsync(fromPhone, cancellationToken);

        var message = new TextMessage
        {
            ThreadId = thread.Id,
            Direction = TextMessageDirection.Inbound,
            Body = body,
            ProviderMessageId = providerMessageId,
        };

        await _textingStore.AddMessageAsync(message, cancellationToken);

        thread.LastMessageAt = message.CreatedAt;
        if (thread.Status == TextThreadStatus.Resolved)
        {
            // A reply to a resolved thread reopens it rather than silently
            // landing in a closed conversation nobody is watching.
            thread.Status = TextThreadStatus.Open;
        }
        await _textingStore.UpdateThreadAsync(thread, cancellationToken);

        await EnqueueZohoLogAsync(fromPhone, TextMessageDirection.Inbound, body, message.CreatedAt, cancellationToken);
        await _notifier.NotifyMessageAsync(thread, message, cancellationToken);

        return message;
    }

    /// <summary>
    /// Sends a staff reply (free-text or a canned reply's literal body):
    /// records the message immediately, queues the outbound SMS send and the
    /// Zoho CRM note-log write via the outbox — the message always appears
    /// in the thread even if the SMS provider is briefly unreachable, same
    /// "accept locally first" pattern as every other outbox-backed write in
    /// this codebase.
    /// </summary>
    public async Task<TextMessage> SendReplyAsync(
        Guid threadId,
        string body,
        string? cannedReplyName,
        CancellationToken cancellationToken = default)
    {
        var thread = await _textingStore.FindThreadByIdAsync(threadId, cancellationToken)
            ?? throw new InvalidOperationException($"Text thread {threadId} not found.");

        var message = new TextMessage
        {
            ThreadId = thread.Id,
            Direction = TextMessageDirection.Outbound,
            Body = body,
            CannedReplyName = cannedReplyName,
        };

        await _textingStore.AddMessageAsync(message, cancellationToken);

        thread.LastMessageAt = message.CreatedAt;
        await _textingStore.UpdateThreadAsync(thread, cancellationToken);

        await _outboxStore.EnqueueAsync(new OutboxMessage
        {
            MessageType = SmsSendMessageType,
            Payload = JsonSerializer.Serialize(new SmsMessage(thread.CustomerPhone, body)),
            IdempotencyKey = $"text-message:{message.Id}:send",
        }, cancellationToken);

        await EnqueueZohoLogAsync(thread.CustomerPhone, TextMessageDirection.Outbound, body, message.CreatedAt, cancellationToken, message.Id);
        await _notifier.NotifyMessageAsync(thread, message, cancellationToken);

        return message;
    }

    /// <summary>Assigns a thread to a staff member, moving it to <see cref="TextThreadStatus.Assigned"/> if still open.</summary>
    public async Task AssignAsync(Guid threadId, StaffUser staffUser, CancellationToken cancellationToken = default)
    {
        var thread = await _textingStore.FindThreadByIdAsync(threadId, cancellationToken)
            ?? throw new InvalidOperationException($"Text thread {threadId} not found.");

        thread.AssignedToStaffUserId = staffUser.Id;
        thread.AssignedToDisplayName = staffUser.DisplayName;
        if (thread.Status == TextThreadStatus.Open)
        {
            thread.Status = TextThreadStatus.Assigned;
        }

        await _textingStore.UpdateThreadAsync(thread, cancellationToken);
        await _notifier.NotifyThreadUpdatedAsync(thread, cancellationToken);
    }

    /// <summary>Marks a thread resolved — drops it from the default open-inbox view.</summary>
    public async Task ResolveAsync(Guid threadId, CancellationToken cancellationToken = default)
    {
        var thread = await _textingStore.FindThreadByIdAsync(threadId, cancellationToken)
            ?? throw new InvalidOperationException($"Text thread {threadId} not found.");

        thread.Status = TextThreadStatus.Resolved;
        thread.ResolvedAt = _timeProvider.GetUtcNow();

        await _textingStore.UpdateThreadAsync(thread, cancellationToken);
        await _notifier.NotifyThreadUpdatedAsync(thread, cancellationToken);
    }

    private async Task<TextThread> GetOrCreateThreadAsync(string customerPhone, CancellationToken cancellationToken)
    {
        var existing = await _textingStore.FindThreadByPhoneAsync(customerPhone, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var thread = new TextThread { CustomerPhone = customerPhone };
        await _textingStore.AddThreadAsync(thread, cancellationToken);
        return thread;
    }

    private async Task EnqueueZohoLogAsync(
        string customerPhone,
        TextMessageDirection direction,
        string body,
        DateTimeOffset sentAt,
        CancellationToken cancellationToken,
        Guid? idempotencySeed = null)
    {
        var log = new CrmTextMessageLog(customerPhone, direction.ToString(), body, sentAt);

        await _outboxStore.EnqueueAsync(new OutboxMessage
        {
            MessageType = ZohoLogMessageType,
            Payload = JsonSerializer.Serialize(log),
            IdempotencyKey = $"text-message:{idempotencySeed ?? Guid.NewGuid()}:zoho-log",
        }, cancellationToken);
    }
}
