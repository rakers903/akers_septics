# Septic Service Website: Project Outline and Site Design

_Blazor, mobile-first, Zoho CRM/FSM/Books. Modeled on the conversion structure of cardinalplumbingva.com, rebuilt for a septic maintenance company._

## 1. Project Summary (paste this to other AI tools)

I am building a marketing and conversion website for a residential **septic maintenance company** for aerobic septic systems only: We do repairs and maintenance service contracts only. It is modeled on cardinalplumbingva.com, a call-first home service site with deep service pages, location pages, offers, reviews, a maintenance plan, an instant estimator, and online scheduling.

**Hard requirements**

- Built with **Blazor** (.NET, C#). No separate JavaScript SPA framework.
- **Mobile first.** Most visitors are homeowners on a phone.
- **Zoho** (CRM for customers/leads, FSM add-on for jobs/scheduling, Books for invoices/payments) is the system of record.
- **Two-way texting** between customers and the office, logged to the customer record.
- **Automatic Response** through text to customer when they schedule or text us first.
- **Online scheduling** of repairs, diagnosing issues, or meetings about purchasing a maintenance service contracts.
- **Price estimator** that returns a **range** (the real price depends on what the technician finds) and explains **why the price could land at the high end**.
- **Online payments for service contracts only** (fixed price). Repair work is never paid up front through the site, because those prices are not fixed.

**What I want from AI help:** architecture review, Blazor component design, the Zoho integration layer, the estimator rules engine, SMS compliance, and code for individual features.

**Key unknown to verify first:** which Zoho features (CRM, FSM add-on, Books) have a public API, webhooks, embeddable widgets, texting, and payment processing (Section 9). The architecture isolates Zoho behind interfaces so the answer does not force a rewrite or if I want to switch away from Zoho.

## 2. Goals and Success Metrics

- Turn phone-first visitors into booked jobs: tap-to-call, schedule online, or text.
- Capture not-ready visitors through the estimator, then follow up by text.
- Sell maintenance service contracts online with no phone call.
- Rank locally for septic + city searches (for example, septic pumping in \[City\]).

| Metric                                        | Target (initial)             |
| --------------------------------------------- | ---------------------------- |
| Mobile Largest Contentful Paint               | under 2.5 s on 4G            |
| Booking completion rate                       | over 35%                     |
| Estimator completion rate                     | over 50%                     |
| Estimator to lead or booking                  | over 20%                     |
| Median first reply to a text (business hours) | under 5 min                  |
| Customers on a reminder schedule              | over 60% of pumped customers |

## 3. Tech Stack

| Layer           | Choice                                                                                                                                    | Reason                                                                                                           |
| --------------- | ----------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| Framework       | Blazor Web App on current .NET LTS                                                                                                        | One language, SSR for SEO, interactivity where needed                                                            |
| Rendering       | **Static SSR with streaming** for marketing pages; **interactive islands** (Auto or WebAssembly) for estimator, scheduler, chat, checkout | Crawlable and fast; rural mobile connections are often weak, so avoid holding a server circuit for every visitor |
| Realtime        | ASP.NET Core SignalR                                                                                                                      | Live text threads and slot holds                                                                                 |
| Styling         | CSS variables with per-component isolation files                                                                                          | Small payload, mobile-first media queries                                                                        |
| Data            | PostgreSQL or SQL Server via EF Core                                                                                                      | Estimator rules, content, message log, plan catalog                                                              |
| Background work | Hangfire or hosted services, optional Redis                                                                                               | Outbox retries, webhooks, reminder scheduling                                                                    |
| SMS             | Zoho has no comparable texting/SMS product, so Twilio (or similar) synced into Zoho                                                       | See Open Questions                                                                                               |
| Payments        | Zoho Books payments if available; otherwise Stripe                                                                                        | Plan purchases only                                                                                              |
| Hosting         | Azure App Service or a container host, with a CDN                                                                                         | Edge-served assets                                                                                               |
| Observability   | OpenTelemetry or Application Insights, plus Sentry                                                                                        | Track integration failures separately                                                                            |

### Architecture

```
[Mobile browser]
   |  SSR pages + interactive islands + SignalR
[Blazor Web App]
   |-- Public UI (pages, estimator, scheduler, chat, checkout)
   |-- Application services (Estimator, Scheduling, Messaging,
   |                         Plans, Reminders)
   |-- Integration layer (interfaces + adapters)
   |      ICrmClient       -> ZohoCrmClient (CRM/FSM)
   |      ISmsProvider     -> TwilioSms
   |      IPaymentProvider -> ZohoBooksPayments | StripePayments
   |-- Webhook endpoints (inbound SMS, payments, Zoho events)
   |-- Database (config, message log, idempotency, outbox, audit)
   |-- Background jobs (outbox retries, sync, reminders)
[Zoho CRM/FSM/Books]  [SMS provider]  [Payment processor]
```

**Principles**

1. **Zoho behind an interface.** The UI never calls Zoho directly. If an API gap appears, swap the adapter for webhooks, an automation platform, or a manual-review queue.
2. **The website is not the source of truth** for customers or jobs. It keeps estimator rules, content, the message log, idempotency keys, and an outbox of pending CRM writes.
3. **Outbox pattern.** Every Zoho write is queued and retried, so an outage never loses a booking or lead.
4. **Secrets stay server-side.** No API keys, SMS credentials, or payment secrets reach the browser.
5. **Idempotent webhooks.** Store event IDs and ignore duplicates.

```
Site.sln
  Site.Web            Blazor Web App (server, pages, SSR)
  Site.Web.Client     Interactive components (WebAssembly)
  Site.Core           Domain models, estimator engine, interfaces
  Site.Integrations   Zoho, SMS, payment adapters
  Site.Data           EF Core context, migrations
  Site.Jobs           Outbox, sync, reminder workers
  Site.Tests          Unit tests (estimator rules!) + integration tests
```

## 4. Site Map (structure follows the reference site)

- **Home**
- **Septic Pumping**: routine pumping, emergency pumping, tank locating, riser and lid installation, effluent filter cleaning
- **Septic Inspections**: routine, real estate (transfer), camera inspection, dye and flow tests
- **Maintenance Plans** (purchasable online)
- **Repairs**: pumps and alarms, broken spray heads, broken aerator, broken float switch, cracked pipes
- **Resources**: how a septic system works, signs your tank is full, how often to pump, what not to flush, seasonal tips
- **Estimator** and **Schedule**
- **Pricing and Financing**, **Offers**
- **Service Areas** (one page per county or city)
- **About**: reviews, careers; **Contact**
- **Account** (phase 2): view system record, texts, appointments, and plans via a magic link

Every service page uses one template: hero, signs you need this, mini estimator for this service, what affects price, reviews, FAQ, local-area block.

Every page has a call now, text now, schedule now stickied.

## 5. Design System

**Voice:** calm, plain, no embarrassment. Septic problems are stressful and a little awkward, so say what happens next and what it costs.

| Token       | Use                               | Example              |
| ----------- | --------------------------------- | -------------------- |
| `--brand`   | Primary buttons, accents          | Deep green `#1E6B4F` |
| `--ink`     | Text, headers                     | Charcoal `#1F2328`   |
| `--surface` | Cards                             | White `#FFFFFF`      |
| `--wash`    | Section backgrounds               | Warm sand `#F4F1EA`  |
| `--alert`   | Emergency, high-end price factors | Amber `#9A5B00`      |

All text and buttons meet WCAG AA contrast; dark mode via CSS variables. One humanist sans-serif; 18 px body on mobile; tap targets at least 48 px.

**Mobile-first rules**

- Design at 360 px first; enhance at 640, 1024, and 1280 px.
- **Sticky bottom bar on mobile: Call | Text | Schedule.** The most important element on the site.
- One question per screen in the estimator and scheduler; correct `inputmode` and `autocomplete`.
- Phone numbers are `tel:` links; addresses open maps.
- Light pages with small images, since many customers are rural.

## 6. Page Designs

### Home

1. **Header**: logo, tap-to-call, Schedule Online; hamburger menu with service groups.
2. **Hero**: "Septic pumping, inspections, and repair, with a price range before we arrive." Three buttons: **Get an Instant Estimate**, **Schedule Online**, **Buy a Maintenance Plan**.
3. **Emergency block**: sewage backup or overflow, 24/7 call and text.
4. **Signs you need service**: slow drains, gurgling, odors, soggy or very green patches over the field, alarm sounding. Each links to the right service.
5. **"When should you pump?" tool**: household size and tank size give a suggested interval and a reminder signup.
6. **Why choose us**: satisfaction guarantee, certified technicians, straightforward pricing.
7. **Maintenance plans**: short cards with a fixed price and Buy button.
8. **Reviews, offers, quick contact form** (with texting consent), **local copy** with service-plus-city links.
9. **Footer**: hours, license numbers, service counties, privacy, terms, text-message terms.

### Estimator (the differentiator)

**Flow (one question per screen, back always works)**

1. What do you need? (pumping, inspection, filter or lid work, repair, other)
2. About your system: tank size (with "I don't know" and a help photo), system type, how many bedrooms or people
3. Access: are the lids visible, how far is the tank from where a truck can park, any gates or slopes
4. History: last pumped (under 3 years, 3 to 5, over 5, unknown), any backups or alarms
5. ZIP code (checks service area), optional photo upload
6. **Result screen** and optional "Text me this estimate" or "Book a visit"

**Result screen**

- Big range, a range bar, and a marker for the most common outcome.
- "Final price is confirmed by a technician on site. You approve before any work starts."
- **"What could push your price toward the high end"**: only the factors the customer's answers triggered, each with a short reason and a dollar effect.
- **"What could keep it near the low end"**: the favorable answers.
- Buttons: **Book this visit**, **Text me this estimate**, **Call us**.

**Illustrative pumping modifiers (replace with your real numbers)**

| Factor the customer reports             | High-end effect | Customer-facing reason             |
| --------------------------------------- | --------------- | ---------------------------------- |
| Tank larger than 1,000 gal              | up to +$150     | More volume to pump and haul       |
| Lid buried or no riser                  | +$150 to +$350  | We must dig to expose the lid      |
| Tank more than 100 ft from truck access | up to +$100     | Longer hose run and setup time     |
| Not pumped in over 5 years, or unknown  | up to +$125     | Heavy solids take longer to remove |
| Second tank or two compartments         | +$150 to +$250  | Each section is pumped and checked |
| Effluent filter needs cleaning          | up to +$50      | Added service while we are there   |
| Backup in progress or after-hours       | up to +$200     | Priority dispatch and extra labor  |
| Tank location unknown                   | +$100 to +$250  | Locating the tank takes time       |

**Engine rules**

- Each service has a base range and modifiers; each modifier has a trigger, a low and high effect, and a reason string. Data lives in the database so the owner can edit it without a deploy.
- The range never collapses to one number: enforce a minimum spread, and widen it when answers are "I don't know", saying why.
- Every number shown traces to a rule ID, stored with the lead for the office to see.
- **Diagnostic-only services** (drain field problems, repeated backups, new systems, cracked tanks) show a visit price and an explanation instead of a range.
- Unit-test every service's rules.
- Save the estimate (answers, range, factors) to Zoho CRM when the customer shares contact info.

### Online Scheduling

1. Service type and a short description (an emergency toggle shows the call-us path).
2. Address with autocomplete; confirms the service area.
3. Access questions reused from the estimator (lid location, gate code, pets, parking). These are optional. Scheduling can occur without them.
4. Date and time-window picker showing real availability from Zoho FSM (windows, such as 8 to 10 am).
5. Contact info and texting consent (required); confirmation screen, confirmation text, and .ics download.

**Behavior**

- Slot holds for about 10 minutes via SignalR to prevent double booking.
- If Zoho is unreachable, accept the request, queue it, and say "We received your request and will confirm by text shortly."
- Reschedule and cancel links in the confirmation text; day-before and on-the-way reminders.

### Two-Way Texting

- **Customer side:** the "Text us" button opens the native SMS app to the business number. On desktop, a chat widget collects name and phone (with consent) and continues by SMS.
- **Office side:** texts appear in Zoho CRM on the customer record. If Zoho has no usable inbox, build a staff-only Inbox in Blazor (live updates via SignalR, assign and resolve, canned replies, system-record sidebar).
- **Automations:** after-hours auto-reply with emergency instructions, appointment reminders, and pump-due reminders.
- Estimator and scheduler events post into the same thread so staff have context.

**Compliance (non-negotiable)**

- Express written consent checkbox on every form that leads to texting, with program name, frequency, "msg and data rates may apply", and STOP/HELP language.
- Honor STOP immediately across systems; store consent records with timestamp and source.
- Register for A2P 10DLC (or verify a toll-free number) before launch.
- Reminder texts follow quiet hours.

### Service Plans and Online Payment

Only fixed-price plans are sold online. Pumping, repairs, and installs are invoiced in Zoho Books after the work is approved.

| Plan (examples, set your own)   | Includes                                                                                     | Pricing      |
| ------------------------------- | -------------------------------------------------------------------------------------------- | ------------ |
| Aerobic System Maintenance Plan | Scheduled inspections per year, sprayer and alarm checks, reports for the county if required | Fixed annual |

- Aerobic systems often require a maintenance contract by regulation in some places. Confirm the rules for your service area before marketing this plan.
- Checkout: plan, customer and service address, payment method, agreement checkbox with linked terms, confirmation.
- On success: create or update the customer and recurring contract in Zoho, schedule the first visit, and send a receipt and welcome text.
- A PCI-compliant hosted flow handles cards; the site never stores card numbers. The payment endpoint accepts only catalog plan IDs and ignores any client-supplied price.

### System Record and Reminders

Every estimate, booking, or plan purchase builds the customer's **system record**, stored in Zoho CRM (custom fields or notes) and mirrored on the site for the account page.

- Fields: tank size, system type (conventional, aerobic, mound, other), number of tanks, lid locations, riser status, last pumped, last inspected, bedrooms or occupants, access notes, gate code, photos.
- **Reminder engine:** a background job schedules a text and email before the due date (for example, 30 days out and again at due), with a one-tap booking link. STOP stops all texts.

## 7. Data Model (website database, simplified)

| Table                                 | Key fields                                                                    |
| ------------------------------------- | ----------------------------------------------------------------------------- |
| `Services`                            | id, slug, category, name, copy, estimateMode (range or diagnostic)            |
| `EstimateRules` / `EstimateModifiers` | serviceId, baseLow, baseHigh; condition, lowDelta, highDelta, reason, version |
| `Estimates`                           | id, serviceId, answersJson, low, high, appliedModifierIds, leadId             |
| `Leads`                               | id, name, phone, email, source, zohoId, consentId                             |
| `SystemRecords`                       | id, customerId, tankGallons, systemType, lastPumped, accessNotes, photosJson  |
| `Consents`                            | id, phone, text, source, timestamp, ip, revokedAt                             |
| `Appointments`                        | id, zohoJobId, windowStart, windowEnd, status, holdExpiresAt                  |
| `Messages`                            | id, threadId, direction, body, providerId, status, createdAt                  |
| `Plans` / `Orders`                    | plan catalog and price tier; order, paymentRef, status                        |
| `Reminders`                           | id, systemRecordId, dueDate, sentAt, channel                                  |
| `Outbox` / `WebhookEvents`            | pending CRM writes; processed external event IDs                              |

## 8. Delivery Plan

| Phase                             | Scope                                                                                        | Outcome                           |
| --------------------------------- | -------------------------------------------------------------------------------------------- | --------------------------------- |
| 0. Discovery (1 week)             | Answer Section 9, spike the Zoho API, choose SMS and payment providers                       | Decisions recorded                |
| 1. Foundation (2 weeks)           | Solution skeleton, design system, home page, service template, sticky action bar, SEO basics | Fast mobile static site           |
| 2. Lead capture (1 to 2 weeks)    | Forms, consent capture, outbox, Zoho lead creation                                           | Leads land in Zoho                |
| 3. Scheduling (2 weeks)           | Availability, holds, booking flow, real estate path, reminders                               | Online booking live               |
| 4. Estimator (2 to 3 weeks)       | Rules engine, admin editing, result screen with high-end reasons, tests                      | Range estimates with explanations |
| 5. Texting (2 weeks)              | Inbound and outbound SMS, thread log, compliance, staff inbox if needed                      | Two-way texting                   |
| 6. Plans and payments (2 weeks)   | Plan catalog, checkout, Zoho contracts, receipts                                             | Plans sold online                 |
| 7. Reminders and launch (2 weeks) | System record, reminder engine, accessibility audit, load test, monitoring                   | Go-live                           |
| 8. After launch                   | Customer portal, realtor portal, review requests, financing                                  | Iterate with data                 |

## 9. Open Questions (answer these first)

1. **Zoho API:** Is there a documented public API? Which objects can be read and written (customers, jobs, estimates, invoices, availability, custom fields) across Zoho CRM, Zoho FSM, and Zoho Books? Are there webhooks? What is the fallback if not?
2. **Availability:** Can real technician availability be read via Zoho FSM, or does the site request a window that the office confirms?
3. **Texting:** Zoho has no comparable texting/SMS product, so the site uses its own provider (Twilio) and syncs threads into Zoho CRM.
4. **Payments:** Does Zoho Books process recurring payments through an API or hosted link, or does Stripe handle plans with Zoho records created afterward?
5. **Pricing data:** Who owns the estimator numbers, and how are they checked against real invoices?
6. **Service area and regulations:** Which counties and ZIP codes, and what do local health departments require for pumping reports, inspections, and aerobic contracts?
7. **Brand assets:** Logo, photos, license numbers, review source, financing partner.

## 10. Non-Functional Requirements

- **Performance:** under 200 KB of critical JavaScript and CSS on marketing pages; WebAssembly bundles load only on estimator, scheduler, and checkout routes.
- **SEO:** server-rendered HTML, one H1 per page, structured data (`LocalBusiness`, `Service`, `FAQPage`), XML sitemap, canonical URLs, unique city plus service pages.
- **Accessibility:** WCAG 2.2 AA, keyboard use, visible focus, labeled inputs, announced step changes.
- **Security:** HTTPS, HSTS, CSP, antiforgery, rate limiting and bot protection on forms and SMS-triggering endpoints, server-side validation, no card data stored, secrets in a vault.
- **Privacy:** privacy policy, consent logs, retention rules, delete-on-request process, careful handling of home address and photo data.
- **Reliability:** outbox retries with backoff, alerts when the outbox grows, graceful degradation when Zoho or the SMS provider is down.
- **Testing:** unit tests on estimator rules and consent logic; bUnit component tests; Playwright flows on a mobile viewport.

## 11. Risks

| Risk                                       | Mitigation                                                                       |
| ------------------------------------------ | -------------------------------------------------------------------------------- |
| Zoho API is limited                        | Discovery spike first; adapter pattern; outbox plus manual-review fallback       |
| Estimates feel wrong or hurt trust         | Owner-editable rules, stored rule IDs, monthly comparison with final invoices    |
| Fixed-price plans lose money on hard sites | Clear exclusions in plan terms; tiers by tank size; riser upgrade offer          |
| Texting compliance violation               | Consent logs, STOP handling, 10DLC registration before launch                    |
| Blazor payload slow on weak rural networks | SSR for content, interactive islands only where needed, performance budget in CI |
| Double-booked slots                        | Server-side holds and a final availability check at confirmation                 |

## 12. What the Reference Site Does

cardinalplumbingva.com is a WordPress site with a call-first header, a prominent Schedule Online button, a mega-menu by trade, an instant estimate tool and online shop in a separate embedded app, an offers coupon form, a monthly maintenance membership, city pages, 24/7 emergency messaging, reviews, and license and location details in the footer. This design keeps that conversion structure, swaps the trades for septic services, replaces the stack with Blazor, and adds range-based estimates with explanations, two-way texting, and a system record with pump reminders.
