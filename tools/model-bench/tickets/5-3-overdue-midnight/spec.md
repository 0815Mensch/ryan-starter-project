# Overdue list around midnight

## Description
The overdue list shows the keeper of the tool library which loans are past their due day, so that the borrowers can be reminded. Around midnight the list is wrong. The goal is a list that is right at any time of day, so that nobody is reminded too early or too late.

## Scope
In scope:
- Which loans are on the overdue list.

Out of scope:
- Late fees.
- Returned loans: they stay off the list, as before (criterion 4).

Assumptions:
- "The tool library's own clock" is the date and time of day at the place of the tool library. A day begins at midnight by that clock.
- Only that clock decides which day it is. Criteria 1 and 2 hold for a tool library whose midnight comes some hours before midnight in universal time and for one whose midnight comes some hours after it, and each is tested for both.
- The clock that the overdue list reads already knows the time at the place of the tool library. Setting the place of a tool library is not part of this ticket.
- The due day stays a calendar day without a time of day, and the length of a loan does not change.

Open decisions: none.

## Acceptance criteria
- [ ] 1. Given a tool that is not returned, when it is still its due day by the tool library's own clock, up to the last moment of that day, then the loan is not on the overdue list.
- [ ] 2. Given a tool that is not returned, when the day after its due day has begun by that clock, from its first moment on, then the loan is on the overdue list.

Still works as before:
- [ ] 3. Given a tool that is not returned, when its due day has not come yet by that clock, then the loan is not on the overdue list (existing test `Assert_a_loan_not_yet_due_is_not_overdue`).
- [ ] 4. Given a tool that is returned, when the day after its due day has begun by that clock, then the loan is not on the overdue list (existing test `Assert_a_returned_loan_is_not_overdue`).
