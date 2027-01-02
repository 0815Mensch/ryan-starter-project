# Member discount

## Description

The late fee is 50 cents for each day a tool comes back after its due day. A member can have a discount, and a member with a discount pays half of the late fee, 25 cents for each day late; a member without one pays the full fee, as before. The return desk charges the late fee, which means it adds the fee to the member's balance, and the shed file keeps each member's discount.

The discount is the third parameter of `Member`, `HasDiscount`. `LateFee.Cents(due, returned, member)` works out the late fee for a member; `LateFee.Cents(due, returned)` gives the full fee. A shed file written before discounts existed is one whose members have only an id and a name.

## Acceptance criteria

### The return desk

- [x] 1. Given a member with a discount, when they return a tool 3 days late, then the late fee charged is 75 cents.
- [x] 2. Given a member without a discount, when they return a tool 3 days late, then the late fee charged is 150 cents.
- [x] 3. Given a member with a discount, when they return a tool on its due day, then nothing is charged.
- [x] 10. Given a loan of a member who is not on the member list, when the tool is returned 3 days late, then the late fee charged is 150 cents.

### Working out the late fee

- [x] 4. Given a member with a discount, when the late fee for a return 3 days late is worked out, then it is 75 cents.
- [x] 5. Given the late fee for a return 3 days late is worked out with `LateFee.Cents(due, returned)`, then it is 150 cents.
- [x] 11. Given a member without a discount, when the late fee for a return 3 days late is worked out, then it is 150 cents.

### The member and the shed file

- [x] 6. Given a member with a discount, when the shed is saved and loaded, then the member still has the discount.
- [x] 7. Given a shed file written before discounts existed, when it is loaded, then its members have no discount.
- [x] 8. Given a member made with only an id and a name, then the member has no discount.
- [x] 9. Given a member without a discount, when the shed is saved and loaded, then the member still has no discount.
