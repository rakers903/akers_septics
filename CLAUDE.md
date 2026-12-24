## Project Summary (paste this to other AI tools)

I am building a marketing and conversion website for a residential **septic maintenance company** for aerobic septic systems only: We do repairs and maintenance service contracts only. It is modeled on cardinalplumbingva.com, a call-first home service site with deep service pages, location pages, offers, reviews, a maintenance plan, an instant estimator, and online scheduling.

**Hard requirements**

- Built with **Blazor** (.NET, C#). No separate JavaScript SPA framework.
- **Mobile first.** Most visitors are homeowners on a phone.
- **Zoho** (Zoho CRM for customers/leads, Zoho FSM for jobs/scheduling, Zoho Books for invoices/payments) is the system of record.
- **Two-way texting** between customers and the office, logged to the customer record.
- **Automatic Response** through text to customer when they schedule or text us first.
- **Online scheduling** of repairs, diagnosing issues, or meetings about purchasing a maintenance service contracts.
- **Price estimator** that returns a **range** (the real price depends on what the technician finds) and explains **why the price could land at the high end**.
- **Online payments for service contracts only** (fixed price) — **deferred post-v1**, not cancelled: blocked on the business's DBA/entity formation and business bank account, both required before any payment gateway can be verified/connected to Zoho Books (see `Features/docs/zoho-credential-retrofit-roadmap.md` Step 4). v1 ships a "request your maintenance contract" lead-capture flow instead (reuses the proven Contact-form → Zoho CRM lead pipeline); real self-serve checkout/payment resumes once the business entity + bank account exist. Repair work is never paid up front through the site, because those prices are not fixed.

**What I want from AI help:** architecture review, Blazor component design, the Zoho integration layer, the estimator rules engine, SMS compliance, and code for individual features.

**Key unknown to verify first:** which Zoho features (CRM, FSM add-on, Books) have a public API, webhooks, embeddable widgets, texting, and payment processing (Section 9). The architecture isolates Zoho behind interfaces so the answer does not force a rewrite or if I want to switch away from Zoho.

## Feature Execution & State Tracking

When a `Features/` directory exists in this repository:

1. **Always inspect `Features/TODO.md` first** before planning, coding, or answering "what's next?".
2. **Respect execution order:** Features are stored as `Features/NN-slug.md` (zero-padded, e.g., `01-auth-flow.md`, `02-billing-webhook.md`) and ordered by dependency. Never start a higher-numbered feature if an unblocked lower-numbered feature is still unchecked (`[ ]`).
3. **Read the spec before building:** Before implementing any feature, read both `<original>_revised.md` (for global product constraints and non-goals) and the target `Features/NN-slug.md` file (or `Features/NN-slug/_index.md` — see rule 5 below).
4. **Update state immediately on completion:** Once a feature is implemented and verified, mark its checkbox `[x]` in `Features/TODO.md` and update the status header inside `Features/NN-slug.md` to `Status: Done` before concluding your turn.

### Sub-feature breakdown (large features)

Every remaining feature is large enough that "do the next feature" would otherwise require touching data model, UI, integrations, and tests all in one turn. To keep each turn to one coherent slice of work, large features are broken down into folders of sub-features:

5. **Folder vs. file:** If `Features/TODO.md` points at `NN-slug/` (a folder) instead of `NN-slug.md` (a file), treat the folder as the feature:
   - Read `Features/NN-slug/_index.md` first for the full user story, complete acceptance criteria, and guardrails — this is the source of truth for scope and is never executed directly.
   - Then read `Features/NN-slug/TODO.md` for the ordered list of sub-feature files (`01-...md`, `02-...md`, ...), scoped and dependency-ordered the same way the top-level `Features/TODO.md` is.
6. **One sub-feature per turn:** When asked to "do the next feature," resolve all the way down to the single lowest-numbered unblocked, unchecked sub-feature file inside that folder — never implement the whole folder, and never implement more than one sub-feature file, in a single turn.
7. **Update state at both levels:** On completing a sub-feature, check its box in `Features/NN-slug/TODO.md` and set `Status: Done` in that sub-feature's own file. Only once every sub-feature in that folder's `TODO.md` is checked should the parent `NN-slug/` entry in `Features/TODO.md` be checked and `_index.md`'s status set to `Done`.
8. **Creating new sub-feature breakdowns:** If a new large feature is added as a single `Features/NN-slug.md` file, split it the same way before starting work: create `Features/NN-slug/_index.md` (full original content, unexecuted), `Features/NN-slug/TODO.md` (ordered sub-feature checklist), and one `Features/NN-slug/NN-sub-slug.md` file per slice (same Status/Depends On/User Story/Acceptance Criteria/Out of Scope/On Completion format as top-level feature files), then delete the original flat file and update `Features/TODO.md` to point at the folder.

## Action items before Feature 06/07 start

1. ~~Obtain real Zoho CRM/FSM/Books API documentation and credentials (OAuth client ID/secret/refresh token); replace the placeholder endpoint paths/payloads in `AkersSeptics.Integrations/Zoho/*.cs`.~~ Done for CRM (Contacts/Leads) and FSM (availability + the full Contact → Work Order → Service Appointment booking chain), confirmed via real site + real sandbox testing (`Features/docs/zoho-credential-retrofit-roadmap.md` Steps 1–2). Books (contracts/invoices/payments) is still placeholder and **deferred** (not blocking Feature 07 anymore) — the owner lacks the DBA/business bank account a real payment gateway requires; roadmap Step 4 picks back up once those exist. Feature 07 is rebuilt around a lead-capture flow for v1 instead (see that feature's `_index.md`).
2. ~~Confirm whether Zoho FSM availability is readable via API; flip `ZohoOptions.FsmAvailabilityApiAvailable` once confirmed.~~ Confirmed: with `Zoho:FsmAvailabilityApiAvailable`/`FsmTerritoryId` set to real values locally (via user-secrets, not committed — `appsettings.json`'s checked-in default stays `false` as a safe placeholder), a real booking was completed end-to-end through the site against the real sandbox on 2026-12-24 (see `zoho-timezone-bug-PAUSED.md`). Zoho has no texting/SMS product, so `ISmsProvider` stays on `TwilioSmsProvider` regardless.
3. Register for A2P 10DLC now regardless of the texting-provider decision, per the PRD's Phase 0 rollout guidance, since carrier approval can take 2–4 weeks. **In progress:** a real, funded Twilio account and real local number (`+13252210204`, SMS+MMS+Voice capable) are provisioned and wired into the app (`Features/06-two-way-texting-compliance/04-stop-compliance-10dlc.md` Implementation Notes, 2026-12-24) — confirmed live that auth/number/send all work, blocked only on carrier delivery (error 30034, unregistered 10DLC) as expected. Actual Brand/Campaign registration is intentionally deferred until the business's DBA/EIN exists (expected within about a week) so it is only registered once, as a Standard brand, instead of twice.
