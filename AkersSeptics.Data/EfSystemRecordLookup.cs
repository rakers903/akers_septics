using AkersSeptics.Core.Texting;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

/// <summary>
/// EF-backed <see cref="ISystemRecordLookup"/>: reads the local leads and
/// appointments tables by phone number for the staff inbox's system-record
/// sidebar. Deliberately reads <see cref="AppDbContext"/> directly rather
/// than through <c>ILeadStore</c>/<c>IAppointmentStore</c> (neither exposes
/// a "find all by phone" query) — read-only, so this does not add any write
/// coupling between Texting and Leads/Scheduling.
/// </summary>
public class EfSystemRecordLookup : ISystemRecordLookup
{
    private readonly AppDbContext _db;

    public EfSystemRecordLookup(AppDbContext db)
    {
        _db = db;
    }

    public async Task<SystemRecordSummary> GetByPhoneAsync(string customerPhone, CancellationToken cancellationToken = default)
    {
        var leads = await _db.Leads
            .Where(l => l.Phone == customerPhone)
            .OrderByDescending(l => l.CreatedAt)
            .Take(10)
            .Select(l => new SystemRecordLead(l.Id, l.Name, l.ServiceType.ToString(), l.Status.ToString(), l.CreatedAt, l.Message))
            .ToListAsync(cancellationToken);

        var appointments = await _db.Appointments
            .Where(a => a.Phone == customerPhone)
            .OrderByDescending(a => a.WindowStart)
            .Take(10)
            .Select(a => new SystemRecordAppointment(
                a.Id,
                a.ServiceType.ToString(),
                a.Status.ToString(),
                a.Address,
                a.WindowStart,
                a.WindowEnd,
                a.LidOrPanelLocation,
                a.GateCode,
                a.HasPets,
                a.ParkingNotes))
            .ToListAsync(cancellationToken);

        return new SystemRecordSummary(leads, appointments);
    }
}
