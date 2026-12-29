## Story
As a keeper of the tool library, I want a member with a discount to pay half of a late fee, so that discounted members pay less for a late return.

## In scope
- A discount for each member: `Member` takes it as a third parameter, `HasDiscount`; it is `false` when left out
- The shed file (`ShedStore`) keeps each member's discount: a member read back has the discount it was saved with
- A shed file written before discounts existed loads every member without a discount
- A discounted member pays half the late fee
- The late fee for a return is worked out by `LateFee.Cents(DateOnly due, DateOnly returned, Member member)`, and the return desk charges that fee. The existing `LateFee.Cents(due, returned)` stays and gives the full fee

## Out of scope
- Discounts on anything other than the late fee, such as borrowing or reserving
- Giving a discount to a member, or taking it away, after the member is made
- Loans of a member who is not on the member list

## Acceptance criteria
- [ ] Given a member with a discount, when they return a tool 3 days late, then the late fee charged is 75 cents.
- [ ] Given a member without a discount, when they return a tool 3 days late, then the late fee charged is 150 cents.
- [ ] Given a member with a discount, when they return a tool on its due day, then nothing is charged.
- [ ] Given a member with a discount, when the late fee for a return 3 days late is worked out, then it is 75 cents.
- [ ] Given the late fee for a return 3 days late is worked out with `LateFee.Cents(due, returned)`, then it is 150 cents.
- [ ] Given a member with a discount, when the shed is saved and loaded, then the member still has the discount.
- [ ] Given a shed file written before discounts existed, when it is loaded, then its members have no discount.
