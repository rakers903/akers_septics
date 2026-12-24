namespace AkersSeptics.Core.Estimator;

/// <summary>
/// Owner-editable base price range for one <see cref="Estimator.RepairType"/>.
/// No deploy is required to change these numbers (Features/05 sub-feature
/// 01 acceptance criteria) — they live in the database and are read by
/// <see cref="EstimatorEngine"/> at calculation time.
/// </summary>
public class EstimateRule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required RepairType RepairType { get; set; }

    public required decimal BaseLow { get; set; }

    public required decimal BaseHigh { get; set; }

    /// <summary>
    /// Minimum allowed (High - Low) spread after modifiers are applied. The
    /// range never collapses to a single number (Features/05 guardrail).
    /// </summary>
    public required decimal MinimumSpread { get; set; }

    /// <summary>Bumped whenever the owner edits this rule, so quoted estimates can be traced to the exact version in effect when they were produced.</summary>
    public int Version { get; set; } = 1;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<EstimateModifier> Modifiers { get; set; } = [];
}

/// <summary>
/// One DB-editable modifier against a repair type's base range: a trigger
/// key (matched against the customer's answers), a dollar effect on each
/// end of the range, and the plain-English reason shown on the result
/// screen (Features/05 sub-feature 03).
/// </summary>
public class EstimateModifier
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required Guid EstimateRuleId { get; set; }

    public EstimateRule? EstimateRule { get; set; }

    /// <summary>
    /// Key matched against the triggered-trigger set passed to
    /// <see cref="EstimatorEngine"/>, e.g. "access.hard-to-reach" or
    /// "duration.unknown". Trigger keys ending in ".unknown" represent an
    /// "I don't know" answer, which widens the range per Features/05.
    /// </summary>
    public required string Trigger { get; set; }

    public required decimal LowDelta { get; set; }

    public required decimal HighDelta { get; set; }

    public required string Reason { get; set; }

    public int Version { get; set; } = 1;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Persisted result of a completed estimator run, saved regardless of
/// whether the customer has shared contact info yet. <see cref="LeadId"/>
/// is populated once they do (Features/05 sub-feature 04 wires this to the
/// lead outbox).
/// </summary>
public class Estimate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required RepairType RepairType { get; set; }

    /// <summary>Serialized (JSON) record of every answer the customer gave, including "I don't know" responses.</summary>
    public required string AnswersJson { get; set; }

    public required decimal Low { get; set; }

    public required decimal High { get; set; }

    public required Guid EstimateRuleId { get; set; }

    /// <summary>Comma-separated <see cref="EstimateModifier"/> IDs applied to this estimate, so every number traces back to a stored rule.</summary>
    public required string AppliedModifierIds { get; set; }

    public Guid? LeadId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
