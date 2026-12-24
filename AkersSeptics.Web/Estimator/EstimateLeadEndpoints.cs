using AkersSeptics.Core.Estimator;

namespace AkersSeptics.Web.Estimator;

/// <summary>
/// POST endpoint backing the estimator result screen's "Book this visit"
/// and "Text me this estimate" buttons
/// (Features/05-repair-estimator-rules-engine/04-lead-outbox-integration.md).
/// Rate limiting mirrors the "leads" policy used by the contact form and
/// scheduler for the same basic bot protection.
/// </summary>
public static class EstimateLeadEndpoints
{
    public static void MapEstimateLeadEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/estimator/leads", async (
                EstimateLeadApiRequest request,
                EstimateLeadService service,
                HttpContext httpContext,
                CancellationToken ct) =>
            {
                if (!Enum.TryParse<RepairType>(request.RepairType, ignoreCase: true, out var repairType))
                {
                    return Results.Ok(new EstimateLeadApiResponse(false, null, string.Empty, ["Please choose a valid repair type."]));
                }

                if (!Enum.TryParse<EstimateLeadAction>(request.Action, ignoreCase: true, out var action))
                {
                    return Results.Ok(new EstimateLeadApiResponse(false, null, string.Empty, ["Please choose a valid action."]));
                }

                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                var result = await service.SubmitAsync(
                    new EstimateLeadRequest(
                        repairType,
                        request.AnswersJson ?? "{}",
                        request.Low,
                        request.High,
                        request.EstimateRuleId,
                        request.AppliedModifierIds ?? string.Empty,
                        action,
                        request.Name ?? string.Empty,
                        request.Phone ?? string.Empty,
                        request.Email,
                        request.SmsConsentGiven,
                        ip),
                    ct);

                return Results.Ok(new EstimateLeadApiResponse(result.Success, result.EstimateId, result.ConfirmationMessage, result.ValidationErrors));
            })
            .RequireRateLimiting("leads");
    }
}

public sealed record EstimateLeadApiRequest(
    string RepairType,
    string? AnswersJson,
    decimal Low,
    decimal High,
    Guid EstimateRuleId,
    string? AppliedModifierIds,
    string Action,
    string? Name,
    string? Phone,
    string? Email,
    bool SmsConsentGiven);

public sealed record EstimateLeadApiResponse(bool Success, Guid? EstimateId, string ConfirmationMessage, IReadOnlyList<string> ValidationErrors);
