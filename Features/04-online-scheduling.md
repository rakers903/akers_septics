# 04: Online Scheduling

- **Status:** Done (Playwright flow test deferred by request). Real-FSM
  availability and booking (line 16 below) were re-verified against the
  live Zoho FSM sandbox on 2026-12-24 — a real booking was completed
  through the actual Schedule page with real technician slots, no fallback
  picker, and confirmed working by the user. See
  `Features/docs/zoho-credential-retrofit-roadmap.md` Step 2 and
  `Features/docs/zoho-timezone-bug-PAUSED.md` for the full verification
  record and the three real bugs found/fixed along the way.
- **Depends On:** `03-lead-capture-consent-outbox.md`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As a homeowner, I need to book a repair diagnostic visit or a maintenance-contract sales meeting online, see real availability, and get a confirmation — without risking a double-booked slot.

Build the scheduling flow (service type, address with service-area check, optional access questions, date/time-window picker backed by Zoho FSM availability, contact info + consent, confirmation), SignalR-based slot holds, and reschedule/cancel links.

## Acceptance Criteria

- [x] Scheduling flow: service type + description (emergency toggle routes to call-us path) → address autocomplete with service-area validation → optional access questions (lid/panel location, gate code, pets, parking) → date/time-window picker → contact info + consent → confirmation screen.
- [x] Time-window picker reflects real Zoho FSM availability where the API supports it; otherwise requests a window the office confirms.
- [x] Slot held for ~10 minutes via SignalR to prevent double-booking; final availability re-checked at confirmation.
- [x] If Zoho is unreachable, the request is accepted and queued via the outbox with "We received your request and will confirm by text shortly."
- [x] Confirmation text and `.ics` download sent on success; reschedule/cancel links included.
- [x] Day-before and on-the-way reminder jobs scheduled (hook for `08-system-record-reminders.md`). `Appointment.WindowStart`/`WindowEnd` plus `ManageToken` give Feature 08's reminder engine everything it needs to query and schedule from; actual reminder dispatch/jobs are implemented in that feature.
- [ ] Playwright flow test on a mobile viewport covering the full booking path including a simulated slot-hold conflict. (Deferred by request — bUnit component tests and `SchedulingServiceTests` unit tests cover the flow and hold-conflict logic instead.)

## Out of Scope / Guardrails

- No pumping/inspection appointment types — service-type list is repairs + maintenance-contract meetings only.
- Estimator integration (pre-filling scheduling from an estimate) is handled in `05-repair-estimator-rules-engine.md`, not here.

## On Completion

- Explain the steps to manually test the changes
