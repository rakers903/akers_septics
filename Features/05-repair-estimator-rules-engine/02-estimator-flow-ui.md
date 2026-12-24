# 05.02: Estimator Flow UI

- **Status:** Done
- **Depends On:** `01-data-model-rules-engine.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a homeowner, I want a simple one-question-per-screen flow to describe my repair symptom so I can get a price range without a phone call.

## Acceptance Criteria

- [x] Estimator flow: repair type (spray head, aerator, pump, float switch, alarm, cracked/broken pipe, other/not sure) → system basics → access questions → symptom history/duration → ZIP (service-area check) → optional photo upload → result screen.
- [x] Every question accepts "I don't know"; this widens the range rather than forcing a guess, with the reason shown.
- [x] Flow wires into the rules engine from `01-data-model-rules-engine.md` to compute the live range as answers are given.
- [x] Unit/bUnit tests cover "I don't know" widening behavior at the UI/flow level.

## Out of Scope / Guardrails

- No pumping or inspection questions.
- Result screen rendering is built in `03-result-screen.md`, not here — this
  slice shows only a simple running total range while mid-flow and a bare
  final range + the live range's "Success: false" error text at the end.

## On Completion

### Manual test steps

1. From the repo root, run `dotnet test AkersSeptics.Tests/AkersSeptics.Tests.csproj --filter FullyQualifiedName~Estimator --nologo` — all `EstimatorFlowTests` (repair-type rendering, one-question-per-screen, "I don't know" widening the live range) plus the existing `EstimatorEngineTests`/`EstimateRuleSeederTests` should pass.
2. Start a local PostgreSQL instance, set the `AppDb` connection string, then run `dotnet run --project AkersSeptics.Web`.
3. Visit `/estimator` in a browser (or tap "Get an Instant Estimate" on the home page). Pick a repair type (e.g. "Pump") and click Next — a live estimate banner ("Current estimate: $X – $Y") should appear reflecting the seeded base range for that repair type.
4. Step through system basics, the symptom question (answer "Yes" to e.g. "Is the pump not running at all?"), the access question, and the duration question — after each step, confirm the live range updates (the high end increases when you answer "Yes" to a modifier-backed question).
5. On the duration step, select "I don't know" instead of a specific band and confirm the high end of the live range widens further (the `duration.unknown` modifier applying) compared to picking a known duration band.
6. Enter a ZIP code; if `ServiceArea:Zips` is configured and the ZIP is outside it, confirm the "outside our current service area" message appears.
7. Skip or attach a photo, click "See my estimate," and confirm the final range renders on the done screen along with the required disclaimer placeholder text (full disclaimer/result breakdown ships in sub-feature 03).
