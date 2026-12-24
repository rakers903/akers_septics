# 10: Launch Readiness & Observability

- **Status:** Todo (see `TODO.md` in this folder for sub-feature breakdown)
- **Depends On:** `09-seo-repair-location-pages-v1/`
- **Source PRD:** `project_start_revised.md`

## User Story & Goal

As the business owner, I need confidence that the site is fast, secure, monitored, and won't silently lose a lead, booking, or contract before turning on marketing spend.

Set up observability (OpenTelemetry/Application Insights + Sentry), run the soft launch, complete the accessibility/security audit, verify all guardrail metrics are tracked and alerting, and build the manual-review queue staff UI.

**Admin UI decision:** guardrail metrics dashboards (booking completion rate,
outbox failure rate, etc.) live in the external observability tool
(Application Insights/Sentry), not a bespoke Blazor page — no custom
dashboard UI is built for those. The one admin UI genuinely needed in this
project is the manual-review queue viewer (`07-manual-review-queue-ui.md`):
that data only exists because a Zoho write failed, so it has no equivalent
inside Zoho's own dashboard to fall back on.

## Full Acceptance Criteria (source of truth; split across sub-features in this folder)

- [ ] OpenTelemetry/Application Insights and Sentry integrated; integration failures (Zoho, SMS, payment) tracked separately from general app errors.
- [ ] Guardrail metrics dashboards live in Application Insights/Sentry (not a custom-built page): booking completion rate, first-reply-to-text time, Zoho outbox failure rate, SMS opt-out rate, mobile LCP, estimator completion rate, contract reminder coverage.
- [ ] Alerting configured for outbox backlog growth and manual-review-queue entries.
- [ ] Soft launch executed: Foundation + Lead Capture features live for ~2 weeks with no paid traffic; Zoho sync stability and estimator accuracy confirmed before spend starts.
- [ ] Security checklist complete: HTTPS, HSTS, CSP, antiforgery, rate limiting/bot protection on forms and SMS-triggering endpoints, no card data stored, secrets in a vault.
- [ ] Accessibility audit (WCAG 2.2 AA) passed site-wide.
- [ ] Load test performed on estimator, scheduler, and checkout under expected traffic.
- [ ] Staff runbook delivered covering texting/inbox behavior before full launch.
- [ ] Staff-only manual-review queue Blazor page lets office/owner roles view and resolve open `ManualReviewItem`s, since this data has no Zoho-side equivalent.

## Out of Scope / Guardrails

- Full marketing-spend launch and service-area expansion beyond top 3–5 are gated on guardrail metrics being stable for at least one full business cycle, per PRD rollout plan.
- Phase 8 items (customer portal, chat widget, long-tail pages, financing) are explicitly out of scope for this slice.

## On Completion

- Once every sub-feature in `TODO.md` is checked, mark this file's Status `Done` and check `10-launch-readiness-observability/` in `../TODO.md`.
