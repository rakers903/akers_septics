using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Integrations.Zoho;

/// <summary>
/// Default <see cref="IZohoTokenProvider"/>: caches a Zoho OAuth access token
/// in memory and refreshes it from <see cref="ZohoOptions.RefreshToken"/>
/// (via <see cref="ZohoOptions.AccountsBaseUrl"/>) shortly before it expires.
///
/// Registered as a singleton (see ServiceCollectionExtensions) so the cache
/// and refresh lock are shared across every Zoho HttpClient (CRM/FSM/Books),
/// avoiding redundant refresh calls and rate-limit pressure on Zoho's
/// accounts endpoint.
///
/// Thread-safety: a <see cref="SemaphoreSlim"/> serializes refreshes. Callers
/// that arrive while a refresh is already in flight wait for it rather than
/// each firing their own request; the cached token is re-checked after the
/// lock is acquired (double-checked locking) so only the first caller to see
/// an expired token actually calls Zoho.
/// </summary>
public class ZohoTokenProvider : IZohoTokenProvider, IDisposable
{
    // Refresh this many seconds before the token's reported expiry to leave
    // headroom for request latency and clock skew, rather than racing the
    // exact expiry instant.
    private const int ExpiryBufferSeconds = 60;

    /// <summary>Named HttpClient used only for the Zoho accounts/token endpoint.</summary>
    public const string HttpClientName = "ZohoAccounts";

    private readonly HttpClient _httpClient;
    private readonly ZohoOptions _options;
    private readonly ILogger<ZohoTokenProvider> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private string _cachedAccessToken = string.Empty;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    // Takes IHttpClientFactory rather than a typed/injected HttpClient so
    // this type can be registered as a singleton (its in-memory token cache
    // and refresh lock must be shared across every Zoho adapter) without
    // also pinning IHttpClientFactory's own handler-rotation lifetime rules.
    public ZohoTokenProvider(IHttpClientFactory httpClientFactory, IOptions<ZohoOptions> options, ILogger<ZohoTokenProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient(HttpClientName);
        _options = options.Value;
        _logger = logger;

        // Fall back to a hand-entered access token (manual/sandbox testing)
        // until the first real refresh succeeds, so existing deployments
        // that only set Zoho:AccessToken keep working unchanged.
        if (!string.IsNullOrEmpty(_options.AccessToken))
        {
            _cachedAccessToken = _options.AccessToken;
        }
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (IsCachedTokenValid())
        {
            return _cachedAccessToken;
        }

        if (string.IsNullOrEmpty(_options.RefreshToken))
        {
            // No refresh token configured: nothing to refresh against, so
            // return whatever was hand-entered (possibly stale/empty) and
            // let the caller's existing fail-soft HTTP handling take over.
            return _cachedAccessToken;
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            // Re-check: another caller may have already refreshed while we
            // were waiting for the lock.
            if (IsCachedTokenValid())
            {
                return _cachedAccessToken;
            }

            return await RefreshAsync(cancellationToken);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private bool IsCachedTokenValid() =>
        !string.IsNullOrEmpty(_cachedAccessToken) && DateTimeOffset.UtcNow < _expiresAt;

    private async Task<string> RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var requestBody = new Dictionary<string, string>
            {
                ["refresh_token"] = _options.RefreshToken,
                ["client_id"] = _options.ClientId,
                ["client_secret"] = _options.ClientSecret,
                ["grant_type"] = "refresh_token",
            };

            using var response = await _httpClient.PostAsync(
                _options.AccountsBaseUrl,
                new FormUrlEncodedContent(requestBody),
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "Zoho OAuth token refresh failed with {StatusCode}: {Detail}",
                    (int)response.StatusCode,
                    detail);
                return _cachedAccessToken;
            }

            var payload = await response.Content.ReadFromJsonAsync<ZohoTokenResponse>(cancellationToken: cancellationToken);

            // Zoho's accounts endpoint can return HTTP 200 with an "error"
            // field in the body (e.g. invalid/expired/revoked refresh token)
            // rather than a non-success status code, so that must be checked
            // explicitly in addition to IsSuccessStatusCode above.
            if (payload is null || !string.IsNullOrEmpty(payload.Error) || string.IsNullOrEmpty(payload.AccessToken))
            {
                _logger.LogWarning(
                    "Zoho OAuth token refresh returned no usable access token (error: {Error}).",
                    payload?.Error ?? "none");
                return _cachedAccessToken;
            }

            _cachedAccessToken = payload.AccessToken;
            var expiresInSeconds = payload.ExpiresIn > 0 ? payload.ExpiresIn : 3600;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresInSeconds - ExpiryBufferSeconds);

            return _cachedAccessToken;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho OAuth token refresh threw an exception.");
            return _cachedAccessToken;
        }
    }

    public void Dispose() => _refreshLock.Dispose();

    // Zoho's token endpoint returns snake_case field names
    // (access_token/expires_in/token_type/error), so each property is
    // explicitly mapped rather than relying on a naming policy.
    private sealed record ZohoTokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("token_type")] string? TokenType,
        [property: JsonPropertyName("error")] string? Error);
}
