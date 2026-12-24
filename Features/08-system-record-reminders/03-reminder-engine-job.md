# 08.03: Reminder Engine Background Job

- **Status:** Todo
- **Depends On:** `02-zoho-mirroring-event-wiring.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a contract customer, I want to be reminded before my maintenance visit or renewal is due so I don't lapse out of county compliance.

## Acceptance Criteria

- [ ] `Reminders` table added.
- [ ] Reminder engine schedules a text and email before the contract renewal/service-due date (e.g., 30 days out and again at due), with a one-tap booking/renewal link.
- [ ] Target: over 60% of active maintenance-contract customers on an active reminder schedule.

## Out of Scope / Guardrails

- No pumping-due reminders — reminders are scoped to maintenance-contract renewal/service-due dates only.
- STOP handling and tests are covered in `04-stop-and-tests.md`.

## On Completion

- Explain the steps to manually test the changes
