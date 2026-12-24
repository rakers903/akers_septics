namespace AkersSeptics.Core.Scheduling;

/// <summary>Persistence abstraction for appointments, kept separate from EF Core so <see cref="SchedulingService"/> is unit-testable without a database.</summary>
public interface IAppointmentStore
{
    Task AddAsync(Appointment appointment, CancellationToken cancellationToken = default);

    Task<Appointment?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Appointment?> GetByManageTokenAsync(string manageToken, CancellationToken cancellationToken = default);

    Task UpdateAsync(Appointment appointment, CancellationToken cancellationToken = default);
}

/// <summary>Persistence abstraction for slot holds.</summary>
public interface ISlotHoldStore
{
    Task AddAsync(SlotHold hold, CancellationToken cancellationToken = default);

    /// <summary>True if an active (unreleased, unexpired) hold overlaps the given window for another session.</summary>
    Task<bool> HasConflictingHoldAsync(
        string serviceAreaZip,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        string excludingSessionId,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken = default);

    Task<SlotHold?> GetAsync(Guid holdId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Real-time slot-hold broadcast, backed by SignalR in AkersSeptics.Web
/// (<c>SchedulingHub</c>). Kept as an interface here so Core/service logic
/// stays testable without a live hub connection.
/// </summary>
public interface ISlotHoldNotifier
{
    Task NotifySlotHeldAsync(string serviceAreaZip, DateTimeOffset windowStart, DateTimeOffset windowEnd, CancellationToken cancellationToken = default);

    Task NotifySlotReleasedAsync(string serviceAreaZip, DateTimeOffset windowStart, DateTimeOffset windowEnd, CancellationToken cancellationToken = default);
}
