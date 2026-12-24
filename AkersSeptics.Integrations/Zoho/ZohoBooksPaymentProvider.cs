using System.Net.Http.Json;
using AkersSeptics.Core.Integrations.Payments;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AkersSeptics.Integrations.Zoho;

/// <summary>
/// Zoho Books adapter for <see cref="IPaymentProvider"/>. Per
/// project_start_revised.md the server must resolve price from the catalog
/// plan ID server-side and must never accept/trust a client-supplied
/// amount — this type never takes an amount parameter, only a catalog ID,
/// mirroring <see cref="AkersSeptics.Integrations.Markate.MarkatePaymentProvider"/>.
///
/// Placeholder endpoint shape pending real Zoho Books API verification
/// (see docs/zoho-discovery-spike.md); swap the path/payload once confirmed
/// — <see cref="IPaymentProvider"/> does not change.
/// </summary>
public class ZohoBooksPaymentProvider : IPaymentProvider
{
    private readonly HttpClient _httpClient;
    private readonly ZohoOptions _options;
    private readonly ILogger<ZohoBooksPaymentProvider> _logger;

    public ZohoBooksPaymentProvider(HttpClient httpClient, IOptions<ZohoOptions> options, ILogger<ZohoBooksPaymentProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (_httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = new Uri(_options.BooksBaseUrl);
        }

        // Authorization header is attached per-request by ZohoAuthHandler
        // (see ZohoCrmClient for the full rationale) rather than set once
        // here, so it stays valid across the token's ~1 hour lifetime.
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
                $"customerpayments?organization_id={Uri.EscapeDataString(_options.OrganizationId)}",
                new
                {
                    plan_id = catalogPlanId,
                    customer_id = customerId,
                    payment_method_token = paymentMethodToken,
                },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                return PaymentResult.Failed($"Zoho Books returned {(int)response.StatusCode}: {detail}");
            }

            var payload = await response.Content.ReadFromJsonAsync<ZohoChargeResponse>(cancellationToken: cancellationToken);
            if (payload?.Payment is null)
            {
                return PaymentResult.Failed("Zoho Books returned an empty payment response.");
            }

            return PaymentResult.Ok(payload.Payment.PaymentId, payload.Payment.AmountCents);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Zoho Books charge for catalog plan {CatalogPlanId} failed", catalogPlanId);
            return PaymentResult.Failed(ex.Message);
        }
    }

    private sealed record ZohoChargeResponse(ZohoPaymentDetails? Payment);

    private sealed record ZohoPaymentDetails(string PaymentId, long AmountCents);
}
