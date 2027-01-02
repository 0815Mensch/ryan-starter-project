# Late fee on the due day

## Description
A member who returns a tool late pays a late fee of 50 cents for each day after its due day. A return on the due day is in time, so it costs nothing, like a return before it. Before this change a return on the due day cost 50 cents, as if the tool were one day late.

## Acceptance criteria

### On and around the due day
- [x] 1. Given a tool on loan, when it is returned on its due day, then the late fee is 0 cents.
- [x] 2. Given a member with a tool on loan, when the member returns it on its due day, then the member's fee balance is the same as before the return.
- [x] 3. Given a tool on loan, when it is returned one day after its due day, then the late fee is 50 cents.
- [x] 4. Given a tool on loan, when it is returned before its due day, then the late fee is 0 cents.

### Still as before
- [x] 5. Given a tool on loan, when it is returned three days after its due day, then the late fee is 150 cents.
  - Test: the existing `Assert_three_days_late_cost_150_cents` in `tests/Toolshed.Tests/LateFeeTests.cs`.
- [x] 6. Given a member with a tool on loan, when the member returns it three days after its due day, then the member's fee balance rises by 150 cents.
  - Test: the existing `Assert_a_late_return_is_charged` in `tests/Toolshed.Tests/ReturnDeskTests.cs`.
- [x] 7. Given a tool on loan, when it is returned after its due day, then the late fee is 50 cents for each day after the due day.
  - Test: `Assert_one_day_late_costs_50_cents` and `Assert_three_days_late_cost_150_cents` in `tests/Toolshed.Tests/LateFeeTests.cs`.
- [x] 8. Given a tool on loan, when it is returned, then the late fee depends on the calendar day of the return, not on its time of day.
- [x] 9. Given a member with a tool on loan, when the member returns it, then the member's fee balance rises by the late fee of that return.
  - Test: `Assert_a_late_return_is_charged` and `Assert_two_late_returns_add_up` in `tests/Toolshed.Tests/ReturnDeskTests.cs`.
