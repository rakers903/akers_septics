# 06.02: Two-Way Inbox & Logging

- **Status:** Todo
- **Depends On:** `01-text-us-deeplink-consent.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the office, I need every inbound/outbound text tied to the right customer record so staff have full context, and I need a real live-texting workspace since Zoho has no two-way SMS product to fall back on.

**Admin UI decision:** Zoho has no texting/SMS product (`Features/docs/zoho-discovery-spike.md`'s Texting row), so this is not an "only if Zoho is insufficient" fallback — a staff-only Blazor inbox is required for the actual live two-way thread. Zoho CRM logging is a secondary history/reporting copy, not the working inbox.

## Acceptance Criteria

- [ ] Inbound/outbound texts are logged to the customer's Zoho CRM record (history/reporting copy).
- [ ] A staff-only Blazor inbox is built with live updates via SignalR, assign/resolve, canned replies, and a system-record sidebar, with role-based access (dispatch/office/owner) — this is the actual working inbox staff use to read/reply.

## Out of Scope / Guardrails

- After-hours auto-reply and compliance/STOP handling are built in later sub-features of this folder.

## On Completion

- Explain the steps to manually test the changes
