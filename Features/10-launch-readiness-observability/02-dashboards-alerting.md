# 10.02: Guardrail Dashboards & Alerting

- **Status:** Todo
- **Depends On:** `01-observability-wiring.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the owner, I need live visibility into the key guardrail metrics and alerts when things degrade.

## Acceptance Criteria

- [ ] Guardrail metrics dashboards live: booking completion rate, first-reply-to-text time, Zoho outbox failure rate, SMS opt-out rate, mobile LCP, estimator completion rate, contract reminder coverage.
- [ ] Alerting configured for outbox backlog growth and manual-review-queue entries.

## Out of Scope / Guardrails

- Soft launch execution is covered in `05-soft-launch.md`.

## On Completion

- Explain the steps to manually test the changes
