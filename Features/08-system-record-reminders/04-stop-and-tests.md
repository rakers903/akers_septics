# 08.04: Reminder STOP Compliance & Tests

- **Status:** Todo
- **Depends On:** `03-reminder-engine-job.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the business, I must honor STOP for reminder texts immediately, and I need confidence the reminder logic is correct.

## Acceptance Criteria

- [ ] STOP stops all reminder texts immediately, consistent with `06-two-way-texting-compliance/`.
- [ ] Unit tests cover reminder scheduling logic and multi-system-per-address handling.

## Out of Scope / Guardrails

- No customer-facing account portal in v1 — system record remains office-facing and reminder-triggering only.

## On Completion

- Explain the steps to manually test the changes
