using AkersSeptics.Core.Estimator;

namespace AkersSeptics.Tests.Estimator;

public class FakeEstimateRuleStore : IEstimateRuleStore
{
    public List<EstimateRule> Rules { get; } = [];

    public Task<EstimateRule?> GetActiveRuleAsync(RepairType repairType, CancellationToken cancellationToken = default)
    {
        var rule = Rules.FirstOrDefault(r => r.RepairType == repairType && r.IsActive);
        return Task.FromResult(rule);
    }
}

public class FakeEstimateStore : IEstimateStore
{
    public List<Estimate> Estimates { get; } = [];

    public Task AddAsync(Estimate estimate, CancellationToken cancellationToken = default)
    {
        Estimates.Add(estimate);
        return Task.CompletedTask;
    }

    public Task AttachLeadAsync(Guid estimateId, Guid leadId, CancellationToken cancellationToken = default)
    {
        var estimate = Estimates.FirstOrDefault(e => e.Id == estimateId);
        if (estimate is not null)
        {
            estimate.LeadId = leadId;
        }

        return Task.CompletedTask;
    }
}
