using AkersSeptics.Core.Staffing;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfStaffUserStore : IStaffUserStore
{
    private readonly AppDbContext _db;

    public EfStaffUserStore(AppDbContext db)
    {
        _db = db;
    }

    public Task<StaffUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        _db.StaffUsers.FirstOrDefaultAsync(u => u.Username == username, cancellationToken);

    public Task<StaffUser?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.StaffUsers.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task AddAsync(StaffUser user, CancellationToken cancellationToken = default)
    {
        _db.StaffUsers.Add(user);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StaffUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _db.StaffUsers.OrderBy(u => u.Username).ToListAsync(cancellationToken);
}
