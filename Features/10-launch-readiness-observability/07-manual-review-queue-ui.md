# 10.07: Manual-Review Queue Staff UI

- **Status:** Todo
- **Depends On:** `06-staff-runbook.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As office staff, when a payment or scheduling write succeeds locally but the
corresponding Zoho write fails after retries, I need to see that item and
mark it resolved once I've handled it by hand — otherwise it's invisible and
could sit forever.

**Admin UI decision:** `IManualReviewQueue` / `EfManualReviewQueue` (built in
`02-crm-integration-layer.md`) already stores open review items and
`OutboxProcessor` already enqueues them and fires `IAlertNotifier` on
creation, but nothing in the codebase calls `IManualReviewQueue.GetOpenItemsAsync`
or `ResolveAsync` today — there is no way to see or close out an item. Because
a review item only exists *because* the matching Zoho write failed, this data
has no Zoho-side equivalent to view it in — Zoho's own dashboard cannot
substitute here. A small internal, staff-only Blazor page is required (not
customer-facing, same role-based access pattern as the texting inbox from
Feature 06).

## Acceptance Criteria

- [ ] A staff-only, authenticated Blazor page lists open `ManualReviewItem`s (message type, failure reason, created-at, age) via `IManualReviewQueue.GetOpenItemsAsync`.
- [ ] Staff can mark an item resolved (resolved-by, resolution notes) via `IManualReviewQueue.ResolveAsync`; resolved items drop off the open list.
- [ ] Access is restricted to office/owner roles, consistent with the role-based access pattern used by the texting inbox (`06-two-way-texting-compliance/02-inbox-logging.md`).
- [ ] Page links back to the underlying outbox message payload so staff have enough context (customer, order, etc.) to act without needing direct database access.

## Out of Scope / Guardrails

- This page only surfaces outbox/manual-review failures already captured by `02-crm-integration-layer.md`; it does not change retry/backoff behavior or alerting itself.
- No new alerting channel is built here — `IAlertNotifier` already fires at enqueue time; this page is the resolution workflow only.

## On Completion

- Explain the steps to manually test the changes
