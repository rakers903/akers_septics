using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Tests.Scheduling;

public class FakeAppointmentStore : IAppointmentStore
{
    public List<Appointment> Appointments { get; } = [];

    public Task AddAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        Appointments.Add(appointment);
        return Task.CompletedTask;
    }

    public Task<Appointment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Appointments.FirstOrDefault(a => a.Id == id));

    public Task<Appointment?> GetByManageTokenAsync(string manageToken, CancellationToken cancellationToken = default) =>
        Task.FromResult(Appointments.FirstOrDefault(a => a.ManageToken == manageToken));

    public Task UpdateAsync(Appointment appointment, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public class FakeSlotHoldStore : ISlotHoldStore
{
    public List<SlotHold> Holds { get; } = [];

    public Task AddAsync(SlotHold hold, CancellationToken cancellationToken = default)
    {
        Holds.Add(hold);
        return Task.CompletedTask;
    }

    public Task<bool> HasConflictingHoldAsync(
        string serviceAreaZip,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        string excludingSessionId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var hasConflict = Holds.Any(h =>
            h.ServiceAreaZip == serviceAreaZip
            && !h.Released
            && h.ExpiresAt > now
            && h.HolderSessionId != excludingSessionId
            && h.WindowStart < windowEnd
            && h.WindowEnd > windowStart);

        return Task.FromResult(hasConflict);
    }

    public Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken = default)
    {
        var hold = Holds.FirstOrDefault(h => h.Id == holdId);
        if (hold is not null)
        {
            hold.Released = true;
        }

        return Task.CompletedTask;
    }

    public Task<SlotHold?> GetAsync(Guid holdId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Holds.FirstOrDefault(h => h.Id == holdId));
}

public class FakeSlotHoldNotifier : ISlotHoldNotifier
{
    public List<(string Zip, DateTimeOffset Start, DateTimeOffset End)> Held { get; } = [];
    public List<(string Zip, DateTimeOffset Start, DateTimeOffset End)> Released { get; } = [];

    public Task NotifySlotHeldAsync(string serviceAreaZip, DateTimeOffset windowStart, DateTimeOffset windowEnd, CancellationToken cancellationToken = default)
    {
        Held.Add((serviceAreaZip, windowStart, windowEnd));
        return Task.CompletedTask;
    }

    public Task NotifySlotReleasedAsync(string serviceAreaZip, DateTimeOffset windowStart, DateTimeOffset windowEnd, CancellationToken cancellationToken = default)
    {
        Released.Add((serviceAreaZip, windowStart, windowEnd));
        return Task.CompletedTask;
    }
}

public class FakeServiceAreaValidator : IServiceAreaValidator
{
    public bool AllowAll { get; set; } = true;

    public HashSet<string> AllowedZips { get; } = [];

    public bool IsInServiceArea(string zip) => AllowAll || AllowedZips.Contains(zip);
}
