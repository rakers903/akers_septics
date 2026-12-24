# 07.03: PCI-Compliant Hosted Payment

- **Status:** Deferred (2026-12-24) — not started, and not part of v1's
  execution order. See `../_index.md`'s "Scope change" section and
  `Features/docs/zoho-credential-retrofit-roadmap.md` Step 4: real payment
  is blocked on the business's DBA/entity formation and business bank
  account, both required before any payment gateway can be verified/
  connected to Zoho Books. This sub-feature stays in the folder as the
  starting point for when that blocker is resolved — do not build it as
  part of v1.
- **Depends On:** `02-checkout-flow-ui.md` (now the request flow UI, see
  that file's scope note)
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a homeowner, I want to pay for my contract securely without the site ever handling my card data.

## Acceptance Criteria

- [ ] Payment method step uses a PCI-compliant hosted flow; card numbers never touch the site.
- [ ] Successful payment produces an order record ready for post-purchase processing.

## Out of Scope / Guardrails

- No card data stored anywhere in the app's own database.
- Zoho contract/visit creation on success is built in `04-zoho-post-purchase.md`.
- **Not part of v1's build order** — skip this file in `../TODO.md` until business formation is resolved; `04-zoho-post-purchase.md` in v1 is built against the lead-capture flow instead, without this step.

## On Completion

- Explain the steps to manually test the changes
