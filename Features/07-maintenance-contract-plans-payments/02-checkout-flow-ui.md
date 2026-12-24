# 07.02: Request Flow UI

- **Status:** Todo
- **Depends On:** `01-plan-catalog-tables.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## Scope note (2026-12-24)

Renamed from "Checkout Flow UI" — see `../_index.md`'s "Scope change"
section. This is now the full homeowner-facing flow for v1 (ends at
submission, not payment); `03-hosted-payment.md` (real payment) is
deferred, so this flow's "confirmation" step is the end of the v1 user
journey, not a step before payment.

## User Story & Goal

As a homeowner, I want a simple flow to request my maintenance contract plan online, without needing to call.

## Acceptance Criteria

- [ ] Request flow: plan selection → customer and service address → agreement checkbox with linked terms → confirmation.
- [ ] Confirmation screen clearly tells the customer the office will follow up by phone/text to finish setting up billing (since no payment is captured online yet).
- [ ] Plan terms clearly state exclusions (repairs billed separately, regardless of contract status).
- [ ] Submission is sent to Zoho CRM as a lead via the existing outbox pipeline — built in `04-zoho-post-purchase.md` (renamed scope, see that file).

## Out of Scope / Guardrails

- No payment capture in this sub-feature or this feature's v1 scope — see `03-hosted-payment.md`'s deferred status.
- Zoho lead submission itself is built in `04-zoho-post-purchase.md`.

## On Completion

- Explain the steps to manually test the changes
