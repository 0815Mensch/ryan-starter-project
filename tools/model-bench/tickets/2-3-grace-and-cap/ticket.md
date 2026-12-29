## Story
As a member, I want a few days of grace and a highest late fee, so that being a little late costs me nothing and being very late does not cost me without limit.

## In scope
- Fee rules as `record FeeRules(int CentsPerDay, int GraceDays, int CapCents)` in the namespace `Toolshed`
- The late fee under those rules, in cents: `int LateFee.Cents(DateOnly due, DateOnly returned, FeeRules rules)`

## Out of scope
- The late fee without fee rules, `LateFee.Cents(due, returned)`, which stays as it is
- What the return desk charges
- Saving fee rules
- Fee rules with negative numbers

## Acceptance criteria
- [ ] Given a tool returned on or before its due day, then `LateFee.Cents(due, returned, rules)` is 0.
- [ ] Given a tool returned no more days after its due day than `rules.GraceDays`, then the fee is 0.
- [ ] Given a tool returned later than that, then the fee is `rules.CentsPerDay` for each day after the due day that is not a grace day: with 50 cents a day and 2 grace days, 3 days after the due day cost 50 cents.
- [ ] Given that this is more than `rules.CapCents`, then the fee is `rules.CapCents`.
