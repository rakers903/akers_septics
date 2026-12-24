# 06.01: "Text Us" Deep Link & Consent Checkbox

- **Status:** Done
- **Depends On:** `05-repair-estimator-rules-engine/`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a mobile visitor, I want a one-tap way to text the business, and I need to give clear consent before any form can lead to texting.

## Acceptance Criteria

- [x] "Text us" button opens the native SMS app to the business number on mobile.
- [x] Express written consent checkbox present on every form that can lead to texting (program name, frequency, "msg and data rates may apply," STOP/HELP language) — reuses consent capture from `03-lead-capture-consent-outbox.md`.

## Implementation Notes

- Added `AkersSeptics.Web.Client.BusinessInfo`, the single source of truth for
  the business phone number (`PhoneNumber`/`PhoneDisplay`) and the SMS
  consent language (`SmsConsentText`). Previously the phone number was
  hardcoded separately in `StickyActionBar.razor`, `EstimatorFlow.razor`, and
  `SchedulingFlow.razor` and had drifted out of sync (`+15555551234` vs.
  `+15555555555`); the consent text was likewise duplicated verbatim in three
  places. All of these now reference `BusinessInfo` instead.
- `BusinessInfo` lives in `AkersSeptics.Web.Client` (not `AkersSeptics.Core`)
  so it stays reachable from pure-SSR components in `AkersSeptics.Web` (via
  the project reference already present) without giving the WASM client a
  reference to `AkersSeptics.Core`/CRM/SMS code, preserving the existing
  security boundary documented in `AkersSeptics.Web.Client/Program.cs`.
- Added `AkersSeptics.Web/Components/Shared/TextUsButton.razor`: a pure-SSR
  (no `@rendermode`) "Text us" link so pages like Home can offer a
  text-us call-to-action above the fold, in addition to the always-present
  sticky bottom bar. Wired into `Home.razor`; `Contact.razor` got explicit
  `tel:`/`sms:` links using the same `BusinessInfo` constant.
- `StickyActionBar`'s existing `sms:`/`tel:` links already satisfied the
  "opens the native SMS/phone app" criterion (Feature 01) — this slice makes
  the number consistent everywhere and adds the above-the-fold CTA.
- The SMS consent checkbox (with program name, frequency, "msg and data
  rates may apply," and STOP/HELP language) was already present on the
  contact form, scheduling flow's contact step, and the estimator's "text me
  this estimate" inline form (Feature 03 / 04 / 05.04) — this slice
  de-duplicates that text to one constant rather than adding new UI.
- New tests: `AkersSeptics.Tests/TextUsButtonTests.cs` (renders an `sms:`
  link to `BusinessInfo.PhoneNumber`; renders with no interactive render
  mode registered, matching `StickyActionBarTests`' pattern).
- Verified via `dotnet build Site.slnx` (0 errors) and
  `dotnet test Site.slnx` (98/98 passing, including the 2 new tests).

## Out of Scope / Guardrails

- No desktop chat widget in v1 — desktop visitors use a simple consent-gated contact form that continues by SMS.
- Inbox logging, auto-reply, and STOP handling are built in later sub-features of this folder.

## On Completion

- Explain the steps to manually test the changes
