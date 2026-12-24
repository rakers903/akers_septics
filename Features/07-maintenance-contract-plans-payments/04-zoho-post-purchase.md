# 07.04: Zoho Lead Submission on Request

- **Status:** Todo
- **Depends On:** `02-checkout-flow-ui.md` (renamed request flow UI — this
  sub-feature's v1 `Depends On` is `02`, not `03`, since `03` is deferred;
  see `../_index.md`'s "Scope change" section)
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## Scope note (2026-12-24)

Renamed from "Zoho Post-Purchase Automation" — there is no purchase/payment
in v1's scope (see `../_index.md`). This sub-feature now submits the
request as a Zoho CRM lead via the existing, already-verified
`crm.create-lead` outbox pipeline (same path the Contact form and
Estimator use — see `Features/docs/zoho-credential-retrofit-roadmap.md`
Steps 1 and 3), instead of creating a Zoho Books contract/invoice and
scheduling a recurring visit, which both required real payment to trigger
and are deferred along with `03-hosted-payment.md`.

## User Story & Goal

As the office, I need a submitted maintenance-contract request to show up automatically as a Zoho CRM lead so I can follow up and close the sale by phone/invoice.

## Acceptance Criteria

- [ ] On submit: the request is sent to Zoho CRM as a lead via the existing `crm.create-lead` outbox message type (reusing `LeadSubmissionService`'s construction, not a new payload shape), and a confirmation text/email is sent to the customer.
- [ ] The submitted plan/price and customer/service-address fields are visible on the resulting Zoho CRM lead record, the same way Contact-form fields are today.

## Out of Scope / Guardrails

- No Zoho Books contract/invoice creation, no recurring-visit scheduling, and no receipt — all require real payment, which is deferred (see `03-hosted-payment.md`).
- Failure handling when the Zoho lead write fails is built in `05-failure-fallback-tests.md`.

## On Completion

- Explain the steps to manually test the changes
