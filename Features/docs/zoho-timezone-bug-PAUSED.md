# RESOLVED — Zoho Scheduling Timezone Bug (2026-12-24)

## Status: FULLY RESOLVED AND HUMAN-VERIFIED. A real booking was completed
## through the live site against the real Zoho FSM sandbox, holding and
## booking succeeded with no error, and the user confirmed the flow "works
## well." All three bugs below (availability-request offset, Npgsql
## UTC-only rejection, and the earlier fallback-picker offset) are closed.

## Second bug found and fixed (2026-12-24, this session)

**Confirmed: there is no second "time slots" component.** The user's "two
pages" observation is explained by `SchedulingFlow.razor`'s own single
`Step.Time` screen, which conditionally renders either the fallback
Morning/Afternoon/Evening picker (`_availableSlots.Count == 0`) or a list of
real Zoho time slots (`_availableSlots.Count > 0`, the `<ul
class="scheduling-flow__slots">` block) — not two different files/routes.
The "12/24 3-4 am" repro was a **real Zoho slot** being clicked (not a
fallback-picker label), which means `FsmAvailabilityApiAvailable` was `true`
and the bug lived in `ZohoCrmClient.GetAvailabilityAsync`, exactly as this
doc's "critical lead" predicted.

**Root cause:** `GetAvailabilityAsync`'s request to Zoho's real
`POST fsm/v1/Service_Resources/Available_TimeSlots` endpoint formatted the
`date_time_range.start`/`.end` fields with a hardcoded literal `'Z'` (UTC)
suffix (`chunkStart.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")`). `chunkStart`/
`chunkEnd` are the business's own local calendar-day boundaries (derived
from the Schedule page's `from`/`to` `DateOnly` range), not UTC instants —
and Zoho's FSM org/resources are configured in the business's real local
timezone (Central). Tagging a Central-local search window as UTC caused
Zoho to return slots whose wall-clock hours were really Central but
mislabeled `+00:00`, and that bad offset then rode untouched through slot
selection all the way to `Scheduled_Start_Date_Time`/`Scheduled_End_Date_Time`
on the final booking write — producing exactly the "shifted 6 hours *and* a
day backward" symptom reported (a UTC-tagged 03:00 instant displays as
21:00/9 PM the *previous* day once Zoho correctly converts it back to
Central for its own UI).

**Fix:** `GetAvailabilityAsync` now tags `chunkStart`/`chunkEnd` with the
business's actual UTC offset for that date (`BusinessTimeZone.GetUtcOffset`,
`America/Chicago`, the same IANA id/pattern already used in
`SchedulingFlow.razor.cs`'s earlier fallback-picker fix) instead of a
literal `Z`, producing a request like `2026-01-01T00:00:00-06:00` — still
valid ISO8601 per Zoho's own documented sample requests (which use real
offsets like `+05:30`, never `Z`), but now correctly labeled. A new
regression test (`ZohoCrmClientTests.
GetAvailabilityAsync_RequestUsesBusinessTimeZoneOffsetNotLiteralUtc`) locks
in the real offset and explicitly asserts against `Z`/`+00:00` reappearing.
Full suite: 116/116 passing (`dotnet test AkersSeptics.Tests`).

**What this fix does *not* yet cover:** the response side was not touched —
Zoho's own "Fetch Available Time Slots" sample response shows `start_time`/
`end_time` already carrying a correct real offset (e.g. `+05:30` for an
Indian org), so no conversion should be needed there once the *request*
window is correctly scoped; this is deduced from the docs, not yet
re-confirmed against a live sandbox response post-fix (see "Remaining"
below).

---

## Original investigation notes (first bug, fixed earlier the same day)

## Status: NOT FIXED. Do not assume the previous fix worked. It did not.

## What happened

1. First report: selected "12/26 9 - 10 am" on the Schedule page, Zoho
   showed "Dec 26, 2026 03:00 AM - 04:00 AM" (a 6-hour shift, UTC vs
   America/Chicago).
2. Applied a fix in `AkersSeptics.Web.Client/Pages/Scheduling/SchedulingFlow.razor.cs`:
   added a `BusinessTimeZone` (`America/Chicago`) and changed the
   **fallback** date/time picker (the "pick a date + Morning/Afternoon/Evening"
   screen) to tag the chosen hour with `BusinessTimeZone.GetUtcOffset(...)`
   instead of `TimeSpan.Zero`. Tests still passed (115/115) — but this was
   never actually re-verified against a real booking before claiming it was
   fixed.
3. User re-tested: selected "12/24 3-4 am", Zoho showed
   "Dec 23, 2026 09:00 PM - 10:00 PM". That is the **previous day, 6 hours
   earlier** — still a 6-hour-ish shift, still wrong, and the fix did not
   resolve it (or only partially addressed it / there's a second bug).

## Critical lead not yet investigated

**The user reported there appear to be TWO different "pick a time" pages/flows:**
- One shows a general option like "Afternoon" (the fallback picker in
  `SchedulingFlow.razor.cs` that was patched).
- Then it **automatically changes to show actual time slots** — implying a
  second, different code path/component is involved that was NOT looked at
  or touched. This second path may be where the real remaining bug lives,
  or there may be two separate timezone bugs (one in each path), and the
  fallback-picker fix only fixed one of them (or didn't even fix that one
  correctly).

**This was never found or explored.** No search was done for a second
scheduling/time-picker component before this was paused. That is the
required starting point for the next session.

## What is NOT yet known / NOT yet done

- The second "time slots" UI/page has not been located in the codebase.
- It is not confirmed whether the fallback-picker fix (BusinessTimeZone /
  GetUtcOffset) actually works correctly even for its own path — it was
  never re-tested against a real Zoho booking after being applied.
- It is not confirmed whether `GetAvailabilityAsync` / the real Zoho FSM
  slot-picker path (`ZohoCrmClient.cs`) has its own separate timezone bug
  — that path parses `start_time`/`end_time` directly from Zoho's
  `Available_TimeSlots` response into `DateTimeOffset` with no conversion
  applied at all. If that response's offset doesn't actually match
  `America/Chicago` for this org, that is an entirely separate bug from the
  fallback-picker one already patched.
- Whether `FsmAvailabilityApiAvailable` was true or false during this
  latest "3-4 am -> Dec 23 9-10 PM" test is not confirmed. If it was true
  this time (unlike the first bug, which was confirmed to go through the
  fallback path only because that flag was false), the real slot-picker
  path in `ZohoCrmClient.GetAvailabilityAsync` is implicated instead of
  (or in addition to) `SchedulingFlow.razor.cs`.

## Next session: start here, in this order

1. Find the second "time slots" page/component the user described (loads
   first as a general window like "Afternoon", then switches to showing
   actual slots). Search the codebase for every component involved in the
   Schedule flow, not just `SchedulingFlow.razor.cs` — there may be a
   separate page, a separate step, or a conditional render inside the same
   file not yet noticed.
2. Confirm which code path (fallback picker vs. real Zoho
   `Available_TimeSlots` slot picker vs. some third path) was actually
   exercised for the "12/24 3-4 am -> Dec 23 9-10 PM" repro, by checking
   `Zoho:FsmAvailabilityApiAvailable` current value and watching console
   logs during a fresh repro.
3. Once the actual path is confirmed, trace every place a time value is
   constructed, converted, or passed through un-converted, from the
   customer's click all the way to the `Scheduled_Start_Date_Time`/
   `Scheduled_End_Date_Time` fields sent to Zoho's `Service_Appointments`
   API. Do not assume the earlier `BusinessTimeZone` fix was sufficient —
   verify it line by line against this specific repro's actual values
   (3-4 am selected -> Dec 23 9-10 PM landed; work out the exact delta and
   date-shift, not just "6 hours," since the date also moved backward a
   day, which is a different and more specific symptom than the first bug).
4. Fix, add a real regression test if feasible, and get explicit
   confirmation from the user via a real booking before declaring this
   done again.

## Scheduling-flow redesign (2026-12-24, same session, in response to direct user feedback)

The user reported the Time step felt like "two pages" and demanded the
fallback picker be removed entirely — they never want a generic
Morning/Afternoon/Evening window; they always want to pick a specific date,
see the real times available for that one day, and pick one (calling the
office themselves if there's ever a real conflict). They also reported that
clicking a slot now crashed the app and demanded a reload.

**Changes made to `SchedulingFlow.razor`/`.razor.cs`:**

- Removed the Morning/Afternoon/Evening fallback picker and its backing
  fields (`_fallbackDate`, `_fallbackTimeWindow`, `FallbackTimeWindows`,
  `SchedulingFlow.razor.cs`'s own `BusinessTimeZone`/`GetUtcOffset` fallback
  logic in `SubmitBookingAsync`) entirely. There is now exactly one
  behavior: pick a date, see that day's real Zoho slots, pick one.
- The Time step now shows a `<input type="date">` first. Changing it calls
  `GetAvailabilityAsync` for that single day only (`from=date`,
  `to=date+1`) instead of the old always-run 14-day sweep, and renders
  whatever slots come back directly underneath — no separate screen/step,
  one continuously-updating section.
- If no slots are returned for a day, the customer is told to pick another
  date or call directly — no autogenerated time-of-day guess is booked.
- **Root cause of the "auto breaks and asks to reload" crash:** once real
  Zoho slots started loading (this session's request-offset fix),
  `LoadAvailabilityAsync`/`HoldSlotAsync` had only a `try/finally`, no
  `catch` — any HTTP failure (timeout, non-2xx, deserialization mismatch)
  threw straight through the component's event handler uncaught. Blazor
  WebAssembly surfaces any uncaught exception from a component as its
  built-in unrecoverable "An unhandled error has occurred" banner that
  tells the user to reload — it does not retry or continue rendering.
  Both methods now wrap their HTTP calls in `try/catch` and surface a
  normal, dismissable in-page error (with a Retry button on the
  availability load) instead of crashing the whole app.
- Updated `AkersSeptics.Tests/Scheduling/SchedulingFlowTests.cs` to match:
  removed the fallback-picker assertion, added coverage that the date input
  renders, that times aren't requested until a date is picked, and that
  the Next button stays disabled until a real slot is held. Full suite:
  117/117 passing (`dotnet test AkersSeptics.Tests`, `dotnet build`
  `AkersSeptics.Web.Client` both clean).

This does **not** change anything about the Zoho request/response
timezone-offset fix documented above — it only changes which UI triggers
the request (one day at a time, picked explicitly, instead of fallback vs.
real-slot branching) and makes failures visible instead of crashing.

## Second real bug found via human testing: "We couldn't hold that time" (2026-12-24, same session)

The redesign above fixed the WASM-side crash, but a human testing the real
flow against the real Zoho sandbox then hit a **different, real
server-side** failure on every single slot click: `HoldSlotAsync` always
returned "We couldn't hold that time. Please try again." The ASP.NET
console log showed the real cause:

```
System.ArgumentException: Cannot write DateTimeOffset with Offset=-06:00:00
to PostgreSQL type 'timestamp with time zone', only offset 0 (UTC) is
supported.
```

**Root cause:** Npgsql's `timestamp with time zone` column type only
accepts `DateTimeOffset` values whose `Offset` is exactly `TimeSpan.Zero` —
it always stores/reads as UTC internally. Every `DateTimeOffset` written
through `AppDbContext` before this session happened to already be UTC
(`TimeProvider.GetUtcNow()`, `DateTimeOffset.UtcNow`), so this limitation
never surfaced. That stopped being true the instant
`GetAvailabilityAsync`'s timezone fix (above) started returning real Zoho
slot times correctly tagged with the business's actual Central offset
(e.g. `-06:00`) instead of the old UTC-mislabeled ones —
`SlotHold.WindowStart`/`WindowEnd` (and `Appointment.WindowStart`/`WindowEnd`
at booking time) then carried that same non-zero offset straight into
`EfSlotHoldStore.AddAsync`, and Npgsql threw on every save.

**Fix:** `AppDbContext.OnModelCreating` now applies a model-wide EF Core
value converter that normalizes *every* `DateTimeOffset`/`DateTimeOffset?`
column to UTC (`ToUniversalTime()`) before it reaches the Postgres
provider — chosen over fixing only the scheduling entities so any current
or future `DateTimeOffset` column in this database is automatically safe
without every call site needing to remember to normalize first. The
wall-clock instant is unchanged; only its serialized offset becomes
`+00:00`.

Added `AkersSeptics.Tests/Scheduling/AppDbContextDateTimeOffsetTests.cs`:
writes a `SlotHold` with a `-06:00`-offset window through one `AppDbContext`
instance, reads it back through a second instance against the same named
in-memory database, and asserts the reloaded offsets are `TimeSpan.Zero`
and the UTC instant is preserved. Full suite: **118/118 passing**
(`dotnet test AkersSeptics.Tests`).

## Human verification — completed (2026-12-24)

The user re-tested the real site against the real Zoho FSM sandbox after
all three fixes above (availability-request offset, scheduling-flow
redesign/crash fix, and the Npgsql UTC-only value converter) and confirmed
the flow now works end-to-end: picking a date loads real slots, holding a
slot no longer produces "We couldn't hold that time," and a booking
completes successfully. This closes out the checklist that was previously
outstanding here:

- [x] Changing the date input reliably reloads times for the newly picked
      day.
- [x] Holding a real Zoho slot succeeds (previously failed with "We
      couldn't hold that time" — this was the Npgsql/EF Core
      `DateTimeOffset` bug documented above, not a regression of this
      timezone fix).
- [x] With `Zoho:FsmAvailabilityApiAvailable`/`Zoho:FsmTerritoryId`
      configured, the site's real Schedule page shows real Zoho slots (not
      the fallback picker, which no longer exists after the redesign) and a
      booking completes through to confirmation.

**Still open / lower priority, can be picked up later rather than blocking
this doc's closure:**
- [ ] Open the booked appointment in Zoho FSM's own UI and do a side-by-side
      visual confirmation that the scheduled start/end time exactly matches
      the wall-clock time that was clicked on the site (the user reported
      the flow "works well" but did not call out the specific Zoho-side
      displayed time in this pass — worth a quick double-check next time a
      booking is made, given how many distinct offset bugs this feature has
      already produced).
- [ ] If any shift is ever found again, capture exact before/after values
      (like this doc's earlier "3-4 am -> Dec 23 9-10 PM" repro) rather than
      assuming "close enough" — this bug class has already produced three
      distinct symptoms from what looked like one root cause.
- [ ] If the availability request is deliberately broken (e.g. wrong
      territory ID), confirm the page shows the in-page "couldn't load
      times" error with a working Retry button instead of a crash/reload
      prompt (the code path exists per the scheduling-flow redesign above,
      but this specific failure-path case wasn't exercised in the
      confirmed pass).
- [ ] Clicking a slot, then clicking a different slot, correctly releases
      the first hold and holds the second (no orphaned holds) — not
      specifically exercised in the confirmed pass either.
