# Sub-Feature Backlog: 07 Maintenance Contract Plans & Request Flow

Ordered by build dependency. Do not start a higher-numbered sub-feature if an
unblocked lower-numbered sub-feature is still unchecked. See `_index.md` for
full context and `../../CLAUDE.md` for execution rules.

**v1 build order skips `03-hosted-payment.md`** — real payment is deferred
(see `_index.md`'s "Scope change" section and
`Features/docs/zoho-credential-retrofit-roadmap.md` Step 4). `04` depends
on `02` directly in v1, not on `03`. Do not unskip `03` until the business's
DBA/entity and business bank account exist.

- [ ] 01-plan-catalog-tables.md
- [ ] 02-checkout-flow-ui.md (now the request flow UI — see file)
- [ ] ~~03-hosted-payment.md~~ — deferred, skipped in v1 build order
- [ ] 04-zoho-post-purchase.md (now Zoho lead submission — see file)
- [ ] 05-failure-fallback-tests.md (now request/CRM-failure fallback — see file)
