using System.Net.Http.Json;
using AkersSeptics.Core.Integrations.Payments;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Integrations.Markate;

/// <summary>
/// Markate adapter for <see cref="IPaymentProvider"/>. Per
/// project_start_revised.md the server must resolve price from the catalog
/// plan ID server-side and must never accept/trust a client-supplied
/// amount — this type never takes an amount parameter, only a catalog ID.
/// </summary>
public class MarkatePaymentProvider : IPaymentProvider
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MarkatePaymentProvider> _logger;

    public MarkatePaymentProvider(HttpClient httpClient, IOptions<MarkateOptions> options, ILogger<MarkatePaymentProvider> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(options.Value.BaseUrl);
        }
    }

    public async Task<PaymentResult> ChargeCatalogPlanAsync(
        string catalogPlanId,
        string customerId,
        string paymentMethodToken,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "api/v1/payments/charge-catalog-plan",
                new { catalogPlanId, customerId, paymentMethodToken },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                return PaymentResult.Failed($"Markate returned {(int)response.StatusCode}: {detail}");
            }

            var payload = await response.Content.ReadFromJsonAsync<MarkateChargeResponse>(cancellationToken: cancellationToken);
            if (payload is null)
            {
                return PaymentResult.Failed("Markate returned an empty payment response.");
            }

            return PaymentResult.Ok(payload.PaymentReference, payload.AmountCents);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Markate charge for catalog plan {CatalogPlanId} failed", catalogPlanId);
            return PaymentResult.Failed(ex.Message);
        }
    }

    private sealed record MarkateChargeResponse(string PaymentReference, long AmountCents);
}
