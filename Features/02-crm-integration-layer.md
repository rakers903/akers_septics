# 02: CRM Integration Layer (Zoho)
- **Status:** Done
- **Depends On:** `01-solution-foundation-design-system.md`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal
As the business owner, I need every lead, booking, text, and contract write to land reliably in Zoho (the system of record) so no customer or job falls through the cracks, even during a Zoho or network outage.

Build `ICrmClient`, `ISmsProvider`, `IPaymentProvider` interfaces and their Zoho adapters (`ZohoCrmClient`, `ZohoBooksPaymentProvider`), the outbox pattern for retried writes, idempotent webhook handling, and a manual-review queue for writes that fail after retries. A legacy `Markate` adapter set (`MarkateCrmClient`, `MarkatePaymentProvider`) remains in the codebase behind the same interfaces, selectable via the `CrmProvider` configuration key, but `Zoho` is the default/active choice.

## Acceptance Criteria
- [x] `ICrmClient`, `ISmsProvider`, `IPaymentProvider` interfaces defined in `AkersSeptics.Core` (`Core/Integrations/{Crm,Sms,Payments}`); Zoho adapters (`ZohoCrmClient`, `ZohoBooksPaymentProvider`) and the Twilio SMS fallback (`TwilioSmsProvider`) implemented in `AkersSeptics.Integrations`, selected by default via the `CrmProvider` configuration key (see `docs/zoho-discovery-spike.md`).
- [x] Outbox table (`OutboxMessages`, EF migration `AddOutboxWebhooksManualReview`) and background worker (`AkersSeptics.Jobs/Outbox/OutboxDispatcherHostedService`, a `BackgroundService` polling every 15s) retry failed Zoho writes with exponential backoff (`ExponentialOutboxBackoffPolicy`); an alert fires via `IAlertNotifier` when the outbox backlog exceeds `OutboxProcessor.BacklogAlertThreshold` (default 25).
- [x] Webhook endpoints (`/webhooks/zoho`, `/webhooks/markate` (legacy), `/webhooks/sms-status`, `/webhooks/payment-events` in `AkersSeptics.Web/Webhooks/WebhookEndpoints.cs`) store inbound event IDs via `EfWebhookEventStore` (unique `(Source, EventId)` index) and ignore duplicates — verified by `EfWebhookEventStoreTests.ReplayedEventIsIgnored`.
- [x] Discovery spike documented in `Features/docs/zoho-discovery-spike.md` (companion to the earlier `Features/docs/markate-discovery-spike.md`): records which objects are assumed-available (customers, leads, jobs, contracts) vs. unconfirmed (texting, payments, webhooks, custom fields) across Zoho CRM/FSM/Books and the fallback chosen for each, per `project_start.md` Section 9.
- [x] Manual-review queue (`ManualReviewItem` / `IManualReviewQueue` / `EfManualReviewQueue`) implemented for writes that exhaust retries; `OutboxProcessor` enqueues a review item and calls `IAlertNotifier.AlertManualReviewItemAsync` once `AttemptCount >= MaxAttempts`.
  **Admin UI decision:** `IManualReviewQueue.ResolveAsync` has no caller anywhere in the codebase yet — there is no page where staff can see or resolve an open review item. This data can never live in Zoho (it exists specifically because a write to Zoho failed), so Zoho's own UI cannot substitute here; a small internal Blazor page is required. That page is tracked as a new sub-feature, `Features/10-launch-readiness-observability/07-manual-review-queue-ui.md`, since it's ops/launch-readiness tooling rather than a customer-facing slice of this feature.
- [x] No API keys, SMS credentials, or payment secrets are reachable from browser-side code: `AkersSeptics.Web.Client` (the WASM project) has no project reference to `AkersSeptics.Core`/`Integrations`/`Data`/`Jobs` (confirmed by inspecting its `.csproj`), and all credentials are bound from configuration/user-secrets server-side only (`AddMarkateIntegrations`, which wires either provider).
- [x] Unit tests cover outbox retry/backoff logic (`ExponentialOutboxBackoffPolicyTests`, `OutboxProcessorTests` — success, retry-and-reschedule, manual-review-on-exhaustion, missing-handler, backlog-alert) and webhook idempotency (`EfWebhookEventStoreTests`, including a same-ID-different-source case).

## Implementation Notes
- `OutboxProcessor` (in `AkersSeptics.Core`) holds the retry/backoff/manual-review/backlog-alert decision logic and is fully unit-testable without EF Core or hosting, via `IOutboxStore`/`IManualReviewQueue`/`IAlertNotifier` fakes in `AkersSeptics.Tests/Outbox`.
- `AkersSeptics.Jobs/Outbox/OutboxDispatcherHostedService` is the only piece that depends on hosting (`BackgroundService` + `IServiceScopeFactory`, since `AppDbContext`-backed stores are scoped).
- `CrmUpsertCustomerHandler` is a sample `IOutboxMessageHandler` wiring an actual CRM call; future features (03+) add more handlers (e.g. `sms.send`, `crm.create-contract`) the same way — register via `AddOutboxProcessing()`.
- Confirmed via `dotnet build Site.slnx` (0 errors) and `dotnet test` (17/17 passing).
- EF migration applied against the local PostgreSQL 19 instance via `dotnet ef database update`, creating `OutboxMessages`, `ManualReviewItems`, `WebhookEvents` with the required unique indexes.

## Out of Scope / Guardrails
- UI features (estimator, scheduler, texting, checkout) are not built here — only the integration contracts and adapters they will depend on.
- If Zoho lacks an API for a given object, fall back per PRD (e.g., Twilio for SMS, Stripe for payments) behind the same interface — do not block this slice on Zoho answering every open question.
