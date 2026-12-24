# 05: Repair Estimator Rules Engine

- **Status:** Done
- **Depends On:** `04-online-scheduling.md`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As a homeowner with a symptom (alarm, no spray, aerator issue, pump not running, cracked pipe, etc.), I need an honest price range with a plain-English explanation of what could push it higher, so I can trust the company enough to book without a free truck roll.

Build the one-question-per-screen estimator flow for repairs, the DB-editable base range + modifier rules engine, and the result screen with high-end/low-end explainers and rule-ID traceability.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [x] Estimator flow: repair type (spray head, aerator, pump, float switch, alarm, cracked/broken pipe, other/not sure) → system basics → access questions → symptom history/duration → ZIP (service-area check) → optional photo upload → result screen.
- [x] Every question accepts "I don't know"; this widens the range rather than forcing a guess, with the reason shown.
- [x] `EstimateRules`/`EstimateModifiers` tables store base low/high per repair type and modifiers (trigger, lowDelta, highDelta, reason, version), editable by the owner without a deploy.
- [x] Result screen shows a range bar with a marker for the most common outcome, "What could push your price toward the high end" (only triggered factors, each with a dollar effect and plain-English reason), "What could keep it near the low end," and the required disclaimer that a technician confirms the final price on-site before work starts.
- [x] Minimum spread enforced on every range; range never collapses to a single number.
- [x] Every number shown traces to a stored rule ID, saved with the lead (`Estimates` table: answersJson, low, high, appliedModifierIds, leadId).
- [x] Estimate is saved to Zoho (via outbox) once the customer shares contact info; buttons for "Book this visit," "Text me this estimate," "Call us."
- [x] Estimator does **not** check contract/customer status before pricing — repairs are billed the same regardless of contract status.
- [x] Unit tests cover every repair type's rule set, including minimum-spread and "I don't know" widening behavior.

## Out of Scope / Guardrails

- No pumping modifiers (tank size, lid burial, truck access distance, years since pumped) — these do not apply to this business and must not appear in the rule set.
- No inspection pricing path.
- Illustrative dollar values in the PRD are placeholders; real base ranges/modifiers must be supplied by the owner and validated against real invoices monthly post-launch.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `05-repair-estimator-rules-engine/` in `../TODO.md`.
