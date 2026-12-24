# 07.05: Payment-Success/CRM-Failure Fallback & Tests

- **Status:** Todo
- **Depends On:** `04-zoho-post-purchase.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the office, a payment must never be lost or silently unreconciled, even if the Zoho write fails.

## Acceptance Criteria

- [ ] If the Zoho contract write fails after payment succeeds, the order lands in the manual-review queue (from `02-crm-integration-layer.md`) with a staff alert. (Staff resolve it via the admin page in `10-launch-readiness-observability/07-manual-review-queue-ui.md`, since this is not yet built; this slice only needs the item to land in the queue correctly, not the resolution UI.)
- [ ] Unit/integration tests cover the payment-success/CRM-failure edge case explicitly.

## Out of Scope / Guardrails

- No contract-aware discounting in the repair estimator — confirmed out of scope per PRD decision ledger.

## On Completion

- Explain the steps to manually test the changes
