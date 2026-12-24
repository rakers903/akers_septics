# 07.01: Plan Catalog & Orders Tables

- **Status:** Todo
- **Depends On:** `06-two-way-texting-compliance/`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the owner, I need a server-side-controlled plan catalog so checkout can never be manipulated into a wrong price.

## Acceptance Criteria

- [ ] `Plans`/`Orders` tables store the plan catalog and price tier.
- [ ] Checkout (built in later sub-features) accepts only catalog plan IDs and ignores any client-supplied price.

## Out of Scope / Guardrails

- No UI in this slice — data model and catalog access only.

## On Completion

- Explain the steps to manually test the changes
