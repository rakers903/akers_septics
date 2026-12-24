# 06.04: STOP Compliance & A2P 10DLC Registration

- **Status:** Todo
- **Depends On:** `03-after-hours-autoreply.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the business, I must honor opt-outs immediately everywhere and be properly registered with carriers before sending production texts.

## Acceptance Criteria

- [ ] STOP is honored immediately across all systems (site, Zoho, SMS provider); consent/revocation records store timestamp and source.
- [ ] STOP stops reminder texts immediately as well.
- [ ] A2P 10DLC registration (or toll-free verification) completed before this feature ships to production.

## Out of Scope / Guardrails

- SMS opt-out/STOP rate is a guardrail metric — a spike must trigger investigation before further texting features ship.

## On Completion

- Explain the steps to manually test the changes
