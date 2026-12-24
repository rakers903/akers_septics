# 05.04: Estimate Lead & Outbox Integration

- **Status:** Done
- **Depends On:** `03-result-screen.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a homeowner who received an estimate, I want to easily book, get it texted to me, or call the office; as the office, I need the estimate saved against the lead in Zoho.

## Acceptance Criteria

- [x] Estimate is saved to Zoho (via outbox from `02-crm-integration-layer.md`) once the customer shares contact info.
- [x] Result screen buttons: "Book this visit" (routes into `04-online-scheduling.md` flow), "Text me this estimate," "Call us."
- [x] End-to-end unit tests cover the full estimator-to-lead-save path for every repair type's rule set.

## Out of Scope / Guardrails

- No contract/customer-status check gating this save — repairs are billed the same regardless of contract status.

## On Completion

### Manual test steps

1. From the repo root, run `dotnet test AkersSeptics.Tests/AkersSeptics.Tests.csproj --filter FullyQualifiedName~Estimator --nologo` — all `EstimateLeadServiceTests` (every repair type's end-to-end estimator-to-lead-save path, validation-failure-still-saves-the-estimate, "text me" consent gating, SMS queuing, no contract/customer-status dependency), the updated `EstimatorFlowTests` (new action buttons + inline "Text me this estimate" form), `EstimatorEngineTests`, and `EstimateRuleSeederTests` should all pass.
2. Start a local PostgreSQL instance, set the `AppDb` connection string, then run `dotnet run --project AkersSeptics.Web`.
3. Visit `/estimator`, pick a repair type, answer through to the done screen, and confirm three actions render: "Book this visit" (a link to `/schedule`), "Call us" (a `tel:` link), and a "Text me this estimate" toggle button.
4. Click "Book this visit" and confirm it navigates to `/schedule` (the online scheduling flow from Feature 04).
5. Click "Text me this estimate," fill in a name and phone, check the SMS consent box, and submit. Confirm the confirmation message ("We received your request and will confirm by text shortly.") replaces the action buttons.
6. Inspect the database (`psql` or a GUI client): confirm a new `Estimates` row exists with the computed low/high, rule ID, and applied modifier IDs, and that its `LeadId` is populated; confirm a new `Leads` row exists with `ServiceType = Repair` and `Source = website-estimator`; confirm an `OutboxMessages` row with `MessageType = crm.create-lead` and another with `MessageType = sms.send` (the latter's payload contains the quoted price range).
7. Retry "Text me this estimate" without checking the SMS consent box and confirm it fails validation with "SMS consent is required to text you this estimate." while the estimate itself is still saved (check `Estimates` — a row with a null `LeadId` should exist for that attempt).
