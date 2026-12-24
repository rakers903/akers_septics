# Markate API Discovery Spike (Feature 02)

Per `project_start_revised.md` Phase 0 and `project_start.md` Section 9,
this records what is known/assumed about Markate's API surface at the time
Feature 02 was implemented, and the fallback chosen per object so the
integration layer did not block on every open question being answered.

| Object | Usable API? | Decision for this slice |
| --- | --- | --- |
| Customers (CRUD) | Assumed yes (vendor markets a REST-style API); **not yet verified against real Markate docs/credentials** | `MarkateCrmClient.UpsertCustomerAsync` implemented against a placeholder `api/v1/customers` endpoint shape. Swap the path/payload once real docs are obtained — the `ICrmClient` interface does not change. |
| Leads | Same as Customers | `CreateLeadAsync` implemented the same way. |
| Jobs / scheduling availability | Unconfirmed whether live technician availability is readable or only a request/confirm workflow exists | `GetAvailabilityAsync` implemented defensively: any failure (404, timeout, unexpected shape) returns an empty list rather than throwing, so callers (Feature 04) can fall back to "we'll confirm by text" per the PRD's outage edge case. |
| Contracts/invoices | Unconfirmed | `CreateOrUpdateContractAsync` implemented against a placeholder endpoint; this is the "highest-stakes write" the PRD calls out, so it is routed through the outbox + manual-review queue, never a direct synchronous call from checkout. |
| Texting | **Not confirmed** whether Markate exposes a send/receive texting API | `MarkateOptions.TextingApiAvailable` flag added. Until confirmed, `ISmsProvider` is wired to `TwilioSmsProvider` by default (`ServiceCollectionExtensions.AddMarkateIntegrations`). Feature 06 should sync sent/received Twilio messages back onto the Markate customer record per the PRD's "logged to the customer record" requirement. |
| Payments | **Not confirmed** whether Markate processes recurring/catalog payments via API vs. a hosted link | `MarkateOptions.PaymentsApiAvailable` flag added. `MarkatePaymentProvider` is implemented as the default per the PRD's preference ("Markate payments if available"), but `IPaymentProvider` is defined so a Stripe adapter can be substituted in Feature 07 with no caller changes if Markate payments turn out not to have a usable API. |
| Webhooks | Unconfirmed whether Markate sends outbound webhooks for job/customer/invoice events | A generic `/webhooks/markate` endpoint is implemented with idempotent event-ID storage so it is ready to receive events once confirmed; until then it simply has no traffic. |
| Custom fields (for the System Record, Feature 08) | Unconfirmed | Not addressed in this slice; flagged for Feature 08. |

## Action items before Feature 06/07 start
1. Obtain real Markate API documentation and credentials; replace the placeholder endpoint paths/payloads in `AkersSeptics.Integrations/Markate/*.cs`.
2. Confirm texting and payments API availability; flip `MarkateOptions.TextingApiAvailable` / `PaymentsApiAvailable` and, if available, implement `MarkateSmsProvider` to replace `TwilioSmsProvider` behind the same `ISmsProvider` interface (no caller changes required either way).
3. Register for A2P 10DLC now regardless of the texting-provider decision, per the PRD's Phase 0 rollout guidance, since carrier approval can take 2–4 weeks.
