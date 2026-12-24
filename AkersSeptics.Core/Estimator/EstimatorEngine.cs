namespace AkersSeptics.Core.Estimator;

/// <summary>
/// Computes a repair price range from the owner-editable base range and
/// modifiers stored for a <see cref="RepairType"/>
/// (Features/05-repair-estimator-rules-engine/01-data-model-rules-engine.md).
/// Contains no Markate/contract-status lookups — repairs are billed the
/// same regardless of contract status (project_start_revised.md Section 2).
/// </summary>
public class EstimatorEngine
{
    private readonly IEstimateRuleStore _ruleStore;

    public EstimatorEngine(IEstimateRuleStore ruleStore)
    {
        _ruleStore = ruleStore;
    }

    public async Task<EstimateResult> CalculateAsync(EstimateRequest request, CancellationToken cancellationToken = default)
    {
        var rule = await _ruleStore.GetActiveRuleAsync(request.RepairType, cancellationToken)
            ?? throw new EstimateRuleNotFoundException(request.RepairType);

        return Calculate(rule, request.TriggeredFactors);
    }

    /// <summary>
    /// Pure calculation over an already-loaded rule, split out from
    /// <see cref="CalculateAsync"/> so unit tests can exercise every repair
    /// type's rule set without a store/database.
    /// </summary>
    public static EstimateResult Calculate(EstimateRule rule, IReadOnlySet<string> triggeredFactors)
    {
        var low = rule.BaseLow;
        var high = rule.BaseHigh;

        var applied = new List<AppliedModifier>();
        foreach (var modifier in rule.Modifiers.Where(m => m.IsActive && triggeredFactors.Contains(m.Trigger)))
        {
            low += modifier.LowDelta;
            high += modifier.HighDelta;
            applied.Add(new AppliedModifier(modifier.Id, modifier.Trigger, modifier.LowDelta, modifier.HighDelta, modifier.Reason));
        }

        // A triggered modifier can never push the low end below zero —
        // there is no such thing as a negative repair price.
        if (low < 0)
        {
            low = 0;
        }

        if (high < low)
        {
            high = low;
        }

        // Enforce the minimum spread last, after modifiers, so the range
        // never collapses to (or crosses into) a single number regardless
        // of which modifiers fired (Features/05 acceptance criterion).
        var spread = high - low;
        if (spread < rule.MinimumSpread)
        {
            var deficit = rule.MinimumSpread - spread;
            var lowReduction = Math.Min(low, deficit / 2);
            low -= lowReduction;
            high += deficit - lowReduction;
        }

        return new EstimateResult(low, high, rule.Id, rule.Version, applied);
    }
}
