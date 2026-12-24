using AkersSeptics.Core.Integrations.Crm;
using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Web.Scheduling;

/// <summary>
/// Endpoints backing the online scheduling flow
/// (Features/04-online-scheduling.md). Rate limiting mirrors the "leads"
/// policy so the hold/book endpoints get the same basic bot protection as
/// the contact form.
/// </summary>
public static class SchedulingEndpoints
{
    public static void MapSchedulingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/scheduling/availability", async (
                string zip,
                DateOnly from,
                DateOnly to,
                ICrmClient crmClient,
                CancellationToken ct) =>
            {
                var slots = await crmClient.GetAvailabilityAsync(zip, from, to, ct);
                return Results.Ok(slots.Select(s => new AvailabilitySlotResponse(s.WindowStart, s.WindowEnd)));
            })
            .RequireRateLimiting("leads");

        app.MapPost("/api/scheduling/holds", async (
                SlotHoldApiRequest request,
                SchedulingService service,
                CancellationToken ct) =>
            {
                var result = await service.HoldSlotAsync(
                    new SlotHoldRequest(request.ServiceAreaZip, request.WindowStart, request.WindowEnd, request.SessionId),
                    ct);

                return Results.Ok(new SlotHoldApiResponse(result.Success, result.HoldId, result.ExpiresAt, result.Error));
            })
            .RequireRateLimiting("leads");

        app.MapPost("/api/scheduling/holds/{holdId:guid}/release", async (
                Guid holdId,
                SchedulingService service,
                CancellationToken ct) =>
            {
                await service.ReleaseHoldAsync(holdId, ct);
                return Results.Ok();
            })
            .RequireRateLimiting("leads");

        app.MapPost("/api/scheduling/bookings", async (
                BookingApiRequest request,
                SchedulingService service,
                HttpContext httpContext,
                CancellationToken ct) =>
            {
                if (!Enum.TryParse<SchedulingServiceType>(request.ServiceType, ignoreCase: true, out var serviceType))
                {
                    return Results.Ok(new BookingApiResponse(false, null, string.Empty, ["Please choose a valid service type."]));
                }

                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                var result = await service.BookAsync(
                    new BookingRequest(
                        request.HoldId,
                        serviceType,
                        request.IsEmergency,
                        request.Description,
                        request.Address ?? string.Empty,
                        request.ServiceAreaZip ?? string.Empty,
                        request.AccessQuestions,
                        request.WindowStart,
                        request.WindowEnd,
                        request.Name ?? string.Empty,
                        request.Phone ?? string.Empty,
                        request.Email,
                        request.SmsConsentGiven,
                        "website-scheduler",
                        ip),
                    ct);

                return Results.Ok(new BookingApiResponse(result.Success, result.AppointmentId, result.ConfirmationMessage, result.ValidationErrors));
            })
            .RequireRateLimiting("leads");

        app.MapPost("/api/scheduling/manage/{manageToken}/cancel", async (
                string manageToken,
                SchedulingService service,
                CancellationToken ct) =>
            {
                var cancelled = await service.CancelAsync(manageToken, ct);
                return cancelled ? Results.Ok() : Results.NotFound();
            });

        app.MapGet("/schedule/{appointmentId:guid}.ics", async (
                Guid appointmentId,
                IAppointmentStore appointmentStore,
                CancellationToken ct) =>
            {
                var appointment = await appointmentStore.GetAsync(appointmentId, ct);
                if (appointment is null)
                {
                    return Results.NotFound();
                }

                var ics = IcsBuilder.Build(appointment);
                return Results.File(System.Text.Encoding.UTF8.GetBytes(ics), "text/calendar", $"akers-septics-appointment-{appointment.Id}.ics");
            });
    }
}

public sealed record AvailabilitySlotResponse(DateTimeOffset WindowStart, DateTimeOffset WindowEnd);

public sealed record SlotHoldApiRequest(string ServiceAreaZip, DateTimeOffset WindowStart, DateTimeOffset WindowEnd, string SessionId);

public sealed record SlotHoldApiResponse(bool Success, Guid? HoldId, DateTimeOffset? ExpiresAt, string? Error);

public sealed record BookingApiRequest(
    Guid? HoldId,
    string ServiceType,
    bool IsEmergency,
    string? Description,
    string? Address,
    string? ServiceAreaZip,
    AccessQuestions? AccessQuestions,
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    string? Name,
    string? Phone,
    string? Email,
    bool SmsConsentGiven);

public sealed record BookingApiResponse(bool Success, Guid? AppointmentId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors);
