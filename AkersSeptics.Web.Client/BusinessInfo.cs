namespace AkersSeptics.Web.Client;

/// <summary>
/// Single source of truth for the business phone number used by every
/// `tel:`/`sms:` deep link in the UI (Features/06-two-way-texting-compliance/
/// 01-text-us-deeplink-consent.md). Previously each component (StickyActionBar,
/// EstimatorFlow, SchedulingFlow) hardcoded its own placeholder number, and
/// they had drifted out of sync (+15555551234 vs. +15555555555) — centralizing
/// here prevents that class of bug and gives one place to update before launch.
/// </summary>
public static class BusinessInfo
{
    /// <summary>E.164 format for `tel:`/`sms:` links. TODO: replace with the real business number before launch (see CLAUDE.md "Action items").</summary>
    public const string PhoneNumber = "+15555551234";

    /// <summary>Human-readable format for display text.</summary>
    public const string PhoneDisplay = "(555) 555-1234";

    /// <summary>
    /// Express SMS consent language shown on every form that can lead to
    /// texting (program name, frequency, rates disclosure, STOP/HELP), per
    /// project_start.md's Compliance section. Mirrors
    /// AkersSeptics.Core.Leads.ConsentLanguage.SmsConsentText — duplicated
    /// here (rather than referenced) because AkersSeptics.Web.Client
    /// intentionally has no project reference to AkersSeptics.Core so that
    /// no CRM/SMS/payment-related code is reachable from the WASM client
    /// (see AkersSeptics.Web.Client/Program.cs). This is the single copy
    /// within Web.Client; ContactForm/EstimatorFlow/SchedulingFlow all
    /// reference this constant instead of each hardcoding their own string.
    /// </summary>
    public const string SmsConsentText =
        "By checking this box, I agree to receive text messages from Akers Septics " +
        "(appointment confirmations, reminders, and service updates) at the phone number provided. " +
        "Message frequency varies. Msg and data rates may apply. Reply STOP to opt out at any time, " +
        "or HELP for help.";
}
