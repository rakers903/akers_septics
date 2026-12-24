namespace AkersSeptics.Integrations.Zoho;

/// <summary>
/// Supplies a valid Zoho OAuth 2.0 access token, refreshing it automatically
/// when it is missing or close to expiry. Kept as its own interface (rather
/// than folded into <see cref="ZohoCrmClient"/>) so both the CRM/FSM client
/// and <see cref="ZohoBooksPaymentProvider"/> share a single cached token and
/// a single in-flight refresh, instead of each minting its own.
/// </summary>
public interface IZohoTokenProvider
{
    /// <summary>
    /// Returns a currently-valid access token, refreshing it first if needed.
    /// Never throws for refresh failures — returns the last known token (or
    /// empty string) and logs a warning, so a transient Zoho outage degrades
    /// to "requests will 401 and the caller's existing fail-soft handling
    /// kicks in" rather than crashing the request pipeline.
    /// </summary>
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}
