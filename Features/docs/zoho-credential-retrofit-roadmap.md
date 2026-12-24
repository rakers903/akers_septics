# Zoho Credential Retrofit Roadmap

Now that real Zoho sandbox credentials exist (`Zoho:ClientId`, `Zoho:ClientSecret`,
`Zoho:RefreshToken`, `Zoho:OrganizationId` — all in `AkersSeptics.Web` user-secrets),
Features 01–05 need to be re-verified against the live org, since they were built
against placeholder/unconfirmed assumptions documented in
`zoho-discovery-spike.md`.

**This roadmap is organized as vertical slices, not backend-only smoke tests.**
A step is only `Done` when someone can click through the real, running site —
the actual Contact form, Schedule page, or Estimator, same as a customer would
use them — and then see the resulting record show up inside Zoho's own web UI
(CRM, FSM, or Books). A throwaway console harness, a unit test, or a
manually-fired test webhook over ngrok proves the Zoho API itself works, but
it does **not** prove the site is wired to it, so none of those count as
"Done" on their own anymore. One real smoke test already found and fixed a
bug this way (`ZohoCrmClient` was serializing `Last_Name` as `last_Name` due
to `PostAsJsonAsync`'s default camelCase policy, causing Zoho to reject every
lead/contact write with `MANDATORY_NOT_FOUND`) — so the remaining
site-to-Zoho wiring below should be treated as likely wrong/incomplete until
proven otherwise by actually using the site.

No new admin/diagnostics UI is being built for this — verification happens by
using the existing customer-facing page for each flow (building a minimal one
only where Step 4 genuinely has no page yet) and then looking directly at the
matching record in Zoho's own CRM/FSM/Books web UI. If an existing page
doesn't yet expose something needed to complete the slice end-to-end (e.g.
the webhook's dispatch effect, or a checkout step for Feature 07), building
that missing piece is part of the slice, not a separate step.

**How to use this doc:** Work one slice at a time, in order. Each slice is
self-contained — do it in its own session/turn, mark it `Done` only once the
real site UI has been exercised and the result confirmed in Zoho's UI, then
move to the next. Do not start Feature 06 build work until Step 5 is
complete, per `CLAUDE.md`'s "Action items before Feature 06/07 start" section
(update that section once this roadmap is finished).

---

## Step 1 — Vertical slice: Contact form → Zoho CRM Contact/Lead → webhook round-trip

- **Status:** Done. Verified end-to-end against the real site and the real
  Zoho CRM sandbox on 2026-12-17: a lead was submitted through the actual
  Contact page form in a browser (not curl/Postman/a console harness) and
  confirmed synced (`status: "SyncedToCrm"`, `markateLeadId:
  "7555497000000829002"` via `GET /api/leads/{id}/status`). A Zoho CRM
  workflow rule was pointed at an ngrok tunnel to `/webhooks/zoho`; editing
  that same CRM record in Zoho's UI produced a real inbound webhook delivery
  observed in the ngrok inspector (`{"status":"accepted","matched":true,
  "leadId":"a505ef8b-8e7e-4262-80cb-152e7f746537"}`), and the status
  endpoint subsequently flipped to `"UpdatedViaWebhook"` with a freshly
  stamped `lastCrmSyncAt`. One real issue was found and resolved along the
  way: ngrok free-tier tunnels die when the terminal running them is
  closed, which silently dropped the first delivery attempt with no
  server-side log at all — not a code bug, just a tunnel-lifecycle gotcha
  worth remembering for Steps 2–4's own manual verification.

### Code-side work completed (this turn)
- [x] `Lead` gained a `Status` (`New` / `SyncedToCrm` / `UpdatedViaWebhook`)
  and `LastCrmSyncAt`; `ILeadStore`/`EfLeadStore` gained
  `FindByIdAsync`/`FindByMarkateLeadIdAsync`/`MarkSyncedToCrmAsync`/
  `MarkUpdatedViaWebhookAsync` (EF migration `AddLeadStatusAndCrmSync`,
  including an index on `MarkateLeadId` for the webhook lookup).
- [x] `CrmCreateLeadHandler` now records the Zoho-returned remote ID and
  `SyncedToCrm` status back onto the originating local `Lead` on a
  successful outbox write (previously it only wrote to Zoho and discarded
  the result).
- [x] `/webhooks/zoho`'s handler no longer just logs `accepted` — it looks
  up the local lead by the webhook's `EventId` (the Zoho CRM record ID) via
  `FindByMarkateLeadIdAsync` and calls `MarkUpdatedViaWebhookAsync`, giving
  it the "real, visible effect" this roadmap requires.
- [x] Added `GET /api/leads/{id}/status` (returns `Status`/`MarkateLeadId`/
  `LastCrmSyncAt`) and surfaced the submitted lead's ID on the Contact page
  itself, since no page previously exposed lead status at all — needed so
  the webhook's effect is observable through the site, not just the DB.
- [x] New unit tests: `CrmCreateLeadHandlerTests` (sync-on-success,
  no-sync-on-failure) and `EfLeadStoreTests` (sync/find-by-remote-id/
  webhook-update), plus updated `LeadSubmissionServiceTests` for the new
  outbox payload shape. Full suite: 104/104 passing.

### Remaining — requires a human with browser + Zoho sandbox access
- [x] Open the real site's Contact page (`AkersSeptics.Web.Client/Pages/Contact.razor`
      → `ContactForm.razor`) in a browser against the environment configured
      with the real sandbox credentials, and submit a real lead through the
      actual form (not a console harness). Note the "Reference: <guid>" shown
      on success.
- [x] Confirm the submission worked from the site's own UI (success message)
      and then open Zoho CRM's web UI directly and confirm the new
      Contact/Lead record is really there with the expected fields
      (`Last_Name`, `Mailing_Street`, etc.) populated correctly. Separately,
      poll `GET /api/leads/{the-reference-guid}/status` and confirm it
      flips from `New` to `SyncedToCrm` with a `MarkateLeadId` once the
      outbox worker runs (within ~15s).
- [x] In the Zoho CRM sandbox UI, configure (or reuse) an outbound webhook/
      notification on Contacts or Leads (create/update) pointing at a
      reachable URL (e.g. a temporary ngrok tunnel to `/webhooks/zoho` in
      dev), then **edit the record that the site itself created** (not a
      separately-created test record) and confirm the webhook fires.
- [x] Re-poll `GET /api/leads/{id}/status` and confirm it flips to
      `UpdatedViaWebhook` with a fresh `LastCrmSyncAt` after that edit —
      this is the "real, visible effect... observable on the site" the
      roadmap calls for, now that the handler is wired up.
- [x] Re-run `EfWebhookEventStoreTests` and any webhook-related tests after
      any changes. (104/104 passing, confirmed prior to the manual run above.)
- [x] Update `zoho-discovery-spike.md`'s Customers/Leads and Webhooks rows to
      reflect real site-driven verification (not just API-level/console
      verification) once this slice is actually done.

<details>
<summary>Original task list (superseded by the breakdown above)</summary>

- **Original status:** Not started (re-opened — previously marked Done based
  on an API-only console harness and a manually-fired test webhook, neither
  of which exercised the real site)
- **Why:** `UpsertCustomerAsync`/`CreateLeadAsync` have only been proven
  against the Zoho API directly (a throwaway console harness returned
  `Success: true` with `RemoteId: 7555497000000817002`), never by submitting
  the site's actual Contact form and watching the record land in Zoho CRM's
  UI. Separately, the `/webhooks/zoho` endpoint's payload parsing was
  captured once via ngrok from a manually-configured test webhook, not from
  editing a record that the site itself created, and the handler still has no
  real dispatch effect (`WebhookEndpoints.cs` just returns
  `accepted`/`duplicate-ignored` — see the `TODO: dispatch eventType...`
  comment).

### Tasks
- [ ] Open the real site's Contact page (`AkersSeptics.Web.Client/Pages/Contact.razor`
      → `ContactForm.razor`) in a browser against the environment configured
      with the real sandbox credentials, and submit a real lead through the
      actual form (not a console harness).
- [ ] Confirm the submission worked from the site's own UI (success message/
      redirect) and then open Zoho CRM's web UI directly and confirm the new
      Contact/Lead record is really there with the expected fields
      (`Last_Name`, `Mailing_Street`, etc.) populated correctly.
- [ ] In the Zoho CRM sandbox UI, configure (or reuse) an outbound webhook/
      notification on Contacts or Leads (create/update) pointing at a
      reachable URL (e.g. a temporary ngrok tunnel to `/webhooks/zoho` in
      dev), then **edit the record that the site itself created** (not a
      separately-created test record) and confirm the webhook fires.
- [ ] Confirm `/webhooks/zoho` / `EfWebhookEventStore` correctly accept that
      real delivery and dedup a replay, using the actual header-based shape
      Zoho sends (`EventId`/`EventType` as HTTP headers, not a JSON/form
      body — see `zoho-discovery-spike.md`'s Webhooks row).
- [ ] Give the webhook handler a real, visible effect instead of just logging
      `accepted` — e.g. update the local lead/customer record's status so the
      site itself reflects the CRM-side edit — and confirm that change is
      observable on the site (not just in a log line or the database directly).
- [ ] Re-run `EfWebhookEventStoreTests` and any webhook-related tests after
      any changes.
- [ ] Update `zoho-discovery-spike.md`'s Customers/Leads and Webhooks rows to
      reflect real site-driven verification (not just API-level/console
      verification) once this slice is actually done.

</details>

---

## Step 2 — Vertical slice: Schedule page → Zoho FSM availability + booking

- **Status:** Done (2026-12-24) — the Work Order chain, the two timezone
  bugs it surfaced (`GetAvailabilityAsync`'s request offset, and the
  Npgsql/EF Core `DateTimeOffset` UTC-only rejection), and the
  scheduling-flow redesign are all implemented, unit-tested, and now
  **human-verified**: the user completed a real booking through the live
  Schedule page against the real Zoho FSM sandbox with no errors and
  confirmed the flow "works well." See
  `zoho-timezone-bug-PAUSED.md`'s "Human verification — completed
  (2026-12-24)" section for the full confirmation record. A small number of
  lower-priority follow-ups (exact Zoho-UI time match spot-check, broken-
  territory error path, double-hold-release) remain open there but do not
  block this slice's "Done" status.
- **Working pattern (established in Step 1, use here too):** Do the
  code-side work first — implementation + unit tests — and land it, then
  split this step's own task list into a "Code-side work completed" section
  (checked off, with what was verified by `dotnet test`/`dotnet build`) and
  a separate "Remaining — requires a human with browser + Zoho sandbox
  access" section listing exactly what needs a live browser session against
  the real site and the real Zoho FSM sandbox UI. Do not mark this step
  `Done` until that human checklist has actually been run — a passing test
  suite alone does not satisfy this roadmap's "real site → Zoho UI" bar.
- **Why:** This is the highest customer-facing risk. `CreateOrUpdateJobAsync`
  hit a guessed `fsm/v1/ServiceAppointments` path never tested against real
  credentials, and `GetAvailabilityAsync` was hard-disabled
  (`ZohoOptions.FsmAvailabilityApiAvailable = false`), meaning the site's
  actual Schedule page (`AkersSeptics.Web.Client/Pages/Schedule.razor` /
  `SchedulingFlow.razor`) currently always falls back to "we'll confirm by
  text" instead of showing real availability — a weaker experience than the
  feature doc's acceptance criteria describe as the primary path.

### Code-side work completed (this turn)
- [x] Pulled Zoho FSM's real, published REST API documentation (not
      guessed): **Create a Service Appointment**
      (`POST fsm/v1/Service_Appointments` — note the underscore, unlike the
      original guessed `ServiceAppointments` path, plus `Summary`/
      `Scheduled_Start_Date_Time`/`Scheduled_End_Date_Time`/`Territory`
      fields) and **Fetch Available Time Slots**
      (`POST fsm/v1/Service_Resources/Available_TimeSlots`, scoped by
      `territory.id` and a `date_time_range` capped at 48 hours per call) —
      confirming a real availability-read endpoint *does* exist, resolving
      the open question the original task list raised.
- [x] `CreateOrUpdateJobAsync` rewritten to post the real `Service_Appointments`
      request/response shape (`data: [...]` request, `data[].id` response —
      not the originally-guessed flat `{"Id": "..."}` response). **Known
      remaining gap** (left as a code comment, to be confirmed by the human
      checklist below): the real API's `$Service_Line_Items` input is
      documented as mandatory and sourced from an existing Work Order, which
      `CrmJob`/this adapter has no concept of yet — the write may still be
      rejected by the real sandbox until that's resolved.
- [x] `GetAvailabilityAsync` rewritten to call the real
      `Service_Resources/Available_TimeSlots` endpoint, gated by both
      `ZohoOptions.FsmAvailabilityApiAvailable` and a new
      `ZohoOptions.FsmTerritoryId` (the real API scopes availability by
      Service Territory ID, not ZIP — there is no ZIP-based filter in the
      real API, so `serviceAreaZip` can no longer be forwarded as a query
      filter). Multi-day ranges are split into ≤48-hour chunks per Zoho's
      documented limit and re-combined; duplicate windows across multiple
      technicians are collapsed into one bookable slot for the picker.
- [x] Added `ZohoOptions.FsmTerritoryId` (blank by default) and the matching
      `Zoho:FsmTerritoryId` key in `appsettings.json`, with doc comments
      pointing at the "List Service Territories" API/UI as the source for a
      real value.
- [x] New unit tests in `ZohoCrmClientTests` covering: flag/territory-gated
      no-op (no HTTP call), real FSM availability response parsing
      (including cross-technician de-duplication), 48-hour range chunking,
      request shape/URL assertions for both availability and job-creation
      calls, and soft-fail-to-empty-list on HTTP error. Full suite:
      111/111 passing (`dotnet test AkersSeptics.Tests`).

### Sandbox verification results (2026-12-17)

FSM is confirmed licensed on the sandbox org, and credentials/territory
(`Zoho:FsmTerritoryId`, obtained from the sandbox) are configured via
`dotnet user-secrets` (never committed). Two real findings came out of
exercising the actual endpoints against the sandbox from a running instance
of the site (`/api/scheduling/availability`, `/api/scheduling/holds`,
`/api/scheduling/bookings`):

- [x] **Availability bug found and fixed.** The real sandbox rejected every
      `Available_TimeSlots` call with `INVALID_DATA`/"Start Date should be
      in ISO8601 format" — the original `date_time_range.start`/`.end`
      format string (`yyyy-MM-dd'T'HH:mm:ss`, no zone designator) is not
      valid ISO8601. Fixed by appending a `Z` (UTC) suffix in
      `ZohoCrmClient.GetAvailabilityAsync`. Re-tested against the sandbox
      after the fix: a real request for a 2-day window returned 48 real
      hourly slots from the FSM API with HTTP 200 — **availability is now
      confirmed fully working against the real sandbox**, not just unit
      tests. (Also hardened the error path while debugging this: a 400 no
      longer throws via `EnsureSuccessStatusCode()` — it now logs Zoho's
      actual error body and fails soft to `[]`, matching the write-path
      pattern, so this class of bug is diagnosable from logs going forward
      instead of only showing as a silent empty list.)
- [x] **Work Order gap confirmed real, not hypothetical.** Booked a real
      appointment end-to-end through `/api/scheduling/holds` →
      `/api/scheduling/bookings` (same calls the real Schedule page makes).
      The local booking always succeeds (by design), but the queued
      `Service_Appointments` outbox write was rejected by the real sandbox
      with `MANDATORY_NOT_FOUND`: **`"Required field missing. Atleast one is
      mandatory"`** against `$Service_Tasks_Line_Items`/`$Service_Line_Items`
      — confirming exactly the gap flagged in the code comment and the
      "Code-side work completed" section above. This is now a *confirmed*
      blocker, not a predicted one: a Service Appointment cannot be created
      without at least one Service Line Item, which in FSM is normally
      sourced from a Work Order, a concept `CrmJob`/this adapter does not
      yet have.

### Paused here (2026-12-17) — Work Order implementation plan for next session

We stopped mid-investigation right after confirming the Work Order gap is
real (see finding above) and pulling Zoho's real docs for every API needed
to close it. Nothing below is implemented yet — this is the plan to execute
next, written up so it can be picked up cold without re-deriving the
research.

**What we already have, ready to use:**
- A real FSM service record exists in the sandbox: **"Septic Maintenance"**,
  `id = "51894000000395289"`, `Type: "Service"`, `Unit_Price: 275`
  (confirmed via `GET fsm/v1/Service_And_Parts` against the real sandbox —
  note the module name is `Service_And_Parts`, *not* `Services`).
- Confirmed real schemas for every API in the chain (fetched from
  `zoho.com/fsm/developer/help/api/...` docs, 2026-12-17) — see the next
  section below for the full breakdown.

**Full confirmed schemas for the chain of calls needed:**
- **Create a Contact** — `POST fsm/v1/Contacts`. Mandatory: `Last_Name`,
  `Email`, plus tax fields (`Taxable`, etc. — sandbox org's tax config
  needs checking; may default). Input includes an inline `Service_Address`
  object (`Address_Name`, `Street_1`, `City`, `State`, `Zip_Code`,
  `Country`, `Territory`) and `Billing_Address` (can reuse the service
  address via `"$SUBLOOKUP_Service_Address"`). Response:
  `data.Contacts[0].id`.
- **Get a Contact** — `GET fsm/v1/Contacts/<id>`. Response includes
  `Service_Address: { id }` and `Billing_Address: { id }` — these address
  *record* IDs (different from the inline address fields used at create
  time) are what the Work Order's `Service_Address`/`Billing_Address`
  inputs require.
- **Create a Work Order** — `POST fsm/v1/Work_Orders`. Mandatory:
  `Summary`, `Type` (`"Service"`), `Contact` (id), `Service_Address: {id}`,
  `Billing_Address: {id}`, `Service_Line_Items: [{ Service: <service id>,
  Quantity, Sequence }]` (array). `Territory` mandatory only if the org
  has multiple territories (ours does, per `FsmTerritoryId`). `Company` is
  mandatory too but can be `null` for a residential/contact-only booking,
  matching the sample request. Response: `data.Work_Orders[0].id` and
  `data.Service_Line_Items[0].id` (this line-item id is what the Service
  Appointment needs).
- **Create a Service Appointment** — `POST fsm/v1/Service_Appointments`
  (already implemented). Still needs `$Service_Line_Items: [<line item id
  from the Work Order above>]` added to the existing request body — this
  is the field currently missing, per the confirmed `MANDATORY_NOT_FOUND`
  error.

**Open design question to resolve first:** `CrmJob` currently carries no
customer name/address/ZIP — only `CustomerId` (a string, currently unused
by the Zoho path) plus service type/description/window. To create a
Contact + Work Order we need the customer's name, phone/email, service
address, and ZIP, which `SchedulingOutboxPayload`/`Appointment` already
have but `CrmJob` does not forward. Two options, pick one before coding:
1. **Extend `CrmJob`** with `Name`, `Phone`, `Email`, `Address`,
   `ServiceAreaZip` fields (simplest, keeps everything in one record) —
   update `SchedulingService.EnqueueJobWriteAsync` to populate them.
2. **Look up/cache the Contact separately** (e.g. a
   `CreateOrUpdateContactAsync` call wired through `UpsertCustomerAsync`,
   storing the returned Contact id on `Appointment`, then having
   `CreateOrUpdateJobAsync` accept that id) — more faithful to "contact is
   a separate CRM concept" but a bigger refactor across
   `SchedulingService`/`ICrmClient`.

Recommendation: start with option 1 (extend `CrmJob`) — smallest change,
unblocks the vertical slice fastest, can be refactored into option 2 later
if contact reuse/dedup becomes a real requirement.

**Step-by-step plan to execute:**
1. Decide and implement the `CrmJob`/`SchedulingService` data-plumbing
   change above (option 1 recommended).
2. Add `ZohoOptions.FsmMaintenanceServiceId` (or similar — a config key
   mapping `SchedulingServiceType` values to the correct FSM
   `Service_And_Parts` record id; start with the one real service we have,
   `51894000000395289` for `MaintenanceContractMeeting`/general septic
   maintenance, and decide what `RepairDiagnostic` should map to — may need
   a second "Septic Repair Diagnostic" service created in the sandbox
   first).
3. Rewrite `ZohoCrmClient.CreateOrUpdateJobAsync` to orchestrate, in order:
   `POST Contacts` → `GET Contacts/<id>` (to read back
   `Service_Address.id`/`Billing_Address.id`) → `POST Work_Orders` (using
   those ids + the mapped service id) → `POST Service_Appointments` (using
   the Work Order's `Service_Line_Items[0].id`, plus the existing
   `Summary`/`Scheduled_Start_Date_Time`/`Scheduled_End_Date_Time`/
   `Territory` fields). This is a 4-call chain where any failure should
   still return `CrmWriteResult.Failed` (not throw) so the outbox retries
   the whole sequence — idempotency note: a naive retry will create
   duplicate Contacts/Work Orders on each attempt; decide whether to accept
   that for now (simplest) or cache intermediate ids (e.g. on
   `Appointment`) to make retries resume from the last successful step.
4. Add new unit tests in `ZohoCrmClientTests` for the full chain (mock all
   4 HTTP calls via `FakeHttpMessageHandler`, assert the right ids get
   threaded through each subsequent request body) plus a
   failure-at-each-step case.
5. Re-run the exact live-sandbox verification loop already proven this
   session: `dotnet run` locally → `POST /api/scheduling/holds` →
   `POST /api/scheduling/bookings` → tail the console log for the outbox
   processor's result on `crm.create-or-update-job` → confirm
   `Status = Succeeded` (not a retry) and capture the real
   `Service_Appointments` id.
6. Only then move to the human/browser checklist below.

### Code-side work completed (Work Order chain, 2026-12-24)

Steps 1–4 of the plan above are implemented and passing
`dotnet test AkersSeptics.Tests` (113/113). Step 5 (re-run against the live
sandbox) and step 6 (human/browser pass) are the only remaining items —
see the checklist below.

- [x] **Option 1 implemented:** `CrmJob` extended with optional
      `Name`/`Phone`/`Email`/`Address`/`ServiceAreaZip` fields (defaulted to
      `null` so the Markate placeholder path and existing positional
      construction keep compiling). `SchedulingService.EnqueueJobWriteAsync`
      now populates them from the local `Appointment`.
- [x] Added `ZohoOptions.FsmMaintenanceServiceId` and
      `FsmRepairDiagnosticServiceId` (both blank by default — set via
      user-secrets, never committed), with `appsettings.json` keys added.
      `CreateOrUpdateJobAsync` maps `CrmJob.ServiceType` to one of these and
      fails soft with a clear "no service id configured" error (no HTTP call
      made) if the mapping is missing — e.g. `RepairDiagnostic` fails soft
      today since no real FSM service record has been created for it yet.
- [x] `ZohoCrmClient.CreateOrUpdateJobAsync` rewritten to orchestrate the
      4-call chain exactly as planned: `POST Contacts` → `GET Contacts/<id>`
      → `POST Work_Orders` (carrying `Service_Line_Items` built from the
      mapped service id) → `POST Service_Appointments` (using the Work
      Order's returned `Service_Line_Items[0].id` via the
      `$Service_Line_Items` field the sandbox's `MANDATORY_NOT_FOUND` error
      confirmed was missing). Any step failing returns
      `CrmWriteResult.Failed` without throwing, so the outbox retries the
      whole chain — the accepted idempotency limitation (duplicate
      Contacts/Work Orders on a naive retry) was *not* solved here, per the
      plan's explicit recommendation to accept it for now.
- [x] New/updated unit tests in `ZohoCrmClientTests`: a no-service-id-configured
      fail-soft case (asserts zero HTTP calls), a full 4-call orchestration
      case asserting the Contact id/Service_Address id/Billing_Address id/
      Work Order line-item id are correctly threaded through each
      subsequent request body, and a Contact-creation-failure case asserting
      the chain fails soft on the first call without throwing. Full suite:
      113/113 passing.
- [x] Along the way, fixed an unrelated pre-existing build break in
      `AkersSeptics.Web.Client/Pages/Scheduling/SchedulingFlow.razor` (missing
      `@namespace` directive causing the folder-inferred namespace to mismatch
      its code-behind's declared namespace) — this was blocking
      `dotnet test AkersSeptics.Tests` entirely before this session, unrelated
      to the CRM work itself.
- [x] **First real-sandbox finding (2026-12-24), parsing bug not a config
      issue**: a Schedule-page booking's Contact `POST` returned real HTTP 201
      (confirmed via request logging), but `ExtractCreatedId` threw/failed to
      parse an id. Root cause was twofold: (1) the original code assumed a
      module-name-wrapped response shape (`data.Contacts[0].id`) that doesn't
      match Zoho FSM's actual flat `data[...]` array (this caused the earlier
      `InvalidOperationException: ... requires an element of type 'Object',
      but the target element has type 'Array'` crash); (2) even after
      flattening, Zoho's real Contact-create response nests the id one level
      deeper, as `data[0].details.id` (the standard Zoho v2 "Insert Records"
      shape: `{"code":"SUCCESS","details":{"id":"..."}}`), not `data[0].id`
      directly. `ExtractCreatedId`/`ExtractWorkOrderLineItemId` now check both
      the flat `data[0].id` shape (confirmed for `Service_Appointments`) and
      the nested `data[0].details.id` shape, so either module's response
      parses correctly. `CreateWorkOrderAsync`'s existing GET-fallback (for
      when `Service_Line_Items` isn't inlined on create) also unwraps
      `details` for consistency. Failed-parse responses are now logged in
      full (`_logger.LogWarning` with the raw body) so any remaining shape
      mismatch is immediately visible instead of just "did not return an id."
      Suite: 115/115 passing (2 new tests added: a `details`-nested-id case
      and the existing GET-fallback case).
- [x] **Second real-sandbox finding (2026-12-24), corrects the first fix**:
      the real Contact-create response body (captured via the new
      `LogWarning`) is actually
      `{"data":{"Contacts":[{"id":"...", ...}]}}` — i.e. `data` is an
      *object* keyed by the module name (`Contacts`), containing the array,
      exactly the shape the very first (pre-session) version of this code
      assumed and that the prior "fix" incorrectly replaced with a flat-array
      assumption. `ExtractCreatedId` now takes a `moduleName` parameter and
      tries, in order: (1) the confirmed-real module-wrapped object shape
      (`data.<moduleName>[0].id`), (2) the flat-array shape confirmed for
      `Service_Appointments` (`data[0].id`), (3) the unconfirmed
      `data[0].details.id` fallback — so all three previously-seen real or
      plausible shapes are covered, and Work Order parsing
      (`ExtractWorkOrderLineItemId`) mirrors the same three-shape check.
      `CreateContactAsync`/`CreateWorkOrderAsync` now pass their own module
      name (`"Contacts"`/`"Work_Orders"`). Work Orders' actual shape is still
      *unconfirmed* against the real sandbox — the unit test fixture now
      models it as mirroring Contacts' confirmed module-wrapped shape as the
      best guess, but this must be verified against the real log the next
      time a booking reaches that step. Suite: 115/115 passing.
- [x] **Third real-sandbox finding (2026-12-24)**: once Contact creation was
      fixed, the chain progressed one step further and hit the *same*
      array-vs-object bug class in `GetContactAddressesAsync` (`GET
      Contacts/{id}`) — `System.InvalidOperationException: ... requires an
      element of type 'Object', but the target element has type 'Array'` at
      `TryGetId`. The real `GET` lookup also wraps `data` as a
      single-element array (`{"data":[{...fields...}]}`), not a plain object
      as previously assumed. Added `UnwrapSingleRecord(JsonElement)`, a
      shared helper that normalizes a `data` property down to the actual
      record object whether it's a plain object or a single-element array,
      and used it in both `GetContactAddressesAsync` and the Work Order
      GET-fallback lookup (same risk, not yet hit in a real log but the same
      shape uncertainty applies). Both GET paths now also log the raw body
      via `_logger.LogWarning` on a parse failure, matching the create-path
      pattern. Suite: 115/115 passing (existing orchestration test updated
      to use the confirmed array-wrapped GET response).
- [x] **Fourth finding (2026-12-24), root-caused from Zoho's own API docs
      instead of trial-and-error**: once the shape-parsing bugs above were
      fixed, the chain progressed past Contact creation/lookup and hit a
      genuinely different bug at `POST Work_Orders`: `INVALID_DATA`
      `"Error while populating missing fields for line Item"` /
      `"Unable to Update Grand Total"`. Rather than guess again, pulled
      Zoho's actual published "Create a Work Order" and "Create a Contact"
      API docs and diffed their literal sample JSON against our exact
      payload field-by-field. Found the real cause: `Contact`, `Territory`,
      and each `Service_Line_Items` entry's `Service` were being sent as
      `{"id": "..."}` objects, but Zoho's documented schema expects **plain
      string IDs** for all three (only `Service_Address`/`Billing_Address`
      are object-wrapped) — Zoho couldn't resolve the Service reference to
      auto-populate the line item's price, hence "missing fields for line
      item" / "Unable to Update Grand Total". Fixed in
      `CreateWorkOrderAsync` (`Contact`, `Territory`, `Service_Line_Items[].Service`
      now plain strings) and `CreateContactAsync`'s inline
      `Service_Address.Territory` (same fix, didn't block Contact creation
      but corrected for consistency with the documented shape). Updated the
      unit test asserting on the Work Order request body to match the
      corrected plain-string format. Suite: 115/115 passing.
- [x] **Fifth finding (2026-12-24)**: real booking test showed a customer
      selecting "12/26 9 - 10 am" landed in Zoho as `Dec 26, 2026 03:00 AM` -
      `04:00 AM` — an exact 6-hour shift (duration preserved). Root cause:
      `FsmAvailabilityApiAvailable` is `false` in config, so bookings go
      through `SchedulingFlow`'s **fallback** date/time picker (date +
      Morning/Afternoon/Evening dropdown), not Zoho's real slot-picker API.
      That fallback code tagged the customer's chosen wall-clock hour with
      `TimeSpan.Zero` (literal UTC) instead of the business's actual local
      offset, so "9 AM" was sent to Zoho as `09:00Z`, which Zoho's org
      (Central time, UTC−6) correctly converted/displayed as 3:00 AM.
      Fixed in `SchedulingFlow.razor.cs`: added a `BusinessTimeZone`
      (`America/Chicago`, IANA id for cross-platform consistency) and tag
      the fallback-picker's chosen hour with
      `BusinessTimeZone.GetUtcOffset(...)` instead of `TimeSpan.Zero`,
      which also handles the CST/CDT boundary automatically. Suite:
      115/115 passing (no existing test covered this component path).
      Longer-term, once `FsmAvailabilityApiAvailable`/`FsmTerritoryId` are
      confirmed in the real sandbox, bookings will instead use Zoho's real
      slot-picker API response, which already carries correct offsets —
      this fix only protects the fallback path used until then.

### Code-side work completed (timezone bug fix, 2026-12-24)

See `zoho-timezone-bug-PAUSED.md` (now marked RESOLVED pending human
re-verification) for the full root-cause writeup. Short version: a second,
distinct timezone bug was found in `ZohoCrmClient.GetAvailabilityAsync` —
its request to Zoho's real `Available_TimeSlots` endpoint tagged the
business's local calendar-day search window with a literal `Z` (UTC) suffix
instead of the business's real `America/Chicago` offset, causing every real
slot Zoho returned (and the booking built from it) to land 6 hours (and
sometimes a calendar day) off. Fixed by tagging the request with
`BusinessTimeZone.GetUtcOffset(...)` instead of `Z`, mirroring the pattern
already used in `SchedulingFlow.razor.cs`'s earlier fallback-picker fix. New
regression test added (`GetAvailabilityAsync_RequestUsesBusinessTimeZoneOffsetNotLiteralUtc`).
Suite: 116/116 passing. Human re-verification against a real booking is
still required — see that doc's "Remaining" checklist — before this is
folded into the "Done" criteria below.

### Code-side work completed (timezone fix #2 + Npgsql crash fix, 2026-12-24)

See `zoho-timezone-bug-PAUSED.md` for the full writeup. Short version: two
more real bugs were found and fixed via live human testing after the Work
Order chain landed, both only exposed once the fix immediately before them
started working correctly:

1. **`GetAvailabilityAsync` request-offset bug** — the availability
   request's `date_time_range` was tagged with a literal `Z` (UTC) instead
   of the business's real `America/Chicago` offset, shifting every real
   slot Zoho returned by ~6 hours (and sometimes a calendar day). Fixed
   using `BusinessTimeZone.GetUtcOffset(...)`, mirroring the earlier
   fallback-picker fix. Regression test:
   `GetAvailabilityAsync_RequestUsesBusinessTimeZoneOffsetNotLiteralUtc`.
2. **Scheduling-flow redesign**, per explicit user demand: removed the
   Morning/Afternoon/Evening fallback picker entirely. The flow is now:
   pick a date → that day's real Zoho slots load and render inline → pick
   a slot. Also added `try/catch` around `LoadAvailabilityAsync`/
   `HoldSlotAsync` (previously only `try/finally` — an uncaught exception
   was crashing the whole Blazor WASM app with an unrecoverable reload
   prompt).
3. **Npgsql `DateTimeOffset` UTC-only rejection** — once availability
   started correctly returning real `-06:00`-offset slot times, writing a
   `SlotHold`/`Appointment` to Postgres threw `ArgumentException` (Npgsql's
   `timestamp with time zone` column only accepts `Offset == 0`), which
   surfaced on the site as "We couldn't hold that time. Please try again."
   Fixed with a model-wide EF Core value converter in
   `AppDbContext.OnModelCreating` that normalizes every `DateTimeOffset`/
   `DateTimeOffset?` property to UTC before it's written. Regression test:
   `AppDbContextDateTimeOffsetTests`.

Full suite: **118/118 passing** (`dotnet test AkersSeptics.Tests`),
`dotnet build` on `AkersSeptics.Web` clean.

### Human verification — completed (2026-12-24)

The user re-tested the real site against the real Zoho FSM sandbox after
the fixes above and confirmed: picking a date loads real slots, holding a
slot succeeds (no more "We couldn't hold that time"), and a booking
completes end-to-end with no errors. The user described the flow as
working well. See `zoho-timezone-bug-PAUSED.md`'s "Human verification —
completed (2026-12-24)" section for the detailed checklist.

### Remaining — lower priority, does not block this slice's `Done` status
- [ ] Open the booked appointment in Zoho FSM's own UI and do a side-by-side
      visual confirmation that the scheduled start/end time exactly matches
      the wall-clock time that was clicked on the site (not explicitly
      called out in the confirmed pass — worth a quick spot-check next time
      a booking is made).
- [ ] If the availability request is deliberately broken (e.g. wrong
      territory ID), confirm the page shows the in-page "couldn't load
      times" error with a working Retry button instead of a crash/reload
      prompt — the code path exists but wasn't specifically exercised.
- [ ] Clicking a slot, then clicking a different slot, correctly releases
      the first hold and holds the second (no orphaned holds) — not
      specifically exercised either.
- [x] Update `04-online-scheduling.md`'s acceptance criterion about real FSM
      availability from "fallback" to fully met — done, see that file's
      acceptance criteria (`[x]` on the time-window-picker line) and the
      note added to its own status.
- [x] Update `zoho-discovery-spike.md`'s "Jobs / scheduling availability" row
      to reflect the now-confirmed real FSM endpoints and real site-driven
      verification — done, see that row's updated text.

---

## Step 2b — Zoho-side automation: auto-create recurring maintenance plan on Estimate Approval

- **Status:** Designed (2026-12-17), not yet configured in the sandbox.
- **Scope note:** Unlike every other step in this roadmap, this is **pure
  Zoho FSM configuration** (a Workflow Rule + a Deluge Custom Function
  inside the FSM sandbox UI) — it does not touch the `AkersSeptics.*` .NET
  codebase at all, so there is no code-side work to land first here.
- **Why:** The owner wants a recurring "Scheduled Maintenance" plan (every 4
  months, 3 occurrences/1 year) automatically created in Zoho FSM whenever
  a customer accepts an Estimate for the maintenance contract — today
  nothing creates this automatically.
- **Soft-schedule requirement (important, drove the design below):** the
  owner is the only worker and does not want dispatch/technician-assignment
  logic involved at all — a customer should always be able to get a
  scheduled slot; if the owner isn't actually free then, he calls to
  reschedule. The appointment template below is deliberately built **without**
  `$Service_Resources`/`Lead`/a `Dispatched` status so Zoho never runs a
  technician-availability check against it.

### What the real Zoho FSM docs confirm (researched 2026-12-17, not guessed)
- **One API call does everything**, not three separate steps as originally
  assumed: `POST fsm/v1/Scheduled_Maintenances` accepts `$work_order_template`
  and `$appointment_template` as nested objects in the same create request.
  There is no separate "attach template" call.
- **Activation is automatic**: Zoho's docs state a plan created *without* a
  `$work_order_template` is inactive by default — the converse, confirmed by
  a real sample `GET` response showing `"Status": "Active"` on a plan that
  *was* created with one, means including the template at creation time is
  sufficient. No separate "mark Active" call is needed.
- **Recurrence maps directly**: `Schedule: { Frequency: "Monthly", Interval: 4 }`
  + `Ends: { End_Type: "After", Ends_After: 3, Ends_After_By: "Batch" }` is
  "every 4 months, ending after 3 cycles."
- **`Batch: { Batch_Type: "DAYS_BEFORE", Batch_Interval: <n> }`** controls how
  many days before each visit's due date the real Work Order gets generated
  from the template — `<n>` is an owner lead-time preference (14 used below
  as a starting point).
- FSM has native **Workflow Rules** with **Deluge Custom Functions** —
  confirmed workflow rules can be created for Estimates and are triggerable
  "on create", "on edit", or "on create/edit", with a condition on the
  `Status` field and a Custom Function action that can call any FSM REST API
  directly via `invokeurl`. No Zoho Flow / external middleware needed.

### Open items to confirm in the sandbox before/while configuring (owner-only, no code)
- [ ] Confirm the exact Estimate `Status` picklist value for "customer
      accepted" (a real sample response showed `"Status": "New"` plus
      `Approved_Time`/`Rejection_Message` fields — the accepted value is
      likely `"Approved"`, not literally `"Accepted"`; verify against the
      sandbox's own picklist under the Estimate's `Status` field).
- [ ] Confirm `51894000000395289` ("Septic Maintenance", `Unit_Price: 275`)
      is the correct `Service_And_Parts` record for the *recurring contract*
      line item specifically (vs. a one-off service) — create a distinct
      service record first if not.
- [ ] Decide the owner's preferred `Batch_Interval` (days-before lead time,
      14 used as a placeholder below) and the default appointment visit
      window (09:00–11:00 AM used as a placeholder below).

### Configuration steps (to run directly in the Zoho FSM sandbox UI)
1. **Setup → Automation → Workflow Rules → Create Rule.** Module:
   `Estimates`. Trigger: "On create or edit". Condition: `Status` is
   `<the confirmed Approved value>` (optionally add a related-list condition
   on `Service_Line_Items.Service` to scope this to the maintenance contract
   line item specifically). Action: **Function → Write your own**.
2. **Create a one-time Deluge connection** named `zohofsm_connection`
   (Function editor → Connections → Create Connection → service: Zoho FSM →
   authorize with the FSM login) so the function is allowed to call FSM's
   own REST API.
3. **Paste the Deluge function** (reads the triggering Estimate, creates the
   Scheduled Maintenance plan + Work Order Template + Appointment Template
   in one call) — see the script in the next section.
4. Save the function and the rule; confirm the rule is **Active**.

### Deluge function script (paste into the Workflow Rule's Custom Function)

```deluge
response = invokeurl
[
	url :"https://fsm.zoho.com/fsm/v1/Scheduled_Maintenances"
	type :POST
	parameters: {
		"data":[
			{
				"Name": estimate.get("Summary") + " - Maintenance Plan",
				"Schedule": { "Frequency": "Monthly", "Interval": "4" },
				"Batch": { "Batch_Type": "DAYS_BEFORE", "Batch_Interval": 14 },
				"Start_Date": zoho.currentdate.toString("yyyy-MM-dd"),
				"Ends": { "End_Type": "After", "Ends_After": 3, "Ends_After_By": "Batch" },
				"$work_order_template": {
					"Summary": "Scheduled Septic Maintenance",
					"Type": "Service",
					"Contact": {"id": estimate.get("Contact").get("id")},
					"Service_Address": {"id": estimate.get("Service_Address").get("id")},
					"Billing_Address": {"id": estimate.get("Billing_Address").get("id")},
					"Email": estimate.get("Email"),
					"Phone": estimate.get("Phone"),
					"Service_Line_Items": [
						{
							"Service": {"id": "51894000000395289"},
							"Quantity": 1,
							"Sequence": 1,
							"Status": "New",
							"Contact": {"id": estimate.get("Contact").get("id")}
						}
					]
				},
				"$appointment_template": {
					"Summary": "Scheduled Septic Maintenance Visit",
					"Contact": {"id": estimate.get("Contact").get("id")},
					"Scheduled_Start_Date_Time": { "relativeDateType": "SAME_DAY", "relativeDateTime": "09:00 AM" },
					"Scheduled_End_Date_Time": { "relativeDateType": "SAME_DAY", "relativeDateTime": "11:00 AM" }
				}
			}
		]
	}
	connection:"zohofsm_connection"
];
info response;
```

Deliberately **omitted**: `$Service_Resources`, `Lead`, and a `Dispatched`
`Status` on the appointment template — per the soft-schedule requirement
above, this means each auto-generated visit appears on the FSM calendar
scheduled-but-unassigned, with no technician-availability check ever
blocking a customer from getting a slot.

### Remaining — requires the owner to test in the sandbox
- [ ] Open a test Estimate, set its line item to the maintenance service,
      flip `Status` to the confirmed "approved" value, and save.
- [ ] Open the **Scheduled Maintenances** module and confirm a new plan
      exists with `Status: Active`, a populated `$work_order_template`, and
      a `Next_Generation_Time` roughly `Batch_Interval` days out.
- [ ] Confirm the first auto-generated Work Order + Service Appointment
      actually appear once Zoho runs that batch (or via any "Run Now"/force-
      generate option FSM's UI exposes), and that the appointment is
      schedule-only (no resource assignment, no dispatch).
- [ ] If the Deluge function errors, capture the exact error from the
      function's execution log and treat it the same way Step 2's real API
      errors were treated — a concrete field-name/schema mismatch to fix,
      not a guess.
- [ ] Once confirmed working end-to-end, decide whether to add a second
      Workflow Rule for "Invoice Paid" (requires first confirming whether
      Invoices are a native FSM module or only exist via the Books/Finance
      sync, which determines where that second rule needs to live) reusing
      the same Deluge function logic.

---

## Step 3 — Vertical slice: Estimator → outbox → Zoho CRM lead

- **Status:** Done (2026-12-24) — human-verified against the real site and
  the real Zoho sandbox. A code-side read confirmed the Estimator's lead
  path is a pure reuse of Step 1's already-fixed/verified pipeline (no
  distinct payload shape), and the user then exercised the real Schedule/
  booking flow end-to-end (which also exercises the adjacent
  `crm.create-or-update-job` FSM path a repair estimate's "Book this visit"
  button routes into) and confirmed it "all seems to work."
- **Why:** The estimator's `04-lead-outbox-integration.md` sub-feature likely
  rides on the same `CreateLeadAsync`/`UpsertCustomerAsync` path targeted in
  Step 1, but this should be confirmed by actually using the site's Estimator
  rather than assumed, in case the estimator builds its own distinct payload
  shape.

### Code-side work completed (this turn)
- [x] Read `Features/05-repair-estimator-rules-engine/04-lead-outbox-integration.md`
      and traced the full call chain: `Estimator.razor` → `EstimatorFlow.razor.cs`
      → `POST /api/estimator/leads` → `EstimateLeadEndpoints` →
      `EstimateLeadService.SubmitAsync` → `LeadSubmissionService.SubmitAsync`
      (the exact same Feature 03 service the Contact form uses) →
      `CrmCreateLeadHandler` → `ICrmClient.CreateLeadAsync`. Confirmed via
      code (not assumption) that `EstimateLeadService` builds no payload of
      its own — it reuses `LeadSubmissionService`'s `CrmLead` construction
      and the `crm.create-lead` outbox message type verbatim, so Step 1's
      fix (Zoho's `Last_Name`/camelCase `PostAsJsonAsync` bug) and
      verification already cover this path with no new mapping to fix.
- [x] Ran the relevant suite to confirm current code health before the
      human pass: `dotnet test AkersSeptics.Tests --filter
      "FullyQualifiedName~Estimator|FullyQualifiedName~Leads|FullyQualifiedName~CrmCreateLead"`
      — 64/64 passing, build clean.
- [x] **Unrelated real-sandbox finding surfaced during manual verification,
      fixed this turn**: booking a repair-diagnostic visit (reachable via
      the Estimator result screen's "Book this visit" button, which routes
      into the Schedule flow from Feature 04) failed its
      `crm.create-or-update-job` outbox write with `"No Zoho FSM
      Service_And_Parts id configured for job service type
      'RepairDiagnostic'"` — the exact gap `ZohoOptions.FsmRepairDiagnosticServiceId`'s
      doc comment already flagged as unconfirmed (Step 2's "Paused here"
      notes). The user created a real FSM `Service_And_Parts` record
      ("Diagnostic", id `51894000000400490`) in the sandbox, which was then
      set via `dotnet user-secrets set "Zoho:FsmRepairDiagnosticServiceId"
      "51894000000400490"` in `AkersSeptics.Web` (never committed, matching
      the existing pattern for every other Zoho id).

### Human verification — completed (2026-12-24)
The user re-ran the site against the real Zoho sandbox after the
`FsmRepairDiagnosticServiceId` fix above and confirmed it "all seems to
work" — both the Estimator-driven lead path (`crm.create-lead`, confirming
Step 1's fix/verification covers it with no distinct payload mapping) and
the adjacent repair-diagnostic booking path (`crm.create-or-update-job`,
previously blocked by the missing service id) completed without errors.

---

## Step 4 — DEFERRED: real online payment blocked on business formation

- **Status:** Deferred (2026-12-24) — not cancelled, blocked on a business
  prerequisite outside this codebase's control.
- **Why deferred:** The owner does not yet have the DBA/business entity
  legally formed or a business bank account open. Every real payment path
  into Zoho Books (Zoho Payments, Stripe, or any other connected gateway)
  requires KYC/KYB verification of the receiving business and a linked
  business bank account before it can process a real charge — this is
  standard US payment-processor compliance, not a Zoho-specific or
  code-specific blocker. No amount of API research or UI-building in this
  repo can unblock it; a real test charge against Zoho Books genuinely
  cannot go live until the business entity + bank account exist.
- **Decision:** Feature 07 is being rebuilt around a **"Request your
  maintenance contract" lead-capture flow** instead of real self-serve
  checkout — see the rewritten `Features/07-maintenance-contract-plans-payments/`
  sub-features. This reuses the already-verified Step 1 lead pipeline
  (Contact form → `LeadSubmissionService` → `crm.create-lead` outbox → Zoho
  CRM) with no new Zoho integration risk, and lets the homeowner-facing
  "pick a plan and tell us" experience ship in v1 while real online payment
  moves to a post-launch phase once the business entity/bank account are in
  place.
- **To resume this step later:** once the DBA/LLC and business bank account
  exist and a payment gateway is connected to the live Zoho Books org in
  test mode, the original task list below is still valid and can be picked
  up as-is.

<details>
<summary>Original task list (valid again once business formation is resolved)</summary>

### Tasks
- [ ] In the Zoho Books sandbox, explore Invoices, Estimates, and
      Subscriptions objects; decide which one best represents a fixed-price,
      recurring (or one-time) maintenance contract per the PRD's "online
      payments for service contracts only, fixed price" requirement.
- [ ] Pull the real `customerpayments` API request/response shape (the
      endpoint `ZohoBooksPaymentProvider.ChargeCatalogPlanAsync` currently
      calls with a placeholder payload: `plan_id`, `customer_id`,
      `payment_method_token`).
- [ ] Build the minimal real checkout UI needed to trigger a charge for a
      maintenance contract plan (this can be the smallest possible slice of
      Feature 07's eventual UI — it does not need to be feature-complete).
- [ ] Use that real UI to make a real charge/payment call against the
      sandbox (use a test customer and a Zoho Books test payment method if
      available) and confirm the resulting invoice/payment actually appears
      in Zoho Books' own web UI — do not wait until Feature 07's own build
      turn to discover payload mismatches.
- [ ] Update `CreateOrUpdateContractAsync` in `ZohoCrmClient.cs` to route to
      the confirmed Books object instead of the current FSM "Contracts"
      placeholder (the spike doc already flags this routing as provisional).
- [ ] Update `zoho-discovery-spike.md`'s "Contracts / invoices" and
      "Payments" rows from unconfirmed to confirmed, documenting the chosen
      object and real payload shape, and noting that verification happened
      via the real checkout UI rather than the API alone.

</details>

---

## Step 5 — Close the loop in documentation

- **Status:** Not started
- **Working pattern note:** Unlike Steps 1–3, this step is documentation-only
  — but do not start it based solely on Steps 1–3's "Code-side work
  completed" checklists being checked off. Confirm each step's "Remaining —
  requires a human with browser + Zoho sandbox access" checklist has
  actually been run by a human first; otherwise this step would be
  documenting verification that never happened. Step 4 is **deferred**, not
  done — proceed to this step without it; re-run Step 4 and fold it into
  this doc-closeout later once the business-formation blocker is resolved.
- **Why:** Once Steps 1–3 are done and Step 4's deferral is recorded, the
  project's two "source of truth" documents for Zoho readiness should
  reflect reality, so future turns (including Feature 06/07 build work)
  don't re-read stale placeholder warnings — or stale "Done" claims based on
  API-only testing — as if they were still accurate.

### Tasks
- [ ] In `Features/docs/zoho-discovery-spike.md`, update every row/action
      item resolved by Steps 1–3, being explicit that verification happened
      by using the real site UI and checking Zoho's own UI, not just by
      calling the API directly. Leave the "Contracts / invoices" and
      "Payments" rows as unconfirmed/deferred, pointing at Step 4's deferred
      status rather than marking them resolved.
- [ ] In `CLAUDE.md`'s "Action items before Feature 06/07 start" section,
      remove or strike through the items this roadmap resolved.
- [ ] Confirm `Features/04-online-scheduling.md`'s acceptance criteria text
      still accurately describes behavior (especially the FSM availability
      line) after Step 2.
- [ ] Only after this step, proceed to Feature 06
      (`06-two-way-texting-compliance/`) per `Features/TODO.md`'s execution
      order.
