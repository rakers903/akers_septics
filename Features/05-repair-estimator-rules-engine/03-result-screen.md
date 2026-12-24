# 05.03: Estimator Result Screen

- **Status:** Done
- **Depends On:** `02-estimator-flow-ui.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a homeowner who just answered the estimator questions, I want a clear, trustworthy result screen showing my price range and what could move it, so I can decide to book.

## Acceptance Criteria

- [x] Result screen shows a range bar with a marker for the most common outcome.
- [x] "What could push your price toward the high end" lists only triggered factors, each with a dollar effect and plain-English reason.
- [x] "What could keep it near the low end" section included.
- [x] Required disclaimer shown: a technician confirms the final price on-site before work starts.
- [x] Estimator does **not** check contract/customer status before pricing — repairs are billed the same regardless of contract status.

## Out of Scope / Guardrails

- No pumping or inspection pricing language.
- Saving the estimate to Zoho and the action buttons ("Book this visit," "Text me this estimate," "Call us") are built in `04-lead-outbox-integration.md`, not here.

## On Completion

### Manual test steps

1. From the repo root, run `dotnet test AkersSeptics.Tests/AkersSeptics.Tests.csproj --filter FullyQualifiedName~Estimator --nologo` — all `EstimatorFlowTests` (including the new `ResultScreen_ShowsRangeBarHighLowFactorsAndDisclaimer` test), `EstimatorEngineTests`, and `EstimateRuleSeederTests` should pass.
2. Start a local PostgreSQL instance, set the `AppDb` connection string, then run `dotnet run --project AkersSeptics.Web`.
3. Visit `/estimator`, pick a repair type with both a symptom and access modifier (e.g. "Pump"), answer "Yes" to the symptom question so at least one high-end factor triggers, answer the access/duration questions (try "I don't know" on duration to trigger the `duration.unknown` factor too), enter a ZIP, skip the photo, and click "See my estimate."
4. On the done screen, confirm: a range bar renders with a marker roughly at the midpoint of the low/high range; a "What could push your price toward the high end" list shows only the factors you actually triggered, each with a `+$X` amount and its plain-English reason; a "What could keep it near the low end" section is present; and the disclaimer text states a technician confirms the final price on-site before work starts and work only begins after approval.
5. Repeat without triggering any modifiers (e.g. "Other / not sure" repair type, answering "No"/skipping optional steps) and confirm the high-end section instead shows the "Nothing you've told us so far pushes the price above the base range" fallback message rather than an empty list.
