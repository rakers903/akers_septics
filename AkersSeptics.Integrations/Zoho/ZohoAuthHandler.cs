using System.Net.Http.Headers;

namespace AkersSeptics.Integrations.Zoho;

/// <summary>
/// <see cref="DelegatingHandler"/> that stamps every outgoing Zoho request
/// (CRM, FSM, Books) with a current `Zoho-oauthtoken` header, sourced from
/// <see cref="IZohoTokenProvider"/>. This replaces setting the Authorization
/// header once in each client's constructor — that approach goes stale after
/// the token's ~1 hour lifetime, whereas this handler asks for a current
/// token on every call. The token provider itself caches the token and only
/// calls Zoho's accounts endpoint when it is missing/near expiry, so this
/// adds no extra network round-trip in the common case.
///
/// A retry-on-401 (forcing an extra refresh) was deliberately left out:
/// <see cref="HttpRequestMessage"/> instances cannot safely be resent once
/// sent by <see cref="HttpClient"/>, and the outbox's own retry-with-backoff
/// already covers "the token was rejected and the write needs to happen
/// again later" without this handler needing to special-case it.
/// </summary>
public class ZohoAuthHandler : DelegatingHandler
{
    private readonly IZohoTokenProvider _tokenProvider;

    public ZohoAuthHandler(IZohoTokenProvider tokenProvider)
    {
        _tokenProvider = tokenProvider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
        if (!string.IsNullOrEmpty(token))
        {
            // Zoho's OAuth scheme uses a custom "Zoho-oauthtoken" prefix
            // rather than the standard "Bearer".
            request.Headers.Authorization = new AuthenticationHeaderValue("Zoho-oauthtoken", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
