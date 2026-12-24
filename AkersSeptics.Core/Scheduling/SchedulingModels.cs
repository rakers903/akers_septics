namespace AkersSeptics.Core.Scheduling;

/// <summary>
/// Service types bookable through the online scheduler. Per
/// Features/04-online-scheduling.md "Out of Scope": no pumping/inspection
/// appointment types — repairs and maintenance-contract sales meetings only.
/// </summary>
public enum SchedulingServiceType
{
    RepairDiagnostic,
    MaintenanceContractMeeting,
}

public enum AppointmentStatus
{
    /// <summary>Held locally, awaiting Markate confirmation (always accepted even if Markate is down).</summary>
    Requested = 0,
    Confirmed = 1,
    Rescheduled = 2,
    Cancelled = 3,
}

/// <summary>Optional access questions reused from the estimator (project_start.md Section 6, "Online Scheduling").</summary>
public sealed record AccessQuestions(
    string? LidOrPanelLocation,
    string? GateCode,
    bool? HasPets,
    string? ParkingNotes);

/// <summary>Input to <see cref="SchedulingService.HoldSlotAsync"/>.</summary>
public sealed record SlotHoldRequest(
    string ServiceAreaZip,
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    string HolderSessionId);

public sealed record SlotHoldResult(bool Success, Guid? HoldId, DateTimeOffset? ExpiresAt, string? Error)
{
    public static SlotHoldResult Ok(Guid holdId, DateTimeOffset expiresAt) => new(true, holdId, expiresAt, null);

    public static SlotHoldResult Conflict(string error) => new(false, null, null, error);
}

/// <summary>Input to <see cref="SchedulingService.BookAsync"/>, built from the final scheduling-flow screen.</summary>
public sealed record BookingRequest(
    Guid? HoldId,
    SchedulingServiceType ServiceType,
    bool IsEmergency,
    string? Description,
    string Address,
    string ServiceAreaZip,
    AccessQuestions? AccessQuestions,
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    string Name,
    string Phone,
    string? Email,
    bool SmsConsentGiven,
    string Source,
    string IpAddress);

public sealed record BookingResult(bool Success, Guid? AppointmentId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors)
{
    public static BookingResult ValidationFailed(IReadOnlyList<string> errors) => new(false, null, string.Empty, errors);

    public static BookingResult Ok(Guid appointmentId, string confirmationMessage) =>
        new(true, appointmentId, confirmationMessage, []);
}

/// <summary>
/// Confirmation copy shown on a successful booking even when Markate is
/// unreachable at request time (project_start_revised.md Section 5).
/// </summary>
public static class BookingConfirmation
{
    public const string Message = "We received your request and will confirm by text shortly.";
}
