namespace AkersSeptics.Core.Staffing;

/// <summary>Persistence abstraction for staff logins, kept separate from EF Core per this codebase's existing *Store pattern (e.g. <c>ILeadStore</c>).</summary>
public interface IStaffUserStore
{
    Task<StaffUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default);

    Task<StaffUser?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(StaffUser user, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffUser>> GetAllAsync(CancellationToken cancellationToken = default);
}
