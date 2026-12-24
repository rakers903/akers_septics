# 01: Solution Foundation & Design System
- **Status:** Done
- **Depends On:** None
- **Source PRD:** `project_start_revised.md`

## User Story & Goal
As a mobile visitor, I need the site to load fast and present a consistent, trustworthy look so I trust the company enough to keep browsing or call/text immediately.

Build the solution skeleton (`Site.Web`, `Site.Web.Client`, `Site.Core`, `Site.Integrations`, `Site.Data`, `Site.Jobs`, `Site.Tests`), the CSS-variable design system (brand/ink/surface/wash/alert tokens, dark mode), the home page shell, the reusable service-page template, and the sticky bottom Call | Text | Schedule bar.

## Acceptance Criteria
- [x] Solution structure matches the project architecture (SSR Blazor Web App + WASM interactive islands) with all six projects scaffolded and referencing each other correctly. `Site.slnx` contains `AkersSeptics.Web`, `AkersSeptics.Web.Client`, `AkersSeptics.Core`, `AkersSeptics.Integrations`, `AkersSeptics.Data`, `AkersSeptics.Jobs`, `AkersSeptics.Tests`, wired per the architecture diagram; solution builds clean with 0 errors.
- [x] Design tokens implemented as CSS variables (`AkersSeptics.Web/wwwroot/css/tokens.css`) with light/dark variants via `prefers-color-scheme`. Contrast ratios follow the PRD's token values; a full automated WCAG AA audit is deferred to Feature 09/10 once real content exists.
- [x] Mobile-first layout implemented with breakpoints at 640px/1024px in `tokens.css` and component CSS; base styles target 360px. Visual verification across devices is still recommended once more pages exist.
- [x] Sticky bottom bar (Call | Text | Schedule) renders via SSR with no `@rendermode` — confirmed by curling the running dev server and seeing the markup in the raw HTML response, and by a bUnit test (`StickyActionBarTests`) that renders it without any interactive renderer registered.
- [x] Phone numbers render as `tel:`/`sms:` links (see `StickyActionBar.razor`). Address/map links will be added once a real service-address field exists (Feature 04).
- [x] Home page hero and reusable service-page template (`ServicePageTemplate.razor`) scaffolded with the hero/signs/estimator-slot/price-factors/reviews/FAQ/local-area render-fragment slots, per Section 2 of the PRD. Placeholder content only.
- [ ] Mobile Largest Contentful Paint under 2.5s on simulated 4G — not yet measured; defer to Feature 10 (Launch Readiness) once real content/images exist, since a near-empty page's LCP isn't a meaningful measurement.

## Implementation Notes
- EF Core + Npgsql wired end-to-end: `AppDbContext` registered in `Program.cs`, connection string stored via `dotnet user-secrets` (not committed), initial migration created and applied against a local PostgreSQL 19 instance (`akers_septics` database) — verified via `dotnet-ef database update` and a direct `psql` query confirming `__EFMigrationsHistory` exists.
- Confirmed via `dotnet build Site.slnx` (0 errors) and `dotnet test` (3/3 passing, including the new `StickyActionBarTests`).
- Confirmed via `dotnet run` + `curl` that the home page renders server-side with full hero/callout/signs/plans content and the sticky bar, without requiring WASM to load.

## Out of Scope / Guardrails
- No Zoho, SMS, or payment integration in this slice — static/placeholder content only.
- No pumping or inspection pages/copy — site map reflects repairs + maintenance contracts only.
- Critical JS/CSS budget on marketing pages must stay under 200KB; WASM loads only on routes that need it. Not yet measured against a production build — revisit in Feature 10.
