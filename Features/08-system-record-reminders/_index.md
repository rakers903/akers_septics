# 08: System Record & Reminders

- **Status:** Todo (see `TODO.md` in this folder for sub-feature breakdown)
- **Depends On:** `07-maintenance-contract-plans-payments/`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As the office, I want every estimate, booking, or contract purchase to build a durable "system record" per property, and as a contract customer, I want to be reminded before my maintenance visit or renewal is due so I don't lapse out of county compliance.

Build the `SystemRecords` and `Reminders` tables, mirror system-record fields to/from Zoho, and build the reminder background job.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [ ] `SystemRecords` table stores system type, number of tanks/aerators, access notes, gate code, photos, repair history, and contract status per property; supports multiple systems per address.
- [ ] System record is created/updated from estimator, scheduling, and contract-purchase events, mirrored to Zoho CRM custom fields/notes.
- [ ] Reminder engine schedules a text and email before the contract renewal/service-due date (e.g., 30 days out and again at due), with a one-tap booking/renewal link.
- [ ] STOP stops all reminder texts immediately, consistent with `06-two-way-texting-compliance/`.
- [ ] Target: over 60% of active maintenance-contract customers on an active reminder schedule.
- [ ] Unit tests cover reminder scheduling logic and multi-system-per-address handling.

## Out of Scope / Guardrails

- No customer-facing account portal in v1 (Phase 8 candidate) — system record is office-facing and reminder-triggering only in this slice.
- No pumping-due reminders — reminders are scoped to maintenance-contract renewal/service-due dates only.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `08-system-record-reminders/` in `../TODO.md`.
