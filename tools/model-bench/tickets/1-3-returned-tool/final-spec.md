# Borrowing a returned tool

## Description
A tool that was lent once used to stay "not available" for ever: also after it was brought back, a member who wanted to borrow it was told that it is on loan. Now a tool is available again as soon as it is returned, so it can be lent any number of times. A tool counts as on loan only while one of its loans is not yet returned; no loan is removed or altered to make a tool available, so the list of loans keeps every loan.

Criteria 2 and 9 assume a known member and a tool no other member has reserved. Reservations work as before, also for a returned tool.

## Acceptance criteria

### Whether a tool is available
- [x] 1. Given a tool that was lent and returned, then it is available.
- [x] 3. Given a tool that is lent and not yet returned, then it is not available.
- [x] 4. Given a tool that was lent, returned and lent again, and is not yet returned, then it is not available.
- [x] 5. Given a tool whose loan was returned, and that loan is read back from the saved shed file, then the tool is available.
- [x] 8. Given a tool that was lent and returned more than once, then it is available.

### Borrowing a returned tool
- [x] 2. Given a tool that was lent and returned, when a member borrows it, then the loan is made.
- [x] 9. Given a tool that was lent and returned, when a member borrows it, then the loan is due 14 days after the day it is borrowed.

### What still works as before
- [x] 6. Given a tool that is lent and not yet returned, when another member borrows it, then the loan is refused because the tool is on loan.
- [x] 7. Given a tool that was lent and returned, when a member borrows it again, then the earlier loan is still in the list of loans, unchanged, with its return day.
