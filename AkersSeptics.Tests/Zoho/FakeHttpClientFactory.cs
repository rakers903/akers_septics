namespace AkersSeptics.Tests.Zoho;

/// <summary>
/// Minimal <see cref="IHttpClientFactory"/> test double: always returns an
/// <see cref="HttpClient"/> built on the single handler it was constructed
/// with, regardless of the requested client name — sufficient for
/// <see cref="AkersSeptics.Integrations.Zoho.ZohoTokenProvider"/>, which
/// only ever requests one named client.
/// </summary>
public class FakeHttpClientFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;

    public FakeHttpClientFactory(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
}
