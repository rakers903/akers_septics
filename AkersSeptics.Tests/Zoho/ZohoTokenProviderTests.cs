using System.Net;
using AkersSeptics.Integrations.Zoho;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Tests.Zoho;

public class ZohoTokenProviderTests
{
    private static ZohoTokenProvider CreateProvider(FakeHttpMessageHandler handler, ZohoOptions? options = null)
    {
        options ??= new ZohoOptions
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            RefreshToken = "refresh-token",
        };

        return new ZohoTokenProvider(
            new FakeHttpClientFactory(handler),
            Options.Create(options),
            NullLogger<ZohoTokenProvider>.Instance);
    }

    [Fact]
    public async Task NoRefreshTokenConfigured_ReturnsHandEnteredAccessToken()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, "{}");
        var provider = CreateProvider(handler, new ZohoOptions { AccessToken = "manual-token" });

        var token = await provider.GetAccessTokenAsync();

        Assert.Equal("manual-token", token);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task RefreshTokenConfigured_FetchesAndReturnsNewAccessToken()
    {
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.OK,
            """{"access_token":"fresh-token","expires_in":3600,"token_type":"Bearer"}""");
        var provider = CreateProvider(handler);

        var token = await provider.GetAccessTokenAsync();

        Assert.Equal("fresh-token", token);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task ValidCachedToken_DoesNotRefreshAgain()
    {
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.OK,
            """{"access_token":"fresh-token","expires_in":3600,"token_type":"Bearer"}""");
        var provider = CreateProvider(handler);

        var first = await provider.GetAccessTokenAsync();
        var second = await provider.GetAccessTokenAsync();

        Assert.Equal("fresh-token", first);
        Assert.Equal("fresh-token", second);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task ConcurrentCallers_OnlyRefreshOnce()
    {
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.OK,
            """{"access_token":"fresh-token","expires_in":3600,"token_type":"Bearer"}""");
        var provider = CreateProvider(handler);

        var tasks = Enumerable.Range(0, 10).Select(_ => provider.GetAccessTokenAsync());
        var tokens = await Task.WhenAll(tasks);

        Assert.All(tokens, t => Assert.Equal("fresh-token", t));
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task ExpiredCachedToken_RefreshesAgain()
    {
        var callCount = 0;
        var handler = new FakeHttpMessageHandler(_ =>
        {
            callCount++;
            // First refresh expires almost immediately (negative buffer
            // pushes expiresAt into the past), second refresh returns a
            // different token so the test can tell they are distinct calls.
            var token = callCount == 1 ? "first-token" : "second-token";
            var expiresIn = callCount == 1 ? 1 : 3600;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{"access_token":"{{token}}","expires_in":{{expiresIn}},"token_type":"Bearer"}"""),
            };
        });
        var provider = CreateProvider(handler);

        var first = await provider.GetAccessTokenAsync();
        // The 60s expiry buffer means a token minted with expires_in=1 is
        // already treated as expired immediately, forcing a second refresh.
        var second = await provider.GetAccessTokenAsync();

        Assert.Equal("first-token", first);
        Assert.Equal("second-token", second);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task NonSuccessStatusCode_FallsBackToPreviousToken()
    {
        var handler = new FakeHttpMessageHandler(HttpStatusCode.BadRequest, "invalid refresh token");
        var provider = CreateProvider(handler, new ZohoOptions
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            RefreshToken = "refresh-token",
            AccessToken = "stale-fallback-token",
        });

        var token = await provider.GetAccessTokenAsync();

        Assert.Equal("stale-fallback-token", token);
    }

    [Fact]
    public async Task ErrorFieldInSuccessResponse_FallsBackToPreviousToken()
    {
        // Zoho's accounts endpoint can return HTTP 200 with an "error" body
        // (e.g. invalid_code / invalid_client) rather than a 4xx status.
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.OK,
            """{"error":"invalid_client"}""");
        var provider = CreateProvider(handler, new ZohoOptions
        {
            ClientId = "client-id",
            ClientSecret = "client-secret",
            RefreshToken = "refresh-token",
            AccessToken = "stale-fallback-token",
        });

        var token = await provider.GetAccessTokenAsync();

        Assert.Equal("stale-fallback-token", token);
    }
}
