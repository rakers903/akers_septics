namespace AkersSeptics.Integrations.Markate;

/// <summary>
/// Markate connection settings. Values are bound from configuration
/// (`Markate` section) / user-secrets / environment variables — never
/// hardcoded and never reachable from browser-side (WASM) code, since this
/// type lives in AkersSeptics.Integrations, which the client project does
/// not reference.
/// </summary>
public class MarkateOptions
{
    public const string SectionName = "Markate";

    public string BaseUrl { get; set; } = "https://api.markate.com/";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Per the Feature 02 discovery spike (see Section 9 of project_start.md):
    /// Markate's public API surface for texting/payments has not yet been
    /// confirmed. These flags let the integration layer fall back to
    /// Twilio/Stripe-style adapters per object without blocking this slice.
    /// </summary>
    public bool TextingApiAvailable { get; set; }

    public bool PaymentsApiAvailable { get; set; }
}
