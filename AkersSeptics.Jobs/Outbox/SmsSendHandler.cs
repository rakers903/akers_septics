using System.Text.Json;
using AkersSeptics.Core.Integrations.Sms;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Jobs.Outbox;

/// <summary>
/// Processes queued outbound SMS sends (confirmation/reschedule/cancel
/// links today; reminders hook in via Features/08-system-record-reminders.md).
/// Routed through the outbox like every other external write so a provider
/// outage retries instead of silently dropping the text.
/// </summary>
public class SmsSendHandler : IOutboxMessageHandler
{
    public const string Type = SchedulingService.SmsSendMessageType;

    private readonly ISmsProvider _smsProvider;

    public SmsSendHandler(ISmsProvider smsProvider)
    {
        _smsProvider = smsProvider;
    }

    public string MessageType => Type;

    public async Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var sms = JsonSerializer.Deserialize<SmsMessage>(message.Payload)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an unparseable {Type} payload.");

        var result = await _smsProvider.SendAsync(sms, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "SMS send failed.");
        }
    }
}
