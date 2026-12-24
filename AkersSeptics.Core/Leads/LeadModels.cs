namespace AkersSeptics.Core.Leads;

/// <summary>
/// Service types a lead can select on the contact/quick-quote form. Per
/// Features/03-lead-capture-consent-outbox.md "Out of Scope" guardrail: no
/// pumping/inspection options — repairs and maintenance-contract inquiries only.
/// </summary>
public enum LeadServiceType
{
    Repair,
    MaintenanceContractInquiry,
}

/// <summary>
/// Outbox payload for <see cref="LeadSubmissionService.OutboxMessageType"/>.
/// Carries the local <see cref="LeadId"/> alongside the <see cref="Crm"/>
/// write so <c>CrmCreateLeadHandler</c> can record the returned Zoho CRM
/// record ID back onto the originating local <see cref="Lead"/> once the
/// write succeeds (Features/docs/zoho-credential-retrofit-roadmap.md Step 1).
/// </summary>
public sealed record LeadOutboxPayload(Guid LeadId, AkersSeptics.Core.Integrations.Crm.CrmLead Crm);

/// <summary>Input to <see cref="LeadSubmissionService.SubmitAsync"/>, built from the contact form POST.</summary>
public sealed record LeadSubmissionRequest(
    string Name,
    string Phone,
    string? Email,
    string? Message,
    LeadServiceType ServiceType,
    bool SmsConsentGiven,
    string Source,
    string IpAddress);

/// <summary>Result of a lead submission attempt. <see cref="Success"/> false means the caller should surface <see cref="ValidationErrors"/> without touching storage.</summary>
public sealed record LeadSubmissionResult(bool Success, Guid? LeadId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors)
{
    public static LeadSubmissionResult ValidationFailed(IReadOnlyList<string> errors) => new(false, null, string.Empty, errors);

    public static LeadSubmissionResult Ok(Guid leadId, string confirmationMessage) =>
        new(true, leadId, confirmationMessage, []);
}

/// <summary>
/// Confirmation copy shown on successful submit. Markate is written
/// asynchronously via the outbox, so the user is never told the lead is
/// "in Markate" — only that it was received (project_start_revised.md
/// Section 5, "Markate/SMS provider outage").
/// </summary>
public static class LeadConfirmation
{
    public const string Message = "We received your request and will confirm by text shortly.";
}

/// <summary>
/// Express SMS consent language shown on every form that can lead to
/// texting (program name, frequency, rates disclosure, STOP/HELP), per
/// project_start.md Section "Compliance" and reused by Feature 06.
/// </summary>
public static class ConsentLanguage
{
    public const string SmsConsentText =
        "By checking this box, I agree to receive text messages from Akers Septics " +
        "(appointment confirmations, reminders, and service updates) at the phone number provided. " +
        "Message frequency varies. Msg and data rates may apply. Reply STOP to opt out at any time, " +
        "or HELP for help.";
}
