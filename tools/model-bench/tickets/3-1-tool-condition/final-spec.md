# Tool condition

## Description
Each tool has a condition: `Good`, `Worn` or `Damaged`. The shed file keeps it, and borrowing a damaged tool is refused, so that no member takes a broken tool home. What is loaded from a number written as a condition is not specified.

In the criteria, a tool is "free" when it is in the catalogue, is not on loan and is not reserved by anyone, and the member who borrows is a known member. A shed file "written before conditions existed" is a file in which no tool has a condition.

## Acceptance criteria

### Condition of a tool
- [x] 1. Given a tool made without a condition, when its condition is read, then it is `Good`.
- [x] 11. Given a damaged tool in the catalogue, when the catalogue is searched for a part of its name, then the tool is found.

### Shed file
- [x] 2. Given a shed with one `Good`, one `Worn` and one `Damaged` tool that was saved, when the shed is loaded again, then each tool has the condition it was saved with.
- [x] 3. Given a shed file written before conditions existed, when it is loaded, then every tool in it is `Good`.
- [x] 9. Given a shed file written before conditions existed, when it is loaded, then every tool in it has the id and the name the file gives it.
- [x] 10. Given a shed file written before conditions existed, when it is loaded, then its members and loans are the ones in the file.
- [x] 12. Given a shed file in which a tool's condition is written as its name, such as `Damaged`, when it is loaded, then the tool has that condition.

### Borrowing
- [x] 4. Given a damaged tool that is free, when a member borrows it, then the result is the refusal `BorrowResult.ToolDamaged`.
- [x] 5. Given a damaged tool that is free, when a member borrows it, then no loan is made: the list of loans is the same as before, and the tool is still not on loan.
- [x] 6. Given a worn tool that is free, when a member borrows it, then the loan is made, due 14 days after the day it is borrowed.

### What still works as before
- [x] 7. Given a good tool that is free, when a member borrows it, then the loan is made, due 14 days after the day it is borrowed. Test: the existing `Assert_a_loan_is_due_in_14_days`.
- [x] 8. Given a shed file that cannot be read as a shed, when it is loaded, then loading it is refused with an error. Test: the existing `Assert_a_broken_file_is_refused`.
