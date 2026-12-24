# 07: Maintenance Contract Plans & Request Flow

- **Status:** Todo (see `TODO.md` in this folder for sub-feature breakdown)
- **Depends On:** `06-two-way-texting-compliance/`
- **Source PRD:** `project_start_revised.md`

## Scope change (2026-12-24)

This feature was originally scoped as a full self-serve checkout with
real online payment (plan catalog → checkout → PCI-compliant hosted
payment → Zoho contract/visit creation). That scope is **deferred, not
cancelled**: the owner does not yet have the DBA/business entity formed or
a business bank account open, and every real payment gateway Zoho Books
can connect to (Zoho Payments, Stripe, etc.) requires KYC/KYB verification
of the receiving business plus a linked bank account before it can process
a real charge. See `Features/docs/zoho-credential-retrofit-roadmap.md` Step
4 for the full reasoning and the original task list, preserved there for
when business formation is resolved.

**v1 scope is now a "Request your maintenance contract" lead-capture
flow**, reusing the already-verified Step 1 lead pipeline (Contact form →
`LeadSubmissionService` → `crm.create-lead` outbox → Zoho CRM) instead of
building real checkout/payment. The plan catalog (`01-plan-catalog-tables.md`)
is still built now, since the request flow still needs to show real plans
and fixed prices — only the payment capture step is removed/deferred.

## User Story & Goal

As a homeowner who needs a county-required aerobic maintenance contract, I
want to see the available plans and fixed prices and request one online
without a phone call, and as the office, I need that request to show up as
a Zoho CRM lead so I can follow up and close the sale (by phone/invoice)
until real online payment is available.

Build the plan catalog, a request flow (plan, customer, service address,
agreement checkbox), and submission to Zoho CRM as a lead via the existing
outbox pipeline — no payment capture in this v1 scope.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [ ] `Plans` table stores the plan catalog and price tier, shown to the customer as a fixed price (no client-supplied price is ever trusted, consistent with the original payment-era requirement, even though no payment is captured yet).
- [ ] Request flow: plan selection → customer and service address → agreement checkbox with linked terms → confirmation.
- [ ] On submit: the request is sent to Zoho CRM as a lead (via the existing `crm.create-lead` outbox path), and the office receives it the same way Contact-form leads arrive today.
- [ ] If the Zoho lead write fails, the request lands in the manual-review queue (from `02-crm-integration-layer.md`) with a staff alert — a submitted request is never silently lost. Staff view/resolve that queue via the admin page built in `10-launch-readiness-observability/07-manual-review-queue-ui.md`.
- [ ] Plan terms clearly state exclusions (repairs billed separately, regardless of contract status) and that payment/final sign-up is completed with the office, not online, for now.
- [ ] Unit/integration tests cover the lead-submission-failure edge case explicitly.

## Out of Scope / Guardrails

- Only the aerobic maintenance contract plan(s) are shown/requestable online; repairs, pumping (not offered), and inspections (not offered) are never paid up front through the site, and are out of scope for this request flow entirely.
- No contract-aware discounting in the repair estimator — confirmed out of scope per PRD decision ledger.
- **No real payment capture, hosted payment UI, or Zoho Books contract/invoice write in this v1 scope** — deferred to post-launch per the scope change above. Do not build `03-hosted-payment.md`'s original PCI hosted-payment flow until the business-formation blocker is resolved; see that file for its deferred/updated scope.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `07-maintenance-contract-plans-payments/` in `../TODO.md`.
- When business formation is resolved and real checkout/payment is picked back up, treat `Features/docs/zoho-credential-retrofit-roadmap.md` Step 4's preserved task list as the starting point for a follow-on feature (re-add a payment sub-feature here, or a new `11-...` feature, whichever is current at that time).
