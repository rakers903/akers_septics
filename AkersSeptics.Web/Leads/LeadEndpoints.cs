using AkersSeptics.Core.Leads;

namespace AkersSeptics.Web.Leads;

/// <summary>
/// POST endpoint backing the contact/quick-quote form
/// (Features/03-lead-capture-consent-outbox.md). Rate limiting is applied
/// via the "leads" policy registered in <c>Program.cs</c>; a hidden
/// honeypot field (<see cref="LeadSubmitRequest.Website"/>) provides basic
/// bot protection without a CAPTCHA.
/// </summary>
public static class LeadEndpoints
{
    public static void MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/leads", async (
                LeadSubmitRequest request,
                LeadSubmissionService service,
                HttpContext httpContext,
                CancellationToken ct) =>
            {
                // Honeypot: real users never populate this hidden field.
                // Bots that fill every input get a fake "success" response
                // so they do not learn the field is a trap, but nothing is stored.
                if (!string.IsNullOrWhiteSpace(request.Website))
                {
                    return Results.Ok(new LeadSubmitResponse(true, LeadConfirmation.Message, [], null));
                }

                if (!Enum.TryParse<LeadServiceType>(request.ServiceType, ignoreCase: true, out var serviceType))
                {
                    return Results.Ok(new LeadSubmitResponse(false, string.Empty, ["Please choose a valid service type."], null));
                }

                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                var result = await service.SubmitAsync(
                    new LeadSubmissionRequest(
                        request.Name ?? string.Empty,
                        request.Phone ?? string.Empty,
                        request.Email,
                        request.Message,
                        serviceType,
                        request.SmsConsentGiven,
                        "website-contact-form",
                        ip),
                    ct);

                return Results.Ok(new LeadSubmitResponse(result.Success, result.ConfirmationMessage, result.ValidationErrors, result.LeadId));
            })
            .RequireRateLimiting("leads");

        // Minimal status read-back so a real /webhooks/zoho dispatch effect
        // (lead status updated from a live Zoho CRM edit) is observable
        // through the site itself, not just the database directly — per
        // Features/docs/zoho-credential-retrofit-roadmap.md Step 1. The
        // lead's own GUID (returned only to the submitter in the original
        // POST response flow, never listed anywhere) is the access control:
        // there is no enumeration/listing endpoint.
        app.MapGet("/api/leads/{id:guid}/status", async (
            Guid id,
            ILeadStore leadStore,
            CancellationToken ct) =>
        {
            var lead = await leadStore.FindByIdAsync(id, ct);
            return lead is null
                ? Results.NotFound()
                : Results.Ok(new LeadStatusResponse(lead.Id, lead.Status.ToString(), lead.MarkateLeadId, lead.LastCrmSyncAt));
        });
    }
}

/// <summary>Wire payload from the contact form. <see cref="Website"/> is a hidden honeypot field, never shown or filled by real users.</summary>
public sealed record LeadSubmitRequest(
    string? Name,
    string? Phone,
    string? Email,
    string? Message,
    string ServiceType,
    bool SmsConsentGiven,
    string? Website);

public sealed record LeadSubmitResponse(bool Success, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors, Guid? LeadId);

/// <summary>Response for the `/api/leads/{id}/status` read-back endpoint, used to verify the `/webhooks/zoho` dispatch effect from the real site.</summary>
public sealed record LeadStatusResponse(Guid LeadId, string Status, string? MarkateLeadId, DateTimeOffset? LastCrmSyncAt);
