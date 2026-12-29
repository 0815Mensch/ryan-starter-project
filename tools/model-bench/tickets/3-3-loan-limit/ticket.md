## Story
As a keeper of the tool library, I want a member to hold at most 3 tools, so that there is enough left for the others.

## In scope
- A limit of 3 for each member, counted over their open loans and their reservations together
- The limit when borrowing and when reserving
- A new refusal `BorrowResult.LoanLimitReached` for borrowing and `ReserveResult.LoanLimitReached` for reserving

## Out of scope
- Which refusal is given when more than one applies
- Loans and reservations that already break the limit, such as loans put back with `Restore`
- Changing how `LoanRegister` and `ReservationBook` are created: their constructors stay, and whoever creates the book gives it the function that counts a member's open loans

## Acceptance criteria
- [ ] Given a member with 2 open loans, when they borrow a third tool, then the loan is made.
- [ ] Given a member with 3 open loans, when they borrow another tool, then the refusal is `BorrowResult.LoanLimitReached`.
- [ ] Given a member whose open loans and reservations make 3 together, when they borrow a tool they have not reserved, then the refusal is `BorrowResult.LoanLimitReached`.
- [ ] Given a member whose open loans and reservations make 3 together, when they reserve another tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [ ] Given a member whose open loans and reservations make 3 together, when they borrow a tool they reserved themselves, then the loan is made: that tool counts once.
- [ ] Given a returned loan, then it does not count.
- [ ] Given another member has 3 open loans or 3 reservations, when a member who holds nothing borrows or reserves, then it works: theirs do not count.
