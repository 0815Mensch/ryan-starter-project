# Loan limit

## Description
Before, a member could borrow and reserve as many tools as they liked, so one member could hold most of the tool library. Now a member's open loans and reservations are counted together, and when the count is 3, a borrow or a reservation that would raise it is refused with a refusal of its own: `BorrowResult.LoanLimitReached` or `ReserveResult.LoanLimitReached`.

Each criterion assumes that no reason to refuse applies other than the one it names: which refusal is given when more than one applies is not specified. Neither is what a member who holds more than 3 may do. When reserving, a member's open loans are what the function given to the reservation book answers (22 and 23); whoever creates the book gives it that function.

## Acceptance criteria

### Borrowing
- [x] 1. Given a member with 2 open loans and no reservation, when they borrow a third tool, then the loan is made.
- [x] 2. Given a member with 3 open loans, when they borrow another tool, then the refusal is `BorrowResult.LoanLimitReached`.
- [x] 3. Given a member whose open loans and reservations make 3 together, with at least one reservation among them, when they borrow a tool they have not reserved, then the refusal is `BorrowResult.LoanLimitReached`.
- [x] 4. Given a member whose open loans and reservations make 3 together, when they borrow a tool they reserved themselves, then the loan is made: that tool counts once.
- [x] 5. Given a borrow that was refused with `BorrowResult.LoanLimitReached`, when a member under the limit borrows the same tool, then the loan is made: the refusal made no loan.

### Reserving
- [x] 6. Given a member whose open loans and reservations make 2 together, with at least one of each, when they reserve another tool, then it is reserved.
- [x] 7. Given a member whose open loans and reservations make 3 together, with at least one of each, when they reserve another tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [x] 8. Given a member with 3 open loans and no reservation, when they reserve a tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [x] 9. Given a member with 3 reservations and no open loan, when they reserve another tool, then the refusal is `ReserveResult.LoanLimitReached`.
- [x] 10. Given a reservation that was refused with `ReserveResult.LoanLimitReached`, when another member under the limit borrows the same tool, then the loan is made: the refusal made no reservation.

### Returned loans
- [x] 11. Given a member with 3 open loans who returns one of the tools, when they borrow another tool, then the loan is made: a returned loan does not count.
- [x] 12. Given a member with 3 open loans who returns one of the tools, when they reserve a tool, then it is reserved.

### Other members
- [x] 13. Given one other member with 3 open loans and another with 3 reservations, when a member who holds nothing borrows a tool that is neither on loan nor reserved, then the loan is made: theirs do not count.
- [x] 14. Given one other member with 3 open loans and another with 3 reservations, when a member who holds nothing reserves a tool that is not reserved, then it is reserved.

### Still as before
Each of these has a test today, named in brackets.
- [x] 15. Given a member under the limit, when they borrow a tool that is on loan, then the refusal is `BorrowResult.ToolOnLoan` (`Assert_a_lent_tool_cannot_be_borrowed`).
- [x] 16. Given a member under the limit, when they borrow a tool that another member reserved, then the refusal is `BorrowResult.ToolReserved` (`Assert_only_the_holder_can_borrow_a_reserved_tool`).
- [x] 17. Given a member under the limit, when they reserve a tool that is already reserved, then the refusal is `ReserveResult.AlreadyReserved` (`Assert_a_second_reservation_is_refused`).
- [x] 18. Given a member who reserved a tool, when they borrow it, then that reservation is ended (`Assert_only_the_holder_can_borrow_a_reserved_tool`).

### Loans put back with `Restore`
- [x] 19. Given a member whose 3 open loans were put back with `Restore`, when they borrow another tool, then the refusal is `BorrowResult.LoanLimitReached`: an open loan counts however it got into the register.
- [x] 20. Given a member with 3 open loans, when a fourth open loan of theirs is put back with `Restore`, then it is in the register: `Restore` checks no limit.

### A tool on loan and reserved by the same member
- [x] 21. Given a member with 2 open loans who has also reserved one of those two tools, when they borrow another tool, then the refusal is `BorrowResult.LoanLimitReached`: that tool counts twice, once as the loan and once as the reservation.

### Open loans when reserving
- [x] 22. Given a member with no reservation for whom the function given to the reservation book answers 3 open loans, when they reserve a tool, then the refusal is `ReserveResult.LoanLimitReached`: when reserving, a member's open loans are what that function answers for that member.
- [x] 23. Given a member with no reservation for whom that function answers 0 open loans while it answers 3 for another member, when they reserve a tool, then it is reserved.
