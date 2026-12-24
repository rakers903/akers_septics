using System.Text;
using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Web.Scheduling;

/// <summary>
/// Builds a minimal RFC 5545 `.ics` file for an appointment confirmation
/// download (Features/04-online-scheduling.md "Confirmation text and .ics
/// download sent on success"). No external calendar library is needed for
/// a single VEVENT.
/// </summary>
public static class IcsBuilder
{
    public static string Build(Appointment appointment)
    {
        var summary = appointment.ServiceType switch
        {
            SchedulingServiceType.RepairDiagnostic => "Akers Septics: Repair Diagnostic Visit",
            SchedulingServiceType.MaintenanceContractMeeting => "Akers Septics: Maintenance Contract Meeting",
            _ => "Akers Septics Appointment",
        };

        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine("PRODID:-//Akers Septics//Online Scheduling//EN");
        sb.AppendLine("BEGIN:VEVENT");
        sb.AppendLine($"UID:{appointment.Id}@akersseptics.com");
        sb.AppendLine($"DTSTAMP:{FormatUtc(appointment.CreatedAt)}");
        sb.AppendLine($"DTSTART:{FormatUtc(appointment.WindowStart)}");
        sb.AppendLine($"DTEND:{FormatUtc(appointment.WindowEnd)}");
        sb.AppendLine($"SUMMARY:{Escape(summary)}");
        sb.AppendLine($"LOCATION:{Escape(appointment.Address)}");
        if (!string.IsNullOrWhiteSpace(appointment.Description))
        {
            sb.AppendLine($"DESCRIPTION:{Escape(appointment.Description)}");
        }
        sb.AppendLine("END:VEVENT");
        sb.AppendLine("END:VCALENDAR");

        return sb.ToString();
    }

    private static string FormatUtc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");

    private static string Escape(string value) => value
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\n", "\\n");
}
