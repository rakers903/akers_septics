using AkersSeptics.Core.Estimator;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfEstimateStore : IEstimateStore
{
    private readonly AppDbContext _db;

    public EfEstimateStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(Estimate estimate, CancellationToken cancellationToken = default)
    {
        _db.Estimates.Add(estimate);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AttachLeadAsync(Guid estimateId, Guid leadId, CancellationToken cancellationToken = default)
    {
        var estimate = await _db.Estimates.FirstOrDefaultAsync(e => e.Id == estimateId, cancellationToken);
        if (estimate is null)
        {
            return;
        }

        estimate.LeadId = leadId;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
