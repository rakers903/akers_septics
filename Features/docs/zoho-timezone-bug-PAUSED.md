# RESOLVED — Zoho Scheduling Timezone Bug (2026-12-24)

## Status: Root cause #2 found and fixed via Zoho's own published API docs
## (not trial-and-error). Still needs a human to re-verify with a real
## booking against the live sandbox before fully closing this out — see
## "Remaining" at the bottom.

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

## Remaining — requires a human with browser + Zoho sandbox access

Steps 1–4 above (locating the real second path, root-causing it against
Zoho's own published API docs, fixing `GetAvailabilityAsync`, and adding a
regression test) are done and `dotnet test` confirms 116/116 passing — but
per this project's standing rule, a passing test suite alone does not
satisfy "fixed." The explicit confirmation from a real booking the user
asked for in step 4 has **not** happened yet:

- [ ] With `Zoho:FsmAvailabilityApiAvailable` and `Zoho:FsmTerritoryId` set
      to real sandbox values, open the site's real Schedule page, advance to
      the time picker, and confirm it shows real Zoho slots (not the
      fallback picker).
- [ ] Pick a specific, known slot (note the exact wall-clock time shown on
      the site) and complete a real booking through to confirmation.
- [ ] Open that same appointment in Zoho FSM's own UI and confirm its
      scheduled start/end time matches the wall-clock time that was clicked
      on the site, with no 6-hour/1-day shift in either direction.
- [ ] If any shift remains, capture the exact before/after values (like this
      doc's "3-4 am -> Dec 23 9-10 PM" repro) rather than assuming "close
      enough" — this bug class has already produced two distinct symptoms
      from what looked like one root cause, so treat any remaining
      discrepancy as a new, unconfirmed bug until proven otherwise.
