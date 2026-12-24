namespace AkersSeptics.Core.Texting;

/// <summary>
/// Read-only lookup of a customer's local "system record" (recent leads and
/// scheduling appointments) by phone number, for the staff inbox's
/// "system-record sidebar" acceptance criterion
/// (Features/06-two-way-texting-compliance/02-inbox-logging.md). Mirrors
/// <c>project_start_revised.md</c>'s "System record" concept (system type,
/// tank/aerator details, access notes, contract status, repair history,
/// mirrored from Zoho CRM) only insofar as the fields already captured
/// locally (leads, appointments/access notes) — it does not call Zoho live.
/// </summary>
public interface ISystemRecordLookup
{
    Task<SystemRecordSummary> GetByPhoneAsync(string customerPhone, CancellationToken cancellationToken = default);
}

public sealed record SystemRecordSummary(
    IReadOnlyList<SystemRecordLead> Leads,
    IReadOnlyList<SystemRecordAppointment> Appointments);

public sealed record SystemRecordLead(Guid Id, string Name, string ServiceType, string Status, DateTimeOffset CreatedAt, string? Message);

public sealed record SystemRecordAppointment(
    Guid Id,
    string ServiceType,
    string Status,
    string Address,
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    string? LidOrPanelLocation,
    string? GateCode,
    bool? HasPets,
    string? ParkingNotes);
