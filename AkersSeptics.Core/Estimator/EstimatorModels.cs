namespace AkersSeptics.Core.Estimator;

/// <summary>
/// Input to <see cref="EstimatorEngine.Calculate"/>. <paramref name="TriggeredFactors"/>
/// is the set of modifier trigger keys the customer's answers matched,
/// built by the estimator flow UI (Features/05 sub-feature 02) from
/// questions like access, symptom duration, and "I don't know" responses
/// (which are triggers of their own, e.g. "duration.unknown").
/// </summary>
public sealed record EstimateRequest(
    RepairType RepairType,
    IReadOnlySet<string> TriggeredFactors,
    string AnswersJson);

/// <summary>One applied modifier, carried in <see cref="EstimateResult"/> so the result screen can show the dollar effect and reason for every triggered factor.</summary>
public sealed record AppliedModifier(Guid ModifierId, string Trigger, decimal LowDelta, decimal HighDelta, string Reason);

/// <summary>
/// Output of the rules engine. Every dollar amount traces back to
/// <see cref="EstimateRuleId"/> (and, for modifier effects,
/// <see cref="AppliedModifiers"/>) per Features/05's rule-ID-traceability
/// acceptance criterion.
/// </summary>
public sealed record EstimateResult(
    decimal Low,
    decimal High,
    Guid EstimateRuleId,
    int RuleVersion,
    IReadOnlyList<AppliedModifier> AppliedModifiers)
{
    public string AppliedModifierIds => string.Join(',', AppliedModifiers.Select(m => m.ModifierId));
}

/// <summary>Thrown when no active <see cref="EstimateRule"/> exists for the requested repair type — a configuration error the owner must fix, not a user error.</summary>
public sealed class EstimateRuleNotFoundException(RepairType repairType)
    : InvalidOperationException($"No active estimate rule configured for repair type '{repairType}'.")
{
    public RepairType RepairType { get; } = repairType;
}

/// <summary>
/// Which result-screen button the customer used to share contact info
/// (Features/05 sub-feature 04). Only <see cref="TextMeThisEstimate"/>
/// triggers an outbound SMS; <see cref="BookThisVisit"/> still saves the
/// estimate/lead for the office's context but hands the customer off to the
/// online scheduler (Features/04-online-scheduling.md) for the actual booking.
/// </summary>
public enum EstimateLeadAction
{
    BookThisVisit,
    TextMeThisEstimate,
}

/// <summary>Input to <see cref="EstimateLeadService.SubmitAsync"/>, built from the estimator result screen once the customer shares contact info.</summary>
public sealed record EstimateLeadRequest(
    RepairType RepairType,
    string AnswersJson,
    decimal Low,
    decimal High,
    Guid EstimateRuleId,
    string AppliedModifierIds,
    EstimateLeadAction Action,
    string Name,
    string Phone,
    string? Email,
    bool SmsConsentGiven,
    string IpAddress);

/// <summary>Result of <see cref="EstimateLeadService.SubmitAsync"/>. <see cref="EstimateId"/> is populated even on validation failure, since the estimate itself is saved before contact info is validated.</summary>
public sealed record EstimateLeadResult(bool Success, Guid? EstimateId, Guid? LeadId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors)
{
    public static EstimateLeadResult ValidationFailed(Guid estimateId, IReadOnlyList<string> errors) =>
        new(false, estimateId, null, string.Empty, errors);

    public static EstimateLeadResult Ok(Guid estimateId, Guid leadId, string confirmationMessage) =>
        new(true, estimateId, leadId, confirmationMessage, []);
}
