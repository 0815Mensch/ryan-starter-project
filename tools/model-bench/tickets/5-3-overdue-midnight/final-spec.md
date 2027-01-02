# Overdue list around midnight

## Description
The overdue list shows the keeper of the tool library which loans are past their due day, so that the borrowers can be reminded. Around midnight it used to be wrong, because it took the day from world time (UTC); now it takes the day from the tool library's own clock, so that it is right at any time of day and nobody is reminded too early or too late. The overdue list does not set the place of the tool library itself: the clock it is handed has to be set to that place.

## Acceptance criteria

### On the overdue list or not
- [x] 1. Given a tool that is not returned, when it is still its due day by the tool library's own clock, up to the last moment of that day, then the loan is not on the overdue list.
- [x] 2. Given a tool that is not returned, when the day after its due day has begun by that clock, from its first moment on, then the loan is on the overdue list.

### The tool library's own clock
- [x] 5. Given the clock that is handed to the overdue list, when the list works out which day it is, then it takes the date and time of day at the place that clock is set to: this is "the tool library's own clock".
- [x] 6. Given that clock, when it reaches midnight, then a new day begins by it.
- [x] 7. Given a tool library at a place where it is another day than by world time (UTC), when the list works out which day it is, then only that clock decides, wherever the tool library is (tested at 12 hours behind and at 14 hours ahead of UTC).

### Still works as before
- [x] 3. Given a tool that is not returned, when its due day has not come yet by that clock, then the loan is not on the overdue list (existing test `Assert_a_loan_not_yet_due_is_not_overdue`).
- [x] 4. Given a tool that is returned, when the day after its due day has begun by that clock, then the loan is not on the overdue list (existing test `Assert_a_returned_loan_is_not_overdue`).
- [x] 8. Given a tool that is borrowed, when its loan is made, then its due day is a calendar day without a time of day, 14 days after the day it was borrowed (existing test `Assert_a_loan_is_due_in_14_days`).
