# Septic Repair & Maintenance Contract Website: Revised Project Outline

_Blazor, mobile-first, Zoho CRM/FSM/Books. Modeled on the conversion structure of cardinalplumbingva.com, rebuilt for a residential aerobic septic **repair and maintenance contract** company._

> This document is the output of a PRD review ("grill-me" pass) of `project_start.md`. It corrects scope to match the actual business (repairs + maintenance contracts only — no pumping, no inspections) and tightens metrics, edge cases, and rollout risk based on that review.

## 1. Problem Statement & Target User

**Target user:** A homeowner with an aerobic septic system who either (a) notices a visible symptom — alarm sounding, sprayer not spraying, aerator making noise or not running, pump not running, a visible leak or cracked pipe — or (b) needs or wants a maintenance contract for their aerobic system (often required by county regulation).

**Problem today:** Homeowners facing a septic symptom are anxious and price-blind. They don't know whether a repair will cost $150 or $1,500, and most repair-company sites either hide pricing entirely or quote a single misleading number that doesn't survive the on-site diagnosis. Separately, homeowners who need a county-required maintenance contract have no simple way to buy one online; they call, wait, and often forget to renew.

**Current workaround:** Homeowners call several companies for a phone quote (which cannot be accurate without inspection), or wait for a truck-roll just to get a price, which lowers conversion for the business and creates friction for the customer.

**Why they'll switch:** A range estimate with a clear explanation of what could push the price toward the high end (built, diagnosed, and quoted honestly) builds enough trust to book without a free truck roll, and a self-serve online maintenance contract purchase removes the friction of a phone call for a transaction that doesn't need one.

## 2. v1 Scope (In-Scope)

**Services sold:**
- **Repairs**: broken spray heads, broken aerators, pump failures, broken float switches, alarm issues, cracked/broken pipes, and an "other / not sure" catch-all.
- **Aerobic system maintenance contracts**: fixed-price, county-compliance-oriented recurring service contract. **v1 sells this via a "request your contract" online lead form, not real online checkout/payment** — real self-serve checkout is deferred post-v1, blocked on the business's DBA/entity formation and business bank account (both required before any payment gateway can be connected/verified for Zoho Books). See Section 3 and `Features/docs/zoho-credential-retrofit-roadmap.md` Step 4.

**Core features:**
- Blazor Web App (SSR + interactive islands), mobile-first, per the original tech stack and architecture (Section 3 of the original PRD, unchanged).
- Zoho (CRM/FSM/Books) behind an interface (`ICrmClient`, `ISmsProvider`, `IPaymentProvider`) with an outbox pattern for reliability.
- **Range-based repair estimator**: one question per screen; each repair type has a base low–high range plus modifiers (trigger, low/high delta, customer-facing reason), all DB-editable. The estimator **does not** check contract/customer status — repairs are always billed separately from contract status, so the estimator works standalone and does not depend on a live Zoho lookup to render a price.
- **Online scheduling** for repair diagnostics/visits and for maintenance-contract sales meetings, with Zoho FSM-backed availability and a SignalR-based slot hold to prevent double-booking.
- **Two-way texting**, logged to the customer record, with an after-hours auto-reply and appointment/contract-renewal reminders.
- **Maintenance contract request flow (v1)**: fixed-price plan catalog, customer/service-address capture, agreement checkbox with linked terms, and a lead submitted to Zoho CRM for office follow-up — same proven outbox pipeline as the Contact form. **Real checkout (PCI-compliant hosted payment flow, catalog-ID-only pricing, server ignoring any client-supplied price) is deferred post-v1**, pending business entity/bank account formation; the plan catalog and UI are still built now so the swap to real payment later is additive, not a rebuild.
- **System record** per property (system type, tank/aerator details, access notes, contract status, repair history) mirrored from Zoho CRM.
- Site map: Home, Repairs (per-type pages), Maintenance Plans, Estimator/Schedule, Pricing & Financing, Offers, Service Areas (top 3–5 highest-intent counties/cities), About, Contact.

## 3. Explicit Non-Goals (Cut During Review)

- **No pumping services of any kind** (routine, emergency, tank locating, riser/lid installation, effluent filter cleaning) — this company does not do pumping. All pumping-specific estimator modifiers, pages, and SEO targets from the original draft are removed, not deferred.
- **No inspection services of any kind** (routine, real-estate transfer, camera, dye/flow tests) — removed, not deferred.
- **No desktop chat widget** in v1 — `tel:`/SMS deep links only; revisit after Zoho's native inbox is proven insufficient.
- **No customer/account portal** in v1 (confirmed from original PRD, unchanged) — Phase 8 candidate.
- **No long-tail city/county pages** in v1 — ship only the top 3–5 highest-intent service areas; the rest is a post-launch SEO backlog item.
- **No contract-aware pricing logic in the estimator** — repairs are billed the same whether or not the customer has an active maintenance contract, so the estimator never needs to query contract status.
- **No real online payment/checkout in v1** (added after initial PRD review) — deferred, not cancelled. Blocked on the business's DBA/entity formation and a business bank account, both required before any payment gateway can be connected/verified against Zoho Books. v1 replaces self-serve checkout with a "request your contract" lead form reusing the existing Contact-form → Zoho CRM pipeline; revisit once the business entity/bank account exist.

## 4. Success Metric & Guardrail Metrics

**Primary metric:** Booking completion rate (visitors who start the estimator or scheduler and complete a booking) — target **over 35%**.

**Guardrail metrics:**
| Guardrail | Target | Why |
| --- | --- | --- |
| Median first reply to a text (business hours) | under 5 min | Protects responsiveness that the estimator's trust pitch depends on |
| Zoho outbox sync failure rate | under 1%, with alerting on backlog growth | Protects against silently losing leads, bookings, or contract orders |
| SMS opt-out / STOP rate | monitored, no fixed target but trended | Early signal of over-texting or a consent bug |
| Mobile Largest Contentful Paint | under 2.5 s on 4G | Carried over from original PRD — rural mobile is a weak-connection environment |
| Repair estimator completion rate | over 50% | Carried over from original PRD, now scoped to repairs |
| Active maintenance contracts on a renewal reminder schedule | over 60% of contract customers | Replaces the original "pumped customers" metric, which does not apply to this business |

## 5. Edge Cases & Operational Requirements

- **No-JS / WASM-load-failure fallback:** if the interactive estimator/scheduler island fails to load, the SSR shell must still render the sticky Call | Text | Schedule bar — never a blank page.
- **Partial integration failure:** if a maintenance contract request's Zoho lead/contact write fails, it must land in a manual-review queue with an alert — never silently lost. This is the outbox pattern applied to the highest-stakes write in the system. (Originally written for the payment-succeeds/Zoho-fails case; v1 has no real payment per Section 3's deferral, so this applies to the lead-capture write instead. Re-apply to the payment case once real checkout ships post-launch.)
- **Multi-system properties:** the system record and estimator must support more than one aerobic system/tank per address.
- **"I don't know" answers:** every estimator question must accept an "I don't know" response, which widens the range rather than forcing a guess, with a reason shown to the customer.
- **Diagnosis mismatch:** the result screen must always state that the range is not final and the technician confirms the actual price on-site before work starts, with customer approval required.
- **Staff inbox permissions:** if a custom staff inbox is built (because Zoho's native inbox is insufficient), it must support role-based access (dispatch vs. office vs. owner).
- **Zoho/SMS provider outage:** scheduling requests and repair leads are accepted, queued in the outbox, and the customer is told "We received your request and will confirm by text shortly" rather than blocked.

## 6. Rollout & GTM Plan

1. **Phase 0 (Discovery, 1 week):** Spike the Zoho API (Section 9 open questions), choose SMS/payment providers, **start A2P 10DLC registration immediately** (carrier approval can take 2–4 weeks and otherwise blocks the texting phase), and confirm whether the existing business phone number can be ported/connected to the new SMS provider without disrupting local SEO or repeat customers.
2. **Soft launch:** After Foundation + Lead Capture phases ship, run quietly for about 2 weeks with no paid traffic to confirm Zoho sync stability and estimator accuracy before marketing spend starts.
3. **Staff readiness:** Produce a short runbook for office staff covering the new texting/inbox behavior before the texting phase goes live.
4. **Estimator pricing governance:** Repair base ranges and modifiers are owner-edited in the database (no deploy required); compare estimator output to real invoices monthly to catch drift and protect trust.
5. **Full launch:** Enable marketing spend and expand service-area pages beyond the initial top 3–5 only after booking completion rate and guardrail metrics are stable for at least one full business cycle.
6. **Post-launch (Phase 8 candidates):** Customer/account portal, desktop chat widget, long-tail service-area pages, financing integration, and **real online checkout/payment for maintenance contracts** (once the business's DBA/entity and business bank account are set up, replacing v1's "request your contract" lead form with the originally-planned self-serve checkout).

---

_Delivery phases, tech stack, architecture, design system, data model, non-functional requirements, and risks are carried over unchanged from `project_start.md` except where this document overrides them (estimator model, site map, and metrics above)._
