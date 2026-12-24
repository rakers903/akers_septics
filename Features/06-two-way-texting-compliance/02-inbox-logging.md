# 06.02: Two-Way Inbox & Logging

- **Status:** Done
- **Depends On:** `01-text-us-deeplink-consent.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the office, I need every inbound/outbound text tied to the right customer record so staff have full context, and I need a real live-texting workspace since Zoho has no two-way SMS product to fall back on.

**Admin UI decision:** Zoho has no texting/SMS product (`Features/docs/zoho-discovery-spike.md`'s Texting row), so this is not an "only if Zoho is insufficient" fallback — a staff-only Blazor inbox is required for the actual live two-way thread. Zoho CRM logging is a secondary history/reporting copy, not the working inbox.

## Acceptance Criteria

- [x] Inbound/outbound texts are logged to the customer's Zoho CRM record (history/reporting copy).
- [x] A staff-only Blazor inbox is built with live updates via SignalR, assign/resolve, canned replies, and a system-record sidebar, with role-based access (dispatch/office/owner) — this is the actual working inbox staff use to read/reply.

## Implementation Notes

- **Data model** (`AkersSeptics.Core.Texting`): `TextThread` (one per customer phone number, `Open`/`Assigned`/`Resolved`) and `TextMessage` (inbound/outbound, body, provider message id, canned-reply name, `ZohoSyncedAt`). `CannedReply` is a separate owner-editable table, seeded with starter replies via `CannedReplySeeder`.
- **TextingService** (Core) drives the whole flow: `RecordInboundAsync` (creates/reuses a thread, reopens a resolved thread on a new inbound message), `SendReplyAsync` (writes the message immediately, then queues the outbound SMS send and the Zoho CRM note-log write through the existing outbox — same "accept locally first" pattern as `LeadSubmissionService`/`SchedulingService`), `AssignAsync`, `ResolveAsync`. All four notify connected staff clients via `ITextMessageNotifier`.
- **Zoho CRM logging**: `ICrmClient.LogTextMessageAsync` (new interface member) resolves the phone number via Zoho's Contacts/Leads "Search Records" API and attaches a Note to whichever record matches; `CrmLogTextMessageHandler` is the outbox handler (`crm.log-text-message`). Fails soft (no retry) if no record matches an unrecognized number — that's an expected case, not a write failure.
- **Inbound webhook**: Twilio's "a message comes in" callback is `POST /webhooks/sms-inbound` (form-urlencoded, not JSON) — distinct from the existing `/webhooks/sms-status` delivery-receipt callback. De-duplicated through the existing `IWebhookEventStore` like every other webhook handler.
- **Staff auth**: cookie authentication (`AkersSeptics.Web.Texting.StaffAuthEndpoints`, `/api/staff/auth/login|logout|me`) backed by a new `StaffUser`/`IStaffUserStore` (PBKDF2 password hashing via `PasswordHasher`, no new NuGet dependency). Accounts are seeded from the `StaffUsers` configuration section at startup (`StaffUserSeeder`) — there is no public registration endpoint, matching "internal tool, not customer portal." Two authorization policies (`AnyStaff`, `OfficeOrOwner`) cover the dispatch/office/owner role split from `project_start_revised.md`'s "Staff inbox permissions" edge case.
- **Live updates**: `TextingHub` (SignalR, `/hubs/texting`, `[Authorize(Policy = "AnyStaff")]`) broadcasts `MessageReceived`/`ThreadUpdated` to all connected staff clients, mirroring `SchedulingHub`'s pattern from Feature 04.
- **System-record sidebar**: `ISystemRecordLookup`/`EfSystemRecordLookup` reads the local Leads/Appointments tables by phone number (read-only; no live Zoho call) and is surfaced via `GET /api/texting/threads/{id}/system-record`.
- **Staff Blazor UI**: `/staff/login` and `/staff/inbox` (both `AkersSeptics.Web.Client`, interactive WebAssembly) — thread list, message thread, canned-reply picker, assign/resolve buttons, and the system-record sidebar.
- Migration `AddStaffUsersAndTexting` adds `StaffUsers`, `TextThreads`, `TextMessages`, `CannedReplies`; applied against the local Postgres instance and confirmed via `dotnet ef database update`.
- Covered by 133 total passing tests (`dotnet test Site.slnx`), including new `TextingServiceTests`, `EfTextingStoreTests`, `EfSystemRecordLookupTests`, `PasswordHasherTests`, and `CrmLogTextMessageHandlerTests`.
- **Prerendering fixes (found during manual LAN testing):** `/staff/login` and `/staff/inbox` use `@rendermode InteractiveWebAssembly`, which prerenders once server-side before the WASM runtime starts in the browser. `StaffInbox.OnInitializedAsync` calls `Http.GetAsync`/connects a SignalR hub, both of which ran during that server-side pass and threw. Fixed by (1) registering a scoped server-side `HttpClient` in `AkersSeptics.Web/Program.cs` keyed off `NavigationManager.BaseUri` with the request's auth cookie forwarded, and (2) guarding `ConnectHubAsync()` with `OperatingSystem.IsBrowser()` so the hub connection only starts once the WASM runtime is live. Also fixed `ZohoCrmClient.SearchByPhoneAsync` to fail soft on Zoho's `204 No Content` ("no match") response instead of throwing.

## Out of Scope / Guardrails

- After-hours auto-reply and compliance/STOP handling are built in later sub-features of this folder.
- No admin CRUD UI for canned replies yet — they're seeded once and editable only via direct database access until a future slice adds one.
- `ICrmClient.LogTextMessageAsync`'s Zoho Notes-on-Contact/Lead shape is unconfirmed against a live sandbox (same caveat as the existing `CreateOrUpdateContractAsync` placeholder) — verify against real Zoho data before relying on it for reporting.

## On Completion

Manual test steps:
1. Run `dotnet ef database update --project AkersSeptics.Data --startup-project AkersSeptics.Web` to apply the `AddStaffUsersAndTexting` migration.
2. Set a local staff login via `dotnet user-secrets set "StaffUsers:0:Username" "owner"` / `:Password` / `:DisplayName` / `:Role` (`Dispatch`/`Office`/`Owner`) against `AkersSeptics.Web`, then start the app — the seeder creates the account on first run.
3. POST a form-urlencoded body to `/webhooks/sms-inbound` with `MessageSid`, `From`, `Body` (simulating Twilio) to create a thread, or sign in at `/staff/login` and use `/staff/inbox` directly once a real inbound text arrives.
4. Sign in at `/staff/login`; confirm `/staff/inbox` shows the thread, lets you assign/resolve, pick a canned reply, and send a free-text reply; confirm the outbox (`OutboxMessages` table) picks up both the `sms.send` and `crm.log-text-message` entries.
5. Open two browser sessions signed in as staff — confirm a new inbound message appears in both via SignalR without a page refresh.
