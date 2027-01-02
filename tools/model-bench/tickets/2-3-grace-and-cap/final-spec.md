# Grace days and a highest late fee

## Description
Without fee rules, every day after the due day costs a member the same, from the first day and without limit. Fee rules add a few days of grace and a highest late fee, so that being a little late costs nothing and being very late does not cost without limit. `FeeRules(CentsPerDay, GraceDays, CapCents)` names the cents a day costs, the number of grace days and the highest fee in cents, and `LateFee.Cents(due, returned, rules)` gives the late fee under them, in cents.

Days are whole calendar days, counted from the due day to the day of the return. The grace days are the first days after the due day, and they stay free for a tool that is returned later than that.

The late fee without fee rules, `LateFee.Cents(due, returned)`, stays as it is, and the return desk goes on charging it. Fee rules are not saved. Two things are not defined: the fee under fee rules with negative numbers, and a fee that does not fit in an `int` before the highest fee is applied.

## Acceptance criteria
"The fee" is what `LateFee.Cents(due, returned, rules)` returns. The examples use fee rules of 50 cents a day, 2 grace days and a highest fee of 200 cents, unless an example names other rules.

### On time or in the grace days
- [x] 1. Given a tool returned on or before its due day, when the fee is asked for, then it is 0. Example: returned on the due day, or 3 days before it, the fee is 0.
- [x] 2. Given a tool returned after its due day, but no more days after it than `rules.GraceDays`, when the fee is asked for, then it is 0. Example: returned 2 days after the due day, the fee is 0.

### After the grace days
- [x] 3. Given a tool returned more days after its due day than `rules.GraceDays`, when the fee is asked for, then it is `rules.CentsPerDay` for each day after the due day that is not a grace day, unless that is more than `rules.CapCents` (criterion 4). Example: returned 3 days after the due day, the fee is 50 cents. Another example, with 30 cents a day, 2 grace days and a highest fee of 200 cents: returned 4 days after the due day, the fee is 60 cents.

### The highest fee
- [x] 4. Given that the fee of criterion 3 would be more than `rules.CapCents`, when the fee is asked for, then it is `rules.CapCents`. Example: returned 10 days after the due day, the fee is 200 cents, not 400.
- [x] 5. Given that the fee of criterion 3 is exactly `rules.CapCents`, when the fee is asked for, then it is that amount. Example: returned 6 days after the due day, the fee is 200 cents.

### Zero in fee rules
- [x] 6. Given fee rules with 0 grace days, when the fee is asked for, then the first day after the due day already costs `rules.CentsPerDay`, as in criterion 3. Example: with 0 grace days, returned 1 day after the due day, the fee is 50 cents.
- [x] 7. Given fee rules with 0 cents a day, when the fee is asked for, then it is 0, however late the tool is returned. Example: with 0 cents a day, returned 10 days after the due day, the fee is 0.
- [x] 8. Given fee rules with a highest fee of 0 cents, when the fee is asked for, then it is 0, however late the tool is returned. Example: with a highest fee of 0 cents, returned 10 days after the due day, the fee is 0.
