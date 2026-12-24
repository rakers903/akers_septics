# 07.05: Request/CRM-Failure Fallback & Tests

- **Status:** Todo
- **Depends On:** `04-zoho-post-purchase.md` (renamed Zoho lead-submission
  sub-feature — see `../_index.md`'s "Scope change" section)
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## Scope note (2026-12-24)

Renamed from "Payment-Success/CRM-Failure Fallback & Tests" — there is no
payment in v1's scope (see `../_index.md`). The edge case this sub-feature
protects is now "a submitted request's Zoho lead write fails," not "payment
succeeded but the Zoho write failed." Re-apply the original
payment-success framing to this sub-feature once real checkout
(`03-hosted-payment.md`) is picked back up post-launch.

## User Story & Goal

As the office, a submitted maintenance-contract request must never be lost or silently unreconciled, even if the Zoho lead write fails.

## Acceptance Criteria

- [ ] If the Zoho lead write fails after a request is submitted, the request lands in the manual-review queue (from `02-crm-integration-layer.md`) with a staff alert. (Staff resolve it via the admin page in `10-launch-readiness-observability/07-manual-review-queue-ui.md`, since this is not yet built; this slice only needs the item to land in the queue correctly, not the resolution UI.)
- [ ] Unit/integration tests cover the request-submitted/CRM-failure edge case explicitly.

## Out of Scope / Guardrails

- No contract-aware discounting in the repair estimator — confirmed out of scope per PRD decision ledger.
- Payment-success/CRM-failure handling (the original framing) is deferred along with `03-hosted-payment.md` — revisit this file's framing once real checkout ships.

## On Completion

- Explain the steps to manually test the changes
