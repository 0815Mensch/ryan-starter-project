# Borrowing a returned tool

## Description
Today a tool that was lent once stays "not available" for ever: also after it was brought back, a member who wants to borrow it is told that it is on loan. A tool must be available again as soon as it is returned, so that it can be lent any number of times.

## Scope
In scope:
- Whether a tool is available after it was returned
- Borrowing a returned tool

Out of scope:
- Reservations: they work as they do today, also for a returned tool.
- Late fees
- The list of past loans, which keeps every loan: it is not changed. No loan is removed or altered to make a tool available; criterion 7 only checks that this stays so.

Assumptions:
- A tool is available exactly when none of its loans is still open (lent and not yet returned), however many returned loans it has.
- In criterion 2 the member is a known member and no other member has reserved the tool. The loan is a loan like any other: it is due 14 days after the day it is borrowed.

## Acceptance criteria
- [ ] 1. Given a tool that was lent and returned, then it is available.
- [ ] 2. Given a tool that was lent and returned, when a member borrows it, then the loan is made.
- [ ] 3. Given a tool that is lent and not yet returned, then it is not available.
- [ ] 4. Given a tool that was lent, returned and lent again, and is not yet returned, then it is not available.
- [ ] 5. Given a tool whose loan was returned, and that loan is read back from the saved shed file, then the tool is available.

What still works as before:
- [ ] 6. Given a tool that is lent and not yet returned, when another member borrows it, then the loan is refused because the tool is on loan.
- [ ] 7. Given a tool that was lent and returned, when a member borrows it again, then the earlier loan is still in the list of loans, unchanged, with its return day.

Tests: criterion 6 is the existing test `Assert_a_lent_tool_cannot_be_borrowed`; criterion 7 gets a new test.
