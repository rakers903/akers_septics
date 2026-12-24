# 07.03: PCI-Compliant Hosted Payment

- **Status:** Todo
- **Depends On:** `02-checkout-flow-ui.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As a homeowner, I want to pay for my contract securely without the site ever handling my card data.

## Acceptance Criteria

- [ ] Payment method step uses a PCI-compliant hosted flow; card numbers never touch the site.
- [ ] Successful payment produces an order record ready for post-purchase processing.

## Out of Scope / Guardrails

- No card data stored anywhere in the app's own database.
- Zoho contract/visit creation on success is built in `04-zoho-post-purchase.md`.

## On Completion

- Explain the steps to manually test the changes
