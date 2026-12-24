# 06: Two-Way Texting & SMS Compliance

- **Status:** Todo (see `TODO.md` in this folder for sub-feature breakdown)
- **Depends On:** `05-repair-estimator-rules-engine/`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As a customer, I want to text the business and get a fast, logged reply; as the office, I need every text tied to the right customer record and fully compliant with SMS regulations.

Build the "Text us" deep link, a staff-only Blazor two-way texting inbox (with every message also logged to the customer's Zoho CRM record for history/reporting), after-hours auto-reply, and full consent/STOP compliance.

**Admin UI decision:** `Features/docs/zoho-discovery-spike.md` already confirms
Zoho has no texting/SMS product at all (Twilio is the SMS provider behind
`ISmsProvider` regardless of CRM choice) — so "Zoho's inbox" was never a real
option for live two-way texting, and the earlier "if Zoho's inbox is
insufficient" hedge is resolved: the staff Blazor inbox in `02-inbox-logging.md`
is required, not optional. Zoho CRM is still where each message gets logged
as a note/activity on the customer record so office staff have history there
too, but the live thread, assign/resolve, and canned-reply workflow only
exists in the Blazor inbox.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [ ] "Text us" button opens the native SMS app to the business number on mobile.
- [ ] Inbound/outbound texts are logged to the customer's Zoho CRM record (history/reporting only) and to a staff-only Blazor inbox with live updates via SignalR, assign/resolve, canned replies, and a system-record sidebar, with role-based access (dispatch/office/owner) — the Blazor inbox is required since Zoho has no comparable texting product.
- [ ] After-hours auto-reply sends emergency instructions; appointment reminders and estimator/scheduler events post into the same thread for staff context.
- [ ] Express written consent checkbox present on every form that can lead to texting (program name, frequency, "msg and data rates may apply," STOP/HELP language) — reuses consent capture from `03-lead-capture-consent-outbox.md`.
- [ ] STOP is honored immediately across all systems (site, Zoho, SMS provider); consent/revocation records store timestamp and source.
- [ ] A2P 10DLC registration (or toll-free verification) completed before this feature ships to production.
- [ ] Reminder texts respect quiet hours.
- [ ] Median first-reply-to-text time (business hours) tracked and reported; target under 5 minutes.

## Out of Scope / Guardrails

- No desktop chat widget in v1 (deferred per PRD non-goals) — desktop visitors use a simple consent-gated contact form that continues by SMS.
- SMS opt-out/STOP rate is a guardrail metric — a spike must trigger investigation before further texting features ship.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `06-two-way-texting-compliance/` in `../TODO.md`.
