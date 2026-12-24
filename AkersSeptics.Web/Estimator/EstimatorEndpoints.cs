using AkersSeptics.Core.Estimator;
using AkersSeptics.Core.Scheduling;

namespace AkersSeptics.Web.Estimator;

/// <summary>
/// Backs the estimator flow UI (Features/05-repair-estimator-rules-engine/
/// 02-estimator-flow-ui.md): lets the WebAssembly client recompute the live
/// range from <see cref="EstimatorEngine"/> as the customer answers each
/// screen, without exposing the rules engine or EF store to the client.
/// Also reports whether the ZIP is in the service area (reusing
/// <see cref="IServiceAreaValidator"/> from Feature 04) so the ZIP step can
/// show the same message used during scheduling.
/// </summary>
public static class EstimatorEndpoints
{
    public static void MapEstimatorEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/estimator/calculate", async (
                EstimatorCalculateRequest request,
                EstimatorEngine engine,
                IServiceAreaValidator serviceAreaValidator,
                CancellationToken ct) =>
            {
                if (!Enum.TryParse<RepairType>(request.RepairType, ignoreCase: true, out var repairType))
                {
                    return Results.Ok(new EstimatorCalculateResponse(false, 0, 0, Guid.Empty, 0, [], true,
                        "Please choose a valid repair type."));
                }

                var inServiceArea = string.IsNullOrWhiteSpace(request.Zip)
                    || serviceAreaValidator.IsInServiceArea(request.Zip);

                try
                {
                    var result = await engine.CalculateAsync(
                        new EstimateRequest(
                            repairType,
                            new HashSet<string>(request.TriggeredFactors ?? []),
                            request.AnswersJson ?? "{}"),
                        ct);

                    return Results.Ok(new EstimatorCalculateResponse(
                        true,
                        result.Low,
                        result.High,
                        result.EstimateRuleId,
                        result.RuleVersion,
                        result.AppliedModifiers
                            .Select(m => new AppliedModifierResponse(m.ModifierId, m.Trigger, m.LowDelta, m.HighDelta, m.Reason))
                            .ToList(),
                        inServiceArea,
                        null));
                }
                catch (EstimateRuleNotFoundException)
                {
                    return Results.Ok(new EstimatorCalculateResponse(false, 0, 0, Guid.Empty, 0, [], inServiceArea,
                        "We don't have pricing configured for that repair type yet. Please call us for an estimate."));
                }
            })
            .RequireRateLimiting("leads");
    }
}

/// <summary>
/// Wire request from the estimator flow UI. <see cref="TriggeredFactors"/>
/// is the set of modifier trigger keys matched from the customer's answers
/// so far (built client-side as each step is answered); <see cref="AnswersJson"/>
/// is the full answer record, persisted verbatim with the estimate in
/// Features/05 sub-feature 04.
/// </summary>
public sealed record EstimatorCalculateRequest(
    string RepairType,
    IReadOnlyList<string>? TriggeredFactors,
    string? AnswersJson,
    string? Zip);

public sealed record AppliedModifierResponse(Guid ModifierId, string Trigger, decimal LowDelta, decimal HighDelta, string Reason);

public sealed record EstimatorCalculateResponse(
    bool Success,
    decimal Low,
    decimal High,
    Guid EstimateRuleId,
    int RuleVersion,
    IReadOnlyList<AppliedModifierResponse> AppliedModifiers,
    bool InServiceArea,
    string? Error);
