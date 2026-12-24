# 08.01: SystemRecords Table

- **Status:** Todo
- **Depends On:** `07-maintenance-contract-plans-payments/`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the office, I need a durable per-property record of system details that supports multiple systems per address.

## Acceptance Criteria

- [ ] `SystemRecords` table stores system type, number of tanks/aerators, access notes, gate code, photos, repair history, and contract status per property; supports multiple systems per address.

## Out of Scope / Guardrails

- No event wiring or Zoho mirroring yet — data model only, built next in `02-zoho-mirroring-event-wiring.md`.

## On Completion

- Explain the steps to manually test the changes
