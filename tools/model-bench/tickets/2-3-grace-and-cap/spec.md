# Grace days and a highest late fee

## Description
Today every day after the due day costs a member the same, from the first day and without limit. Fee rules add a few days of grace and a highest late fee, so that being a little late costs nothing and being very late does not cost without limit. The late fee can then be asked for under such rules.

## Scope
In scope:
- Fee rules as `record FeeRules(int CentsPerDay, int GraceDays, int CapCents)` in the namespace `Toolshed`: the cents a day costs, the number of grace days and the highest fee in cents.
- The late fee under those rules, in cents: `int LateFee.Cents(DateOnly due, DateOnly returned, FeeRules rules)`.

Out of scope:
- The late fee without fee rules, `LateFee.Cents(due, returned)`, which stays as it is.
- What the return desk charges: it goes on charging the late fee without fee rules.
- Saving fee rules.
- Fee rules with negative numbers: what the fee is under them is not defined.

Assumptions:
- Days are whole calendar days, counted from the due day to the day of the return, as for the late fee without fee rules.
- The grace days are the first days after the due day, as many as the rules name. They stay free for a tool that is returned later than that.
- Zero is a number like any other in fee rules: with 0 grace days the first day after the due day costs, with 0 cents a day or a highest fee of 0 cents every fee is 0.
- A fee that is as high as the highest fee is charged as it is.
- The fee before the highest fee is applied fits in an `int`. Larger fees are not covered.

## Acceptance criteria
"The fee" is what `LateFee.Cents(due, returned, rules)` returns. The examples use fee rules of 50 cents a day, 2 grace days and a highest fee of 200 cents, unless an example names other rules.

- [ ] 1. Given a tool returned on or before its due day, when the fee is asked for, then it is 0. Example: returned on the due day, or 3 days before it, the fee is 0.
- [ ] 2. Given a tool returned after its due day, but no more days after it than `rules.GraceDays`, when the fee is asked for, then it is 0. Example: returned 2 days after the due day, the fee is 0.
- [ ] 3. Given a tool returned more days after its due day than `rules.GraceDays`, when the fee is asked for, then it is `rules.CentsPerDay` for each day after the due day that is not a grace day, unless that is more than `rules.CapCents` (criterion 4). Example: returned 3 days after the due day, the fee is 50 cents. Another example, with 30 cents a day, 2 grace days and a highest fee of 200 cents: returned 4 days after the due day, the fee is 60 cents.
- [ ] 4. Given that the fee of criterion 3 would be more than `rules.CapCents`, when the fee is asked for, then it is `rules.CapCents`. Example: returned 10 days after the due day, the fee is 200 cents, not 400.
