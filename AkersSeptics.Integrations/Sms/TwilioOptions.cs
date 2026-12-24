namespace AkersSeptics.Integrations.Sms;

/// <summary>
/// Twilio fallback SMS settings, used per project_start_revised.md when
/// Markate's own texting has no usable API (see MarkateOptions.TextingApiAvailable).
/// Bound from configuration/user-secrets; never reachable client-side.
/// </summary>
public class TwilioOptions
{
    public const string SectionName = "Twilio";

    public string AccountSid { get; set; } = string.Empty;

    public string AuthToken { get; set; } = string.Empty;

    public string FromPhoneNumber { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.twilio.com/2010-04-01/";
}
