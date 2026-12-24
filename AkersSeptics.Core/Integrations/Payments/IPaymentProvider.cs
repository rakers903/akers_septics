namespace AkersSeptics.Core.Integrations.Payments;

/// <summary>
/// PCI-compliant hosted payment flow behind an interface. Per
/// project_start_revised.md: only fixed-price maintenance contracts are sold
/// online, pricing comes from the catalog ID only, and the server must
/// ignore any client-supplied price.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>
    /// Charges a catalog plan by ID. Implementations must resolve the price
    /// server-side from <paramref name="catalogPlanId"/> and must never
    /// accept a caller-supplied amount.
    /// </summary>
    Task<PaymentResult> ChargeCatalogPlanAsync(
        string catalogPlanId,
        string customerId,
        string paymentMethodToken,
        CancellationToken cancellationToken = default);
}

public sealed record PaymentResult(bool Success, string? PaymentReference, long? AmountCents, string? Error = null)
{
    public static PaymentResult Ok(string paymentReference, long amountCents) => new(true, paymentReference, amountCents);

    public static PaymentResult Failed(string error) => new(false, null, null, error);
}
