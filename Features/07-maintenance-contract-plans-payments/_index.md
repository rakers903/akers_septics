# 07: Maintenance Contract Plans & Payments

- **Status:** Todo (see `TODO.md` in this folder for sub-feature breakdown)
- **Depends On:** `06-two-way-texting-compliance/`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As a homeowner who needs a county-required aerobic maintenance contract, I want to buy it online at a fixed price without a phone call, and as the office, I need the contract and first visit created in Zoho automatically on success.

Build the plan catalog, checkout flow (plan, address, payment, agreement checkbox), PCI-compliant hosted payment, and the post-purchase Zoho contract/visit creation with manual-review fallback on failure.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [ ] `Plans`/`Orders` tables store the plan catalog and price tier; checkout accepts only catalog plan IDs and ignores any client-supplied price.
- [ ] Checkout flow: plan selection → customer and service address → payment method (PCI-compliant hosted flow; card numbers never touch the site) → agreement checkbox with linked terms → confirmation.
- [ ] On success: create/update the customer and recurring contract in Zoho (via outbox), schedule the first visit, and send a receipt and welcome text.
- [ ] If the Zoho contract write fails after payment succeeds, the order lands in the manual-review queue (from `02-crm-integration-layer.md`) with a staff alert — payment is never lost or silently unreconciled. Staff view/resolve that queue via the admin page built in `10-launch-readiness-observability/07-manual-review-queue-ui.md` (no Zoho-side equivalent exists for this data).
- [ ] Plan terms clearly state exclusions (repairs billed separately, regardless of contract status).
- [ ] Unit/integration tests cover the payment-success/CRM-failure edge case explicitly.

## Out of Scope / Guardrails

- Only the aerobic maintenance contract plan(s) are sold online; repairs, pumping (not offered), and inspections (not offered) are never paid up front through the site.
- No contract-aware discounting in the repair estimator — confirmed out of scope per PRD decision ledger.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `07-maintenance-contract-plans-payments/` in `../TODO.md`.
