# Late fee on the due day

## Description
A member who returns a tool on its due day is charged a late fee of 50 cents, as if the tool were one day late. A return on the due day is in time, so it must cost nothing. The late fee counts only the days after the due day.

## Scope
In scope:
- The late fee of a return on or around the due day: before it, on it and one day after it.

Out of scope:
- The fee per late day, which stays 50 cents.
- How long a loan lasts.
- Overdue lists and reservations.

Assumptions:
- A day is a calendar day. The time of day of a return plays no part, as today.
- Only the fee of a return on the due day changes. A return after the due day costs 50 cents for each day after it, as today, and a return before it costs nothing, as today.
- The fee charged to a member at a return is the late fee of that return, as today. So a return on the due day adds nothing to the member's fee balance.

Open decisions: none.

## Acceptance criteria

### On and around the due day
- [ ] 1. Given a tool on loan, when it is returned on its due day, then the late fee is 0 cents.
- [ ] 2. Given a member with a tool on loan, when the member returns it on its due day, then the member's fee balance is the same as before the return.
- [ ] 3. Given a tool on loan, when it is returned one day after its due day, then the late fee is 50 cents.
- [ ] 4. Given a tool on loan, when it is returned before its due day, then the late fee is 0 cents.

### Still as before
- [ ] 5. Given a tool on loan, when it is returned three days after its due day, then the late fee is 150 cents.
  - Test: the existing `Assert_three_days_late_cost_150_cents` in `tests/Toolshed.Tests/LateFeeTests.cs`.
- [ ] 6. Given a member with a tool on loan, when the member returns it three days after its due day, then the member's fee balance rises by 150 cents.
  - Test: the existing `Assert_a_late_return_is_charged` in `tests/Toolshed.Tests/ReturnDeskTests.cs`.
