# 03: Lead Capture, Consent & Outbox Writes

- **Status:** Done
- **Depends On:** `02-crm-integration-layer.md`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As a homeowner filling out a contact or quick-quote form, I need my info and texting consent captured clearly, and as the office, I need every lead to land in Zoho reliably, even if Zoho is briefly unreachable.

Build the quick contact form (with SMS consent checkbox), the `Leads` and `Consents` tables, and the outbox-backed Zoho lead creation flow.

## Acceptance Criteria

- [x] Contact form captures name, phone, email, message, and an explicit SMS consent checkbox (program name, frequency, "msg and data rates may apply", STOP/HELP language).
- [x] Consent records stored with timestamp, IP, and source; revocation (STOP) updates the record.
- [x] Lead submission writes to the local `Leads` table immediately and queues a Zoho write via the outbox — form never blocks or fails due to a Zoho outage.
- [x] Server-side validation and rate limiting / bot protection on the form endpoint.
- [x] Confirmation message shown to the user on submit; if Markate is down, copy reads "We received your request and will confirm by text shortly."
- [x] bUnit component tests for the form; unit tests for consent storage and outbox enqueue logic.

## Out of Scope / Guardrails

- No scheduling or payment logic in this slice.
- No pumping/inspection form options — service-type dropdown reflects repairs + maintenance contract inquiry only.

## On Completion

- Explain the steps to manually test the changes
