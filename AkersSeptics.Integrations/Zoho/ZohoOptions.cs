namespace AkersSeptics.Integrations.Zoho;

/// <summary>
/// Zoho connection settings, bound from configuration (`Zoho` section) /
/// user-secrets / environment variables — never hardcoded and never
/// reachable from browser-side (WASM) code, following the same pattern as
/// <see cref="AkersSeptics.Integrations.Markate.MarkateOptions"/>.
///
/// Unlike Markate, Zoho CRM's REST API requires no vendor approval: API
/// access is governed by the "Zoho CRM API Access" permission on the
/// calling user's profile (on by default for administrators), and auth is
/// standard OAuth 2.0. <see cref="AccessToken"/> is the short-lived OAuth
/// access token; production deployments should refresh it from a stored
/// refresh token rather than hand-entering it (see zoho-discovery-spike.md
/// action items).
/// </summary>
public class ZohoOptions
{
    public const string SectionName = "Zoho";

    /// <summary>Zoho CRM REST API base URL (Contacts/Leads modules).</summary>
    public string CrmBaseUrl { get; set; } = "https://www.zohoapis.com/crm/v6/";

    /// <summary>Zoho Books base URL (invoices/contracts/payments).</summary>
    public string BooksBaseUrl { get; set; } = "https://www.zohoapis.com/books/v3/";

    /// <summary>Zoho FSM (Field Service Management) base URL (jobs/dispatch/availability).</summary>
    public string FsmBaseUrl { get; set; } = "https://www.zohoapis.com/fsm/v1/";

    /// <summary>
    /// OAuth 2.0 client ID, issued by the Zoho API Console for this
    /// registered application. Used together with <see cref="ClientSecret"/>
    /// and a refresh token to mint short-lived access tokens; never
    /// hardcoded — bound from user-secrets (dev) or a vault/App Service
    /// config (production).
    /// </summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>
    /// OAuth 2.0 client secret paired with <see cref="ClientId"/>. Treat
    /// with the same sensitivity as a password: never commit it to source
    /// control, never log it, bind it from user-secrets/vault only.
    /// </summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Fallback OAuth 2.0 access token, sent as `Zoho-oauthtoken {token}`,
    /// used only when <see cref="RefreshToken"/> is not configured. Hand-entered
    /// access tokens expire after ~1 hour, so this is a manual/sandbox-testing
    /// path only — production should set <see cref="RefreshToken"/> instead,
    /// which lets <see cref="ZohoTokenProvider"/> mint fresh access tokens
    /// automatically (see zoho-discovery-spike.md action items).
    /// </summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// Zoho OAuth 2.0 refresh token, obtained once via the interactive
    /// consent (self-client / server-based) flow in the Zoho API Console.
    /// When set, <see cref="ZohoTokenProvider"/> uses it together with
    /// <see cref="ClientId"/>/<see cref="ClientSecret"/> to mint short-lived
    /// access tokens automatically, so <see cref="AccessToken"/> never needs
    /// to be hand-entered or rotated manually. Never hardcoded — bound from
    /// user-secrets (dev) or a vault/App Service config (production).
    /// </summary>
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// Zoho's OAuth token endpoint (region-specific — e.g. zoho.com, zoho.eu,
    /// zoho.in — must match the data center the Zoho org was created in).
    /// </summary>
    public string AccountsBaseUrl { get; set; } = "https://accounts.zoho.com/oauth/v2/token";

    /// <summary>Required by Zoho Books for every request (organization_id query parameter).</summary>
    public string OrganizationId { get; set; } = string.Empty;

    /// <summary>
    /// Whether live technician availability is confirmed readable via the
    /// FSM API. <see cref="ZohoCrmClient.GetAvailabilityAsync"/> now calls
    /// Zoho FSM's real, documented "Fetch Available Time Slots" endpoint
    /// (<c>POST fsm/v1/Service_Resources/Available_TimeSlots</c>) once this
    /// is set to <c>true</c> and <see cref="FsmTerritoryId"/> is configured
    /// with a real territory ID from the sandbox org (see
    /// zoho-credential-retrofit-roadmap.md Step 2). Until both are set, it
    /// fails soft (returns an empty list) so callers fall back to "we'll
    /// confirm by text" per the PRD's outage edge case.
    /// </summary>
    public bool FsmAvailabilityApiAvailable { get; set; }

    /// <summary>
    /// The Zoho FSM Service Territory ID the org's appointments/availability
    /// checks should be scoped to (required input for both the "Fetch
    /// Available Time Slots" and "Create a Service Appointment" APIs when the
    /// org has more than one territory). Obtain this from the FSM sandbox's
    /// "List Service Territories" API/UI — see zoho-discovery-spike.md.
    /// Left blank until confirmed against the real sandbox.
    /// </summary>
    public string FsmTerritoryId { get; set; } = string.Empty;

    /// <summary>
    /// Zoho FSM <c>Service_And_Parts</c> record id to use as the
    /// Work Order's Service Line Item when a <c>CrmJob.ServiceType</c> is
    /// <c>MaintenanceContractMeeting</c>. Confirmed against the real sandbox
    /// (zoho-credential-retrofit-roadmap.md Step 2): "Septic Maintenance",
    /// <c>Unit_Price: 275</c>. Left blank here (set via config/user-secrets)
    /// so a placeholder id is never accidentally posted to a different org.
    /// </summary>
    public string FsmMaintenanceServiceId { get; set; } = string.Empty;

    /// <summary>
    /// Zoho FSM <c>Service_And_Parts</c> record id for a <c>RepairDiagnostic</c>
    /// job. No real sandbox record has been created/confirmed for this yet
    /// (see zoho-credential-retrofit-roadmap.md Step 2's "Paused here" notes)
    /// — left blank until one exists; <see cref="ZohoCrmClient.CreateOrUpdateJobAsync"/>
    /// fails soft with a clear error if a repair-diagnostic job is attempted
    /// while this is unset.
    /// </summary>
    public string FsmRepairDiagnosticServiceId { get; set; } = string.Empty;
}
