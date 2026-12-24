using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Texting;
using AkersSeptics.Core.Webhooks;
using Microsoft.Extensions.Logging;

namespace AkersSeptics.Web.Webhooks;

/// <summary>
/// Inbound webhook endpoints for Zoho (CRM/FSM/Books) events, SMS delivery
/// receipts, and payment events. The legacy <c>/webhooks/markate</c> route is
/// kept for backward compatibility while <c>Markate</c> adapters still exist
/// behind <see cref="AkersSeptics.Core.Integrations.Crm.ICrmClient"/>. Every
/// handler records the provider's event ID through
/// <see cref="IWebhookEventStore"/> before doing any work, so a replayed
/// delivery is a no-op (project_start_revised.md Section 3, principle 5).
/// </summary>
public static class WebhookEndpoints
{
    public static void MapWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        // Inbound provider webhooks (Zoho, Twilio, etc.) are server-to-server
        // POSTs with no browser-issued antiforgery token, so the group must
        // opt out of the antiforgery validation applied globally via
        // app.UseAntiforgery() in Program.cs — otherwise every delivery is
        // rejected with "A valid antiforgery token was not provided".
        var group = app.MapGroup("/webhooks").DisableAntiforgery();

        group.MapPost("/zoho", async (
            HttpRequest request,
            IWebhookEventStore store,
            ILeadStore leadStore,
            ILogger<ZohoWebhookDispatchMarker> logger,
            CancellationToken ct) =>
        {
            // Zoho CRM's workflow-rule webhook action does NOT send its configured
            // "Form Data" parameters in the POST body — confirmed live against the
            // sandbox via ngrok request capture: the request arrives with
            // Content-Length: 0 (empty body) while the parameters we mapped
            // ("EventId" -> Leads Lead ID, "EventType" -> literal "Contact.edit")
            // show up instead as custom HTTP request headers ("Eventid", "Eventtype").
            // ASP.NET Core's header dictionary is case-insensitive, so plain
            // request.Headers["EventId"] lookups work regardless of Zoho's casing.
            // There is therefore no body to read and no antiforgery/form-binding
            // concern here at all.
            var eventId = request.Headers["EventId"].ToString();
            var eventType = request.Headers["EventType"].ToString();

            if (string.IsNullOrEmpty(eventId))
            {
                return Results.BadRequest(new { error = "Missing EventId" });
            }

            var isNew = await store.TryMarkProcessedAsync("zoho", eventId, ct);
            if (!isNew)
            {
                return Results.Ok(new { status = "duplicate-ignored" });
            }

            // Dispatch: the webhook was configured on Zoho CRM's Leads/Contacts
            // module (per the comment above), so "EventId" is that record's
            // Zoho CRM ID. Look up the local lead whose outbox write produced
            // that same remote ID and mark it updated, giving this endpoint a
            // real, observable effect on the site's own data instead of only
            // logging "accepted" (Features/docs/zoho-credential-retrofit-roadmap.md
            // Step 1).
            var lead = await leadStore.FindByMarkateLeadIdAsync(eventId, ct);
            if (lead is null)
            {
                logger.LogWarning(
                    "Zoho webhook {EventType} for CRM record {EventId} did not match any local lead (not yet synced, or not a lead/contact event)",
                    eventType,
                    eventId);
                return Results.Ok(new { status = "accepted", matched = false });
            }

            await leadStore.MarkUpdatedViaWebhookAsync(lead.Id, ct);
            return Results.Ok(new { status = "accepted", matched = true, leadId = lead.Id });
        }).DisableAntiforgery();

        group.MapPost("/markate", async (MarkateWebhookPayload payload, IWebhookEventStore store, CancellationToken ct) =>
        {
            var isNew = await store.TryMarkProcessedAsync("markate", payload.EventId, ct);
            if (!isNew)
            {
                return Results.Ok(new { status = "duplicate-ignored" });
            }

            // TODO (Feature 03+): dispatch payload.EventType to the relevant
            // application service (lead sync, job status, etc.).
            return Results.Ok(new { status = "accepted" });
        }).DisableAntiforgery();

        group.MapPost("/sms-status", async (SmsStatusWebhookPayload payload, IWebhookEventStore store, CancellationToken ct) =>
        {
            var isNew = await store.TryMarkProcessedAsync("sms", payload.MessageSid, ct);
            if (!isNew)
            {
                return Results.Ok(new { status = "duplicate-ignored" });
            }

            // Delivery-status callback only (message already recorded by
            // TextingService.SendReplyAsync at send time) — no further
            // action needed beyond de-duplication above. A future slice
            // could persist Status onto the TextMessage row for a
            // delivered/undelivered indicator in the inbox UI.
            return Results.Ok(new { status = "accepted" });
        }).DisableAntiforgery();

        // Twilio's inbound-SMS webhook (configured on the business's Twilio
        // number as the "A message comes in" callback) — not to be confused
        // with /sms-status above, which is the *outbound* delivery-receipt
        // callback. Twilio posts this as application/x-www-form-urlencoded,
        // not JSON, so the handler reads HttpRequest.Form directly rather
        // than binding a JSON body.
        group.MapPost("/sms-inbound", async (
            HttpRequest request,
            IWebhookEventStore store,
            TextingService textingService,
            CancellationToken ct) =>
        {
            var form = await request.ReadFormAsync(ct);
            var messageSid = form["MessageSid"].ToString();
            var fromPhone = form["From"].ToString();
            var body = form["Body"].ToString();

            if (string.IsNullOrEmpty(messageSid) || string.IsNullOrEmpty(fromPhone))
            {
                return Results.BadRequest(new { error = "Missing MessageSid/From" });
            }

            var isNew = await store.TryMarkProcessedAsync("sms-inbound", messageSid, ct);
            if (!isNew)
            {
                return Results.Ok(new { status = "duplicate-ignored" });
            }

            await textingService.RecordInboundAsync(fromPhone, body, messageSid, ct);
            return Results.Ok(new { status = "accepted" });
        }).DisableAntiforgery();

        group.MapPost("/payment-events", async (PaymentWebhookPayload payload, IWebhookEventStore store, CancellationToken ct) =>
        {
            var isNew = await store.TryMarkProcessedAsync("payment", payload.EventId, ct);
            if (!isNew)
            {
                return Results.Ok(new { status = "duplicate-ignored" });
            }

            // TODO (Feature 07): reconcile contract/order status.
            return Results.Ok(new { status = "accepted" });
        }).DisableAntiforgery();
    }
}

/// <summary>Marker type only used to scope <see cref="ILogger{TCategoryName}"/> for the <c>/webhooks/zoho</c> handler (a minimal API lambda has no natural class to log against).</summary>
public sealed class ZohoWebhookDispatchMarker;

public sealed record ZohoWebhookPayload(string EventId, string EventType, string? Payload);

public sealed record MarkateWebhookPayload(string EventId, string EventType, string? Payload);

public sealed record SmsStatusWebhookPayload(string MessageSid, string Status);

public sealed record PaymentWebhookPayload(string EventId, string Status, long? AmountCents);
