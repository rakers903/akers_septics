using AkersSeptics.Core.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

public class EfAppointmentStore : IAppointmentStore
{
    private readonly AppDbContext _db;

    public EfAppointmentStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<Appointment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Appointments.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Appointment?> GetByManageTokenAsync(string manageToken, CancellationToken cancellationToken = default) =>
        _db.Appointments.FirstOrDefaultAsync(a => a.ManageToken == manageToken, cancellationToken);

    public async Task UpdateAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        _db.Appointments.Update(appointment);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
