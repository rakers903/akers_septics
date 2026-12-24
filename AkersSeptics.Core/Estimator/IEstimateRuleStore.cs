namespace AkersSeptics.Core.Estimator;

/// <summary>
/// Read access to the owner-editable rule set, kept separate from EF Core
/// so <see cref="EstimatorEngine"/> is unit-testable without a database
/// (mirrors <c>ILeadStore</c> from Feature 03).
/// </summary>
public interface IEstimateRuleStore
{
    /// <summary>Returns the active rule (with its active modifiers loaded) for <paramref name="repairType"/>, or null if none is configured.</summary>
    Task<EstimateRule?> GetActiveRuleAsync(RepairType repairType, CancellationToken cancellationToken = default);
}

/// <summary>Persistence for completed estimator runs.</summary>
public interface IEstimateStore
{
    Task AddAsync(Estimate estimate, CancellationToken cancellationToken = default);

    /// <summary>Attaches a lead ID to a previously saved estimate once the customer shares contact info (Features/05 sub-feature 04).</summary>
    Task AttachLeadAsync(Guid estimateId, Guid leadId, CancellationToken cancellationToken = default);
}
