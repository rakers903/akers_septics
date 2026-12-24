using AkersSeptics.Core.Estimator;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfEstimateRuleStore : IEstimateRuleStore
{
    private readonly AppDbContext _db;

    public EfEstimateRuleStore(AppDbContext db)
    {
        _db = db;
    }

    public Task<EstimateRule?> GetActiveRuleAsync(RepairType repairType, CancellationToken cancellationToken = default) =>
        _db.EstimateRules
            .Include(r => r.Modifiers.Where(m => m.IsActive))
            .Where(r => r.RepairType == repairType && r.IsActive)
            .FirstOrDefaultAsync(cancellationToken);
}
