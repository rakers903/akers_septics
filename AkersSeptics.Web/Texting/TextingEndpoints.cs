using AkersSeptics.Core.Staffing;
using AkersSeptics.Core.Texting;

namespace AkersSeptics.Web.Texting;

/// <summary>
/// Endpoints backing the staff texting inbox
/// (Features/06-two-way-texting-compliance/02-inbox-logging.md). All routes
/// require an authenticated staff session (<see cref="StaffAuthorization.AnyStaffPolicy"/>)
/// — this is internal tooling, not customer-facing.
/// </summary>
public static class TextingEndpoints
{
    public static void MapTextingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/texting").RequireAuthorization(StaffAuthorization.AnyStaffPolicy);

        group.MapGet("/threads", async (ITextingStore store, CancellationToken ct) =>
        {
            var threads = await store.GetThreadsAsync(ct);
            return Results.Ok(threads.Select(ToResponse));
        });

        group.MapGet("/threads/{threadId:guid}/messages", async (Guid threadId, ITextingStore store, CancellationToken ct) =>
        {
            var messages = await store.GetMessagesAsync(threadId, ct);
            return Results.Ok(messages.Select(m => new TextMessageResponse(
                m.Id, m.ThreadId, m.Direction.ToString(), m.Body, m.CannedReplyName, m.CreatedAt)));
        });

        group.MapPost("/threads/{threadId:guid}/reply", async (
            Guid threadId,
            SendReplyRequest request,
            TextingService service,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Body))
            {
                return Results.BadRequest(new { error = "Reply body is required." });
            }

            var message = await service.SendReplyAsync(threadId, request.Body.Trim(), request.CannedReplyName, ct);
            return Results.Ok(new TextMessageResponse(
                message.Id, message.ThreadId, message.Direction.ToString(), message.Body, message.CannedReplyName, message.CreatedAt));
        });

        group.MapPost("/threads/{threadId:guid}/assign", async (
            Guid threadId,
            HttpContext httpContext,
            IStaffUserStore staffUserStore,
            TextingService service,
            CancellationToken ct) =>
        {
            var staffUserId = Guid.Parse(httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
            var staffUser = await staffUserStore.FindByIdAsync(staffUserId, ct);
            if (staffUser is null)
            {
                return Results.Unauthorized();
            }

            await service.AssignAsync(threadId, staffUser, ct);
            return Results.Ok();
        });

        group.MapPost("/threads/{threadId:guid}/resolve", async (Guid threadId, TextingService service, CancellationToken ct) =>
        {
            await service.ResolveAsync(threadId, ct);
            return Results.Ok();
        });

        group.MapGet("/canned-replies", async (ICannedReplyStore store, CancellationToken ct) =>
        {
            var replies = await store.GetActiveAsync(ct);
            return Results.Ok(replies.Select(r => new CannedReplyResponse(r.Id, r.Name, r.Body)));
        });

        group.MapGet("/threads/{threadId:guid}/system-record", async (
            Guid threadId,
            ITextingStore textingStore,
            ISystemRecordLookup systemRecordLookup,
            CancellationToken ct) =>
        {
            var thread = await textingStore.FindThreadByIdAsync(threadId, ct);
            if (thread is null)
            {
                return Results.NotFound();
            }

            var summary = await systemRecordLookup.GetByPhoneAsync(thread.CustomerPhone, ct);
            return Results.Ok(summary);
        });
    }

    private static TextThreadResponse ToResponse(TextThread t) => new(
        t.Id, t.CustomerPhone, t.CustomerName, t.Status.ToString(), t.AssignedToDisplayName, t.LastMessageAt);
}

public sealed record TextThreadResponse(Guid Id, string CustomerPhone, string? CustomerName, string Status, string? AssignedToDisplayName, DateTimeOffset LastMessageAt);

public sealed record TextMessageResponse(Guid Id, Guid ThreadId, string Direction, string Body, string? CannedReplyName, DateTimeOffset CreatedAt);

public sealed record SendReplyRequest(string? Body, string? CannedReplyName);

public sealed record CannedReplyResponse(Guid Id, string Name, string Body);
