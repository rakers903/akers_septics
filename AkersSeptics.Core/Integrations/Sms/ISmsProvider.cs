namespace AkersSeptics.Core.Integrations.Sms;

/// <summary>
/// Outbound/inbound SMS behind an interface, per project_start_revised.md:
/// Markate texting is used if it has a usable API; otherwise an adapter such
/// as Twilio is used instead, synced back into the Markate customer record.
/// </summary>
public interface ISmsProvider
{
    Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}

public sealed record SmsMessage(string ToPhone, string Body, string? ThreadId = null);

public sealed record SmsSendResult(bool Success, string? ProviderMessageId, string? Error = null)
{
    public static SmsSendResult Ok(string providerMessageId) => new(true, providerMessageId);

    public static SmsSendResult Failed(string error) => new(false, null, error);
}
