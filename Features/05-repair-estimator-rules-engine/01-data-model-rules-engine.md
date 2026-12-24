# 05.01: Estimator Data Model & Rules Engine

- **Status:** Done
- **Depends On:** `04-online-scheduling.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the owner, I need the base price ranges and modifiers stored in editable tables so I can tune pricing without a deploy, and as the system, I need every quoted number to trace back to a stored rule.

## Acceptance Criteria

- [ ] `EstimateRules`/`EstimateModifiers` tables store base low/high per repair type and modifiers (trigger, lowDelta, highDelta, reason, version), editable by the owner without a deploy.
- [ ] `Estimates` table stores answersJson, low, high, appliedModifierIds, leadId.
- [ ] Rules engine enforces a minimum spread on every computed range; range never collapses to a single number.
- [ ] Every number produced by the engine traces to a stored rule ID.
- [ ] Unit tests cover every repair type's rule set, including minimum-spread enforcement.

## Out of Scope / Guardrails

- No pumping modifiers (tank size, lid burial, truck access distance, years since pumped).
- No inspection pricing path.
- Illustrative dollar values in the PRD are placeholders; real base ranges/modifiers must be supplied by the owner and validated against real invoices monthly post-launch.
- No UI work in this slice — engine and persistence only.

## On Completion

- Explain the steps to manually test the changes

### Manual test steps

1. From the repo root, run `dotnet test AkersSeptics.Tests/AkersSeptics.Tests.csproj --filter FullyQualifiedName~Estimator` — all `EstimatorEngineTests` (every repair type, minimum-spread enforcement, "I don't know" widening, rule-ID traceability) and `EstimateRuleSeederTests` should pass.
2. Start a local PostgreSQL instance and set the `AppDb` connection string (see `appsettings.Development.json`), then run `dotnet run --project AkersSeptics.Web`. On startup the app applies the new `AddEstimatorRulesEngine` migration and seeds one starter `EstimateRule` (with modifiers) per `RepairType` via `EstimateRuleSeeder`.
3. Inspect the database directly (e.g. `psql` or a GUI client) and confirm:
   - `EstimateRules` has exactly one active row per repair type (spray head, aerator, pump, float switch, alarm, cracked/broken pipe, other) with `BaseHigh - BaseLow >= MinimumSpread`.
   - `EstimateModifiers` rows reference those rules and include at least one `*.unknown`-suffixed trigger per repair type (the "I don't know" widening factor).
4. Restart the app a second time and re-check the row counts in `EstimateRules`/`EstimateModifiers` — they should be unchanged (the seeder is idempotent and never overwrites an owner's edits to an existing rule).
5. No UI exists yet for this slice (by design — see "Out of Scope" above); the engine is exercised directly via `EstimatorEngine.CalculateAsync`/`EstimatorEngine.Calculate` until Features/05 sub-feature 02 wires up the flow UI.
