# Zoho API Discovery Spike (Markate replacement evaluation)

Companion to `markate-discovery-spike.md`. Records what is known/assumed
about Zoho's API surface as a candidate replacement for Markate, and the
fallback chosen per object so `ZohoCrmClient` / `ZohoBooksPaymentProvider`
did not block on every open question being answered.

**Verification standard (updated):** earlier passes over this doc marked
several rows "Confirmed" based on a throwaway console harness and an ngrok
capture of a manually-fired Zoho workflow webhook. That proves the Zoho API
itself behaves as described, but it never proved the *site* actually
produces that behavior end-to-end — no row here has yet been verified by
clicking through the real site UI (the Contact form, the Schedule page, the
Estimator) and then checking the result inside Zoho's own web UI (CRM /
FSM / Books). `zoho-credential-retrofit-roadmap.md` now tracks that
real-UI verification as a set of vertical slices; rows below have been
walked back from "Confirmed" to "Confirmed against the API only" until
their matching slice is done.

| Object | Usable API? | Decision for this slice |
| --- | --- | --- |
| Customers / Leads (CRUD) | Confirmed — Zoho CRM's REST API is self-serve, gated only by the "Zoho CRM API Access" profile permission (on by default for admins), no vendor approval queue (unlike Markate's api@markate.com request process) | `ZohoCrmClient.UpsertCustomerAsync`/`CreateLeadAsync` implemented against the Contacts/Leads modules (`crm/v6/Contacts`, `crm/v6/Leads`). Field mapping (`Last_Name`, `Mailing_Street`, etc.) confirmed **against the real site**, not just the API: a lead submitted through the actual Contact page form synced to Zoho CRM and was observed via `GET /api/leads/{id}/status` flipping to `SyncedToCrm` with a populated `MarkateLeadId` (`zoho-credential-retrofit-roadmap.md` Step 1, 2026-12-17). Estimator-path verification is still outstanding — that is Step 3 of the roadmap. |
| Jobs / scheduling availability | **Fully confirmed, end-to-end, via the real site** (`zoho-credential-retrofit-roadmap.md` Step 2, 2026-12-24). Zoho CRM alone has no scheduling/dispatch object — this needs Zoho FSM (Field Service Management), a separate Zoho product/add-on. The full chain is live: `POST fsm/v1/Service_Resources/Available_TimeSlots` (scoped by `territory.id`, 48-hour-max `date_time_range`) returns real hourly technician slots; `POST fsm/v1/Contacts` → `GET fsm/v1/Contacts/<id>` → `POST fsm/v1/Work_Orders` → `POST fsm/v1/Service_Appointments` creates the booking, closing the earlier Work Order/line-item gap. Three real bugs were found and fixed via live human testing against the sandbox: (1) the availability request's `date_time_range` was tagged with a literal `Z` instead of the business's real `America/Chicago` offset, shifting every slot ~6 hours; (2) several response-shape mismatches (flat-array vs. module-wrapped vs. `details`-nested ids) were corrected against the real sandbox's actual JSON; (3) Postgres/Npgsql rejected any non-UTC `DateTimeOffset`, which only surfaced once bug (1) started returning correctly-offset real times — fixed with a model-wide EF Core UTC value converter. A real booking was completed through the live Schedule page and confirmed working by the user. | `GetAvailabilityAsync`/`CreateOrUpdateJobAsync` in `ZohoCrmClient.cs` implement the full chain above, gated by `ZohoOptions.FsmAvailabilityApiAvailable`/`FsmTerritoryId`/`FsmMaintenanceServiceId`/`FsmRepairDiagnosticServiceId`, and fail soft (not throw) on any HTTP error so the outbox retries. `AppDbContext.OnModelCreating` normalizes all `DateTimeOffset` columns to UTC before they reach Postgres. See `zoho-timezone-bug-PAUSED.md` for the full bug-by-bug writeup. |
| Contracts / invoices | Zoho Books has invoices/estimates; whether a "maintenance contract" maps to an invoice, estimate, or subscription object is unconfirmed | `CreateOrUpdateContractAsync` implemented against a placeholder FSM endpoint for now; this is the "highest-stakes write" the PRD calls out, so it stays routed through the outbox + manual-review queue, never a direct synchronous call from checkout, exactly as with Markate. |
| Payments | Zoho Books has a `customerpayments` API; exact request/response shape for charging a catalog plan by ID is a placeholder pending real docs/credentials | `ZohoBooksPaymentProvider` never accepts a caller-supplied amount, consistent with `IPaymentProvider`'s contract; swap the payload once confirmed. |
| Texting | Zoho does not offer a texting/SMS product comparable to Markate's — no change proposed here | `ISmsProvider` stays on `TwilioSmsProvider` regardless of which CRM provider (`Markate` or `Zoho`) is selected via the new `CrmProvider` configuration key. |
| Webhooks | Confirmed end-to-end against the real site (`zoho-credential-retrofit-roadmap.md` Step 1, 2026-12-17): Zoho CRM's workflow-rule webhook action sends its configured "Form Data" parameters as **custom HTTP request headers**, not as a JSON or form-urlencoded body — the captured request had `Content-Length: 0` while the mapped parameters (`EventId`, `EventType`) appeared as `Eventid`/`Eventtype` headers (ASP.NET Core header lookups are case-insensitive, so this is a non-issue for parsing) | `/webhooks/zoho` in `WebhookEndpoints.cs` reads `request.Headers["EventId"]`/`request.Headers["EventType"]` directly (no body/form parsing). A Zoho CRM workflow rule was pointed at an ngrok tunnel and fired when a lead created through the real site's Contact form was edited in Zoho's own UI; the handler matched it via `FindByMarkateLeadIdAsync` and called `MarkUpdatedViaWebhookAsync`, and `GET /api/leads/{id}/status` was observed flipping from `SyncedToCrm` to `UpdatedViaWebhook` with a fresh `LastCrmSyncAt` as a result — a real, site-visible effect, not just an `accepted` log line. (Gotcha worth noting: an ngrok free-tier tunnel dies silently the moment its terminal is closed, with no server-side error — restart it and re-point the Zoho workflow rule at the new URL if a delivery seems to vanish.) |
| Custom fields (System Record, Feature 08) | Zoho CRM supports custom fields; not yet mapped | Not addressed in this slice; flagged for Feature 08 alongside the equivalent Markate item. |

## Why this was evaluated

Markate's developer API requires requesting access via api@markate.com, is
subject to vendor approval (and revocation) at Markate's discretion, and is
billed as a paid add-on on top of the base subscription. Zoho CRM's REST
API, by contrast, has no separate developer signup or approval process —
any profile with the "Zoho CRM API Access" permission (admins, by default)
can call it immediately via standard OAuth 2.0.

Zoho CRM alone does not cover scheduling/dispatch; a full Markate
replacement requires Zoho FSM in addition to Zoho CRM and Zoho Books
(invoicing/payments) — effectively the Zoho One bundle, not a single
product swap.

## Architecture impact

No caller changes were required to scaffold this. `ICrmClient`,
`ISmsProvider`, `IPaymentProvider` (Feature 02) already isolated the vendor
behind an interface; this spike added `ZohoCrmClient` and
`ZohoBooksPaymentProvider` as alternate implementations, selected via the
new `CrmProvider` configuration key (`"Markate"` or `"Zoho"`) read in
`AkersSeptics.Integrations.ServiceCollectionExtensions.AddMarkateIntegrations`.

## Action items before production go-live on Zoho

`CrmProvider` now defaults to `Zoho` (see `appsettings.json`). The items below
are tracked as vertical slices in `zoho-credential-retrofit-roadmap.md`: each
one is only "done" once it has been exercised from the real site's own UI
(Contact form, Schedule page, Estimator, or a minimal Feature 07 checkout) and
the result has been visually confirmed inside Zoho's own web UI (CRM / FSM /
Books) — an API-level console harness or a manually-fired test webhook does
not count as done on its own.

1. **Leads/Contacts via the site.** Done for the Contact form
   (`zoho-credential-retrofit-roadmap.md` Step 1, 2026-12-17) — a real lead
   submitted through the site's Contact form landed in Zoho CRM with the
   right fields populated, confirmed via `GET /api/leads/{id}/status`
   flipping to `SyncedToCrm`. **Still open:** the Estimator path.
   → `zoho-credential-retrofit-roadmap.md` Step 3 (Estimator).
2. **Webhook round-trip via the site.** Done
   (`zoho-credential-retrofit-roadmap.md` Step 1, 2026-12-17) — a Contact/
   Lead created through the site's own Contact form was edited in Zoho CRM;
   `/webhooks/zoho` received and dedupped the delivery and now has a real
   visible effect (`MarkUpdatedViaWebhookAsync` on the matching local
   `Lead`, observable via `GET /api/leads/{id}/status` flipping to
   `UpdatedViaWebhook`) — the dispatch `TODO` that used to be in
   `WebhookEndpoints.cs` is resolved.
3. **FSM scheduling via the site.** Confirm whether Zoho FSM is licensed,
   obtain its real API documentation, and use the site's own Schedule page to
   book a real appointment, confirming it shows up as a Service Appointment
   in Zoho FSM's UI and that real availability (not the "we'll confirm by
   text" fallback) renders in the picker if an availability-read endpoint
   exists.
   → `zoho-credential-retrofit-roadmap.md` Step 2.
4. **Zoho Books object + payment via the site.** Confirm the correct Zoho
   Books object (invoice vs. estimate vs. subscription) for a fixed-price
   maintenance contract, then exercise a real charge from the site's own
   checkout UI (built as part of this slice, since Feature 07 isn't built
   yet) and confirm the invoice/payment appears in Zoho Books' UI.
   → `zoho-credential-retrofit-roadmap.md` Step 4.
5. Token refresh: Done. `ZohoTokenProvider` (singleton) caches
   the access token and refreshes it from `Zoho:RefreshToken` via
   `Zoho:AccountsBaseUrl` whenever it is missing or within 60 seconds of
   expiry; `ZohoAuthHandler` (a `DelegatingHandler` attached to every Zoho
   `HttpClient`) asks it for a current token on each outgoing request
   instead of a header being set once at client construction. Remaining
   setup: perform the one-time interactive OAuth consent flow in the Zoho
   API Console to obtain a real `Zoho:RefreshToken` (self-client or
   server-based flow, scopes `ZohoCRM.modules.ALL`, `ZohoFSM.*`,
   `ZohoBooks.fullaccess.all` as applicable) and store it via user-secrets/
   vault — `Zoho:AccessToken` remains as a manual/sandbox-only fallback used
   only when no refresh token is configured. Also confirm `Zoho:AccountsBaseUrl`
   matches the data center (`.com`/`.eu`/`.in`/etc.) the org was created in.
   This item is backend-only infra with no site-UI component, so it is not
   part of the vertical-slice re-verification above.
6. Add a `/webhooks/zoho` endpoint: Done, including the full site-driven
   round-trip. It is live in `WebhookEndpoints.cs`, shares
   `IWebhookEventStore`'s idempotent `(Source, EventId)` storage with the
   legacy `/webhooks/markate` route, reads `EventId`/`EventType` from HTTP
   request headers (Zoho's real wire format — see the Webhooks row above),
   and now dispatches to a real application effect: it looks up the local
   `Lead` by `MarkateLeadId` and calls `MarkUpdatedViaWebhookAsync`,
   confirmed end-to-end by editing a site-created lead in Zoho CRM and
   watching `GET /api/leads/{id}/status` flip to `UpdatedViaWebhook`
   (`zoho-credential-retrofit-roadmap.md` Step 1, 2026-12-17).
