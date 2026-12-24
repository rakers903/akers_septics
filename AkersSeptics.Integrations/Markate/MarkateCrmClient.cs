using System.Net.Http.Json;
using AkersSeptics.Core.Integrations.Crm;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Integrations.Markate;

/// <summary>
/// Markate adapter for <see cref="ICrmClient"/>. Endpoint shapes below are
/// placeholders pending Markate's own API documentation (see
/// docs/markate-discovery-spike.md); every call fails soft (returns
/// <see cref="CrmWriteResult.Failed"/> rather than throwing for HTTP-layer
/// errors) so the outbox can retry instead of losing the write.
/// </summary>
public class MarkateCrmClient : ICrmClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MarkateCrmClient> _logger;

    public MarkateCrmClient(HttpClient httpClient, IOptions<MarkateOptions> options, ILogger<MarkateCrmClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(options.Value.BaseUrl);
        }

        if (!string.IsNullOrEmpty(options.Value.ApiKey) &&
            !_httpClient.DefaultRequestHeaders.Contains("Authorization"))
        {
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {options.Value.ApiKey}");
        }
    }

    public Task<CrmWriteResult> UpsertCustomerAsync(CrmCustomer customer, CancellationToken cancellationToken = default) =>
        PostAsync("api/v1/customers", customer, cancellationToken);

    public Task<CrmWriteResult> CreateLeadAsync(CrmLead lead, CancellationToken cancellationToken = default) =>
        PostAsync("api/v1/leads", lead, cancellationToken);

    public Task<CrmWriteResult> CreateOrUpdateJobAsync(CrmJob job, CancellationToken cancellationToken = default) =>
        PostAsync("api/v1/jobs", job, cancellationToken);

    public Task<CrmWriteResult> CreateOrUpdateContractAsync(CrmContract contract, CancellationToken cancellationToken = default) =>
        PostAsync("api/v1/contracts", contract, cancellationToken);

    public Task<CrmWriteResult> LogTextMessageAsync(CrmTextMessageLog log, CancellationToken cancellationToken = default) =>
        PostAsync("api/v1/text-log", log, cancellationToken);

    public async Task<IReadOnlyList<CrmAvailabilitySlot>> GetAvailabilityAsync(
        string serviceAreaZip,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync(
                $"api/v1/availability?zip={Uri.EscapeDataString(serviceAreaZip)}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}",
                cancellationToken);
            response.EnsureSuccessStatusCode();

            var slots = await response.Content.ReadFromJsonAsync<List<CrmAvailabilitySlot>>(cancellationToken: cancellationToken);
            return slots ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Markate availability lookup failed for ZIP {Zip}", serviceAreaZip);
            return [];
        }
    }

    private async Task<CrmWriteResult> PostAsync<TBody>(string path, TBody body, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(path, body, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                return CrmWriteResult.Failed($"Markate returned {(int)response.StatusCode}: {detail}");
            }

            var result = await response.Content.ReadFromJsonAsync<MarkateWriteResponse>(cancellationToken: cancellationToken);
            return CrmWriteResult.Ok(result?.Id ?? string.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Markate write to {Path} failed", path);
            return CrmWriteResult.Failed(ex.Message);
        }
    }

    private sealed record MarkateWriteResponse(string Id);
}
