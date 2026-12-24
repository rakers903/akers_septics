# 07.04: Zoho Post-Purchase Automation

- **Status:** Todo
- **Depends On:** `03-hosted-payment.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the office, I need the customer, contract, and first visit created automatically in Zoho the moment payment succeeds.

## Acceptance Criteria

- [ ] On success: create/update the customer and recurring contract in Zoho (via outbox), schedule the first visit, and send a receipt and welcome text.

## Out of Scope / Guardrails

- Failure handling when the Zoho write fails after payment succeeds is built in `05-failure-fallback-tests.md`.

## On Completion

- Explain the steps to manually test the changes
