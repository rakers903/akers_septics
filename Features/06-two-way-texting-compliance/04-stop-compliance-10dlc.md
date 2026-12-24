# 06.04: STOP Compliance & A2P 10DLC Registration

- **Status:** Todo
- **Depends On:** `03-after-hours-autoreply.md`
- **Source PRD:** `project_start_revised.md` (see `../_index.md` for full feature context)

## User Story & Goal

As the business, I must honor opt-outs immediately everywhere and be properly registered with carriers before sending production texts.

## Acceptance Criteria

- [ ] STOP is honored immediately across all systems (site, Zoho, SMS provider); consent/revocation records store timestamp and source.
- [ ] STOP stops reminder texts immediately as well.
- [ ] A2P 10DLC registration (or toll-free verification) completed before this feature ships to production.

## Out of Scope / Guardrails

- SMS opt-out/STOP rate is a guardrail metric — a spike must trigger investigation before further texting features ship.

## On Completion

- Explain the steps to manually test the changes

## Implementation Notes (2026-12-24)

Real Twilio account/number setup completed ahead of this sub-feature's own
build-out, so texting infra is ready the moment carrier registration clears:

- Real Twilio account provisioned (Account SID stored only in user-secrets,
  not committed here), funded (non-trial, confirmed via `Balance.json`),
  with a real local number purchased: `+13252210204`, capabilities
  `sms: true, mms: true, voice: true`.
- `TwilioOptions`/`TwilioSmsProvider` (`AkersSeptics.Integrations/Sms/`)
  updated to support Twilio **API Key** auth (`ApiKeySid`/`ApiKeySecret`,
  format `SK...`) in addition to the legacy `AccountSid:AuthToken` pair —
  Twilio's recommended credential since a key can be revoked independently
  without rotating the whole account secret. Falls back to `AccountSid:AuthToken`
  automatically when no API key is configured, so no caller/config changes
  are required for anyone still using the old pair.
- All four values (`AccountSid`, `ApiKeySid`, `ApiKeySecret`, `FromPhoneNumber`)
  stored via `dotnet user-secrets` on `AkersSeptics.Web` — never committed;
  `appsettings.json` keeps empty-string placeholders for the two new keys.
- End-to-end verified live against Twilio's real REST API (not a mock):
  `Accounts/{Sid}.json` returned `status: active`; a real outbound SMS send
  was attempted from `+13252210204` to a real personal cell number and was
  accepted/queued by Twilio (`status: queued`, no auth/config errors) but
  came back **`undelivered`, error 30034** — "message from an unregistered
  10DLC number blocked by carrier." This is the *expected* result and
  confirms the integration itself (auth, number, submission) is fully
  correct; the only remaining gate is carrier/A2P 10DLC registration, which
  is this sub-feature's actual scope.
- **A2P 10DLC registration is in progress but intentionally paused**: the
  business has no DBA/EIN yet (expected within about a week of this note).
  Decision: wait and register once as a **Standard** brand under the real
  DBA/EIN rather than registering twice (once as Sole Proprietor now, then
  again as Standard later) — avoids paying the brand fee twice and starts
  carrier trust scoring at a better baseline. Once the DBA/EIN exists,
  submit Brand (Standard) + Campaign registration; carrier vetting after
  submission can itself take same-day to ~1–2 weeks, so production SMS to
  real customers stays blocked until approval completes, independent of the
  DBA timing.
- Inbound webhook (`/webhooks/sms-inbound`) is still unconfigured on the
  Twilio number (`sms_url` empty) — needs a public HTTPS URL (`ngrok` for
  local dev, the real deployed domain in production) pointed at it before
  inbound texts can be received; not yet done.
