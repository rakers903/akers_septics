# 07.01: Plan Catalog & Requests Tables

- **Status:** Todo
- **Depends On:** `06-two-way-texting-compliance/`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## Scope note (2026-12-24)

`Orders` is renamed `Requests` here — see `../_index.md`'s "Scope change"
section: v1 is a lead-capture request flow, not a paid checkout, so there
is no order/payment to persist yet, only the submitted request. The schema
should still be modeled so a future `Orders`/payment table can reference a
`Request` id later without a rename, since real checkout is deferred, not
cancelled.

## User Story & Goal

As the owner, I need a server-side-controlled plan catalog so the request flow can never be manipulated into showing a wrong price, and so the data model is ready for real checkout later without a rework.

## Acceptance Criteria

- [ ] `Plans` table stores the plan catalog and price tier (name, fixed price, recurrence/term description, active flag).
- [ ] `Requests` table stores a submitted maintenance-contract request (catalog plan id, customer/service-address fields, submission timestamp, outbox/lead status) — mirrors the shape of `Lead` where practical for consistency.
- [ ] The request flow (built in later sub-features) accepts only catalog plan IDs and ignores any client-supplied price.

## Out of Scope / Guardrails

- No UI in this slice — data model and catalog access only.
- No `Orders`/payment table yet — deferred along with real checkout per `../_index.md`.

## On Completion

- Explain the steps to manually test the changes
