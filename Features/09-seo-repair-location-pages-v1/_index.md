# 09: SEO & Repair/Location Pages (v1)

- **Status:** Todo (see `TODO.md` in this folder for sub-feature breakdown)
- **Depends On:** `08-system-record-reminders/`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As a homeowner searching "septic repair in [city]" or "aerobic maintenance contract [county]," I need to find a locally relevant, fast-loading page so I trust this company serves my area.

Build the per-repair-type service pages, the top 3–5 service-area pages, structured data, and SEO fundamentals.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [ ] Per-repair-type pages built using the shared service-page template from `01-solution-foundation-design-system.md` (spray heads, aerators, pumps, float switches, alarms, cracked pipes), each with the mini estimator embedded.
- [ ] Top 3–5 highest-intent service-area pages built (county/city), each with local copy and service-plus-city targeting.
- [ ] Server-rendered HTML with one H1 per page; structured data (`LocalBusiness`, `Service`, `FAQPage`); XML sitemap; canonical URLs.
- [ ] Mobile LCP under 2.5s verified on all new pages.
- [ ] Accessibility: WCAG 2.2 AA pass on all new pages (keyboard nav, visible focus, labeled inputs).

## Out of Scope / Guardrails

- No pumping or inspection pages/keywords — all copy and structured data target repairs and maintenance contracts only.
- Long-tail city/county pages beyond the top 3–5 are explicitly deferred to post-launch per PRD non-goals.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `09-seo-repair-location-pages-v1/` in `../TODO.md`.
