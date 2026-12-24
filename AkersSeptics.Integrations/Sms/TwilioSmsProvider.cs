using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AkersSeptics.Core.Integrations.Sms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Integrations.Sms;

/// <summary>
/// Fallback <see cref="ISmsProvider"/> adapter for Twilio, used when
/// Markate's native texting has no usable API (project_start_revised.md:
/// "Markate texting if it has an API; otherwise Twilio"). Sent messages
/// still need to be synced back onto the Markate customer record by the
/// caller/outbox handler, per the PRD's "logged to the customer record"
/// requirement.
/// </summary>
public class TwilioSmsProvider : ISmsProvider
{
    private readonly HttpClient _httpClient;
    private readonly TwilioOptions _options;
    private readonly ILogger<TwilioSmsProvider> _logger;

    public TwilioSmsProvider(HttpClient httpClient, IOptions<TwilioOptions> options, ILogger<TwilioSmsProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        }
    }

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"Accounts/{_options.AccountSid}/Messages.json")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["To"] = message.ToPhone,
                    ["From"] = _options.FromPhoneNumber,
                    ["Body"] = message.Body,
                }),
            };

            // Prefer the API Key pair (SK.../secret) when configured — Twilio's
            // recommended credential for anything beyond ad-hoc testing, since
            // it can be revoked independently without rotating the whole
            // account's Auth Token. Falls back to AccountSid:AuthToken so
            // existing/legacy configuration keeps working unchanged.
            var authPair = !string.IsNullOrEmpty(_options.ApiKeySid)
                ? $"{_options.ApiKeySid}:{_options.ApiKeySecret}"
                : $"{_options.AccountSid}:{_options.AuthToken}";
            var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes(authPair));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

            var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                return SmsSendResult.Failed($"Twilio returned {(int)response.StatusCode}: {detail}");
            }

            var payload = await response.Content.ReadFromJsonAsync<TwilioMessageResponse>(cancellationToken: cancellationToken);
            return SmsSendResult.Ok(payload?.Sid ?? string.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Twilio send to {ToPhone} failed", message.ToPhone);
            return SmsSendResult.Failed(ex.Message);
        }
    }

    private sealed record TwilioMessageResponse(string Sid);
}
