namespace AkersSeptics.Core.Scheduling;

/// <summary>
/// Local record of a scheduling request, written immediately so the flow
/// never blocks or fails due to a Markate outage (mirrors
/// <c>AkersSeptics.Core.Leads.Lead</c> from Features/03). The Markate
/// job write happens asynchronously via the outbox; <see cref="MarkateJobId"/>
/// is populated once that write succeeds.
/// </summary>
public class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required SchedulingServiceType ServiceType { get; set; }

    public bool IsEmergency { get; set; }

    public string? Description { get; set; }

    public required string Address { get; set; }

    public required string ServiceAreaZip { get; set; }

    public string? LidOrPanelLocation { get; set; }

    public string? GateCode { get; set; }

    public bool? HasPets { get; set; }

    public string? ParkingNotes { get; set; }

    public DateTimeOffset WindowStart { get; set; }

    public DateTimeOffset WindowEnd { get; set; }

    public required string Name { get; set; }

    public required string Phone { get; set; }

    public string? Email { get; set; }

    public Guid? ConsentId { get; set; }

    public required string Source { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Requested;

    public string? MarkateJobId { get; set; }

    /// <summary>Opaque token embedded in the reschedule/cancel links sent in the confirmation text.</summary>
    public string ManageToken { get; set; } = Guid.NewGuid().ToString("N");

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? CancelledAt { get; set; }
}

/// <summary>
/// A ~10-minute hold on a time window, taken while the customer fills in
/// the rest of the scheduling flow, to prevent double-booking
/// (Features/04-online-scheduling.md). Broadcast over SignalR via
/// <c>SchedulingHub</c> so other in-flight sessions see the window disappear
/// immediately rather than only on final availability re-check.
/// </summary>
public class SlotHold
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string ServiceAreaZip { get; set; }

    public DateTimeOffset WindowStart { get; set; }

    public DateTimeOffset WindowEnd { get; set; }

    public required string HolderSessionId { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public bool Released { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
