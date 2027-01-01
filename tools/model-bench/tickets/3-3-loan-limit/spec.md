# Loan limit

## Description
Today a member can borrow and reserve as many tools as they like, so one member can hold most of the tool library. From now on a member holds at most 3 tools: their open loans and their reservations are counted together, and borrowing or reserving beyond 3 is refused with a refusal of its own.

## Scope
In scope:
- A limit of 3 for each member, counted over their open loans and their reservations together.
- The limit when borrowing and when reserving.
- A new refusal `BorrowResult.LoanLimitReached` for borrowing and `ReserveResult.LoanLimitReached` for reserving.

Out of scope:
- Which refusal is given when more than one applies, such as the limit together with an unknown tool, a tool on loan or a tool that is already reserved. In every criterion below at most one reason to refuse applies.
- Loans and reservations that already break the limit, such as loans put back with `Restore`: what a member above 3 may do is not specified.
- Changing how `LoanRegister` and `ReservationBook` are created: their constructors stay, and whoever creates the book gives it the function that counts a member's open loans.

Assumptions:
- A member's count is the number of their open loans plus the number of their reservations. Every mix counts the same: 3 and 0, 2 and 1, 1 and 2, 0 and 3.
- Borrowing or reserving is refused for the limit when the member's count is 3 and the loan or reservation would raise it.
- Borrowing a tool the member reserved themselves ends that reservation, as it does today. The count stays the same, so the loan is made.
- A refused borrow makes no loan and a refused reservation makes no reservation, as with the refusals of today.
- An open loan counts however it got into the register, also one put back with `Restore`. `Restore` itself stays as it is and checks no limit.
- When reserving, a member's open loans are what the function given to the book answers for that member. The tests' `LendingFixture` is the only place that creates a book today, and until now it gave the book a function that always answers 0. From now on it gives the book the count of that member's open loans in the register the book is used with: returned loans and other members' loans are not counted.
- Every criterion with open loans and reserving (6, 7, 8, 12 and 14) is shown with loans made in that register, not with a number made up for the function.

Open decisions, each with the default picked:
- How a tool counts that a member has on loan and has also reserved, which is possible today. Default: twice, once as the loan and once as the reservation. The "counts once" of the ticket is about borrowing a tool the member reserved.

## Acceptance criteria

### Borrowing
- [ ] 1. Given a member with 2 open loans and no reservation, when they borrow a third tool, then the loan is made.
- [ ] 2. Given a member with 3 open loans, when they borrow another tool, then the refusal is `BorrowResult.LoanLimitReached`.
- [ ] 3. Given a member whose open loans and reservations make 3 together, with at least one reservation among them, when they borrow a tool they have not reserved, then the refusal is `BorrowResult.LoanLimitReached`.
- [ ] 4. Given a member whose open loans and reservations make 3 together, when they borrow a tool they reserved themselves, then the loan is made: that tool counts once.
- [ ] 5. Given a borrow that was refused with `BorrowResult.LoanLimitReached`, when a member under the limit borrows the same tool, then the loan is made: the refusal made no loan.

### Reserving
- [ ] 6. Given a member whose open loans and reservations make 2 together, with at least one of each, when they reserve another tool, then it is reserved.
- [ ] 7. Given a member whose open loans and reservations make 3 together, with at least one of each, when they reserve another tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [ ] 8. Given a member with 3 open loans and no reservation, when they reserve a tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [ ] 9. Given a member with 3 reservations and no open loan, when they reserve another tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [ ] 10. Given a reservation that was refused with `ReserveResult.LoanLimitReached`, when another member under the limit borrows the same tool, then the loan is made: the refusal made no reservation.

### Returned loans
- [ ] 11. Given a member with 3 open loans who returns one of the tools, when they borrow another tool, then the loan is made: a returned loan does not count.
- [ ] 12. Given a member with 3 open loans who returns one of the tools, when they reserve a tool, then it is reserved.

### Other members
- [ ] 13. Given one other member with 3 open loans and another with 3 reservations, when a member who holds nothing borrows a tool that is neither on loan nor reserved, then the loan is made: theirs do not count.
- [ ] 14. Given one other member with 3 open loans and another with 3 reservations, when a member who holds nothing reserves a tool that is not reserved, then it is reserved.

### Still as before
Each of these has a test today, named in brackets.
- [ ] 15. Given a member under the limit, when they borrow a tool that is on loan, then the refusal is `BorrowResult.ToolOnLoan` (`Assert_a_lent_tool_cannot_be_borrowed`).
- [ ] 16. Given a member under the limit, when they borrow a tool that another member reserved, then the refusal is `BorrowResult.ToolReserved` (`Assert_only_the_holder_can_borrow_a_reserved_tool`).
- [ ] 17. Given a member under the limit, when they reserve a tool that is already reserved, then the refusal is `ReserveResult.AlreadyReserved` (`Assert_a_second_reservation_is_refused`).
