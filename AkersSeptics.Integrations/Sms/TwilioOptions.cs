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

    /// <summary>
    /// Twilio API Key SID (format <c>SK...</c>), used in place of
    /// <see cref="AuthToken"/> when set. Twilio recommends API Keys over the
    /// master Auth Token for anything beyond ad-hoc testing, since a key can
    /// be revoked independently without rotating the whole account's secret.
    /// The request URL still addresses <see cref="AccountSid"/>
    /// (<c>Accounts/{AccountSid}/Messages.json</c>) — only the Basic Auth
    /// credential pair changes from AccountSid:AuthToken to
    /// ApiKeySid:ApiKeySecret.
    /// </summary>
    public string ApiKeySid { get; set; } = string.Empty;

    /// <summary>Secret paired with <see cref="ApiKeySid"/>; see that property's remarks.</summary>
    public string ApiKeySecret { get; set; } = string.Empty;

    public string FromPhoneNumber { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.twilio.com/2010-04-01/";
}
