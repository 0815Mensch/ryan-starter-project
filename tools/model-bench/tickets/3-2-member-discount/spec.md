# Member discount

## Description

Every member pays the same late fee today: 50 cents for each day a tool comes back after its due day. A member can now have a discount, and a member with a discount pays half of the late fee. The shed file keeps each member's discount, so it is still there after the shed is saved and loaded.

## Scope

In scope:

- A discount for each member: `Member` takes it as a third parameter, `HasDiscount`; it is `false` when left out.
- The shed file (`ShedStore`) keeps each member's discount: a member read back has the discount it was saved with.
- A shed file written before discounts existed loads every member without a discount.
- A discounted member pays half the late fee.
- The late fee for a return is worked out by `LateFee.Cents(DateOnly due, DateOnly returned, Member member)`, and the return desk charges that fee. The existing `LateFee.Cents(due, returned)` stays and gives the full fee.

Out of scope:

- Discounts on anything other than the late fee, such as borrowing or reserving.
- Giving a discount to a member, or taking it away, after the member is made.
- Loans of a member who is not on the member list.

Words used in the criteria:

- "3 days late": the tool is returned 3 days after its due day.
- "Full fee": the late fee as it is today, 50 cents for each day late and nothing for a return on or before the due day.
- "Charged": added to the member's balance in the fee ledger. "Nothing is charged": that balance does not grow.
- "A shed file written before discounts existed": a shed file whose members have only an id and a name.

Assumptions:

- The member whose discount counts for a return is the member on the member list who has the loan.
- `LateFee.Cents(due, returned, member)` gives the full fee for a member without a discount, and half of it for a member with one.
- Half of a full fee is always a whole number of cents, because the full fee is a multiple of 50 cents. No rounding rule is needed.
- How the shed file writes the discount is not fixed here. Only what is read back counts.

Open decisions: none.

## Acceptance criteria

The return desk:

- [ ] 1. Given a member with a discount, when they return a tool 3 days late, then the late fee charged is 75 cents.
- [ ] 2. Given a member without a discount, when they return a tool 3 days late, then the late fee charged is 150 cents.
- [ ] 3. Given a member with a discount, when they return a tool on its due day, then nothing is charged.

Working out the late fee:

- [ ] 4. Given a member with a discount, when the late fee for a return 3 days late is worked out, then it is 75 cents.
- [ ] 5. Given the late fee for a return 3 days late is worked out with `LateFee.Cents(due, returned)`, then it is 150 cents.

The member and the shed file:

- [ ] 6. Given a member with a discount, when the shed is saved and loaded, then the member still has the discount.
- [ ] 7. Given a shed file written before discounts existed, when it is loaded, then its members have no discount.
- [ ] 8. Given a member made with only an id and a name, then the member has no discount.
- [ ] 9. Given a member without a discount, when the shed is saved and loaded, then the member still has no discount.

Criteria 2, 5 and 9 say what still works as before. The existing tests for them are `Assert_a_late_return_is_charged`, `Assert_three_days_late_cost_150_cents` and `Assert_a_saved_state_is_read_back`.
