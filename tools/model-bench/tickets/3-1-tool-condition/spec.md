# Tool condition

## Description
Today every tool in the catalogue can be borrowed, also one that is broken, so a member can take a broken tool home. Each tool gets a condition (`Good`, `Worn` or `Damaged`) that the shed file keeps, and borrowing a damaged tool is refused.

## Scope

In scope:
- A condition for each tool: `Good`, `Worn` or `Damaged`, in the enum `ToolCondition`.
- `Tool` takes the condition as a third parameter, `Condition`; it is `Good` when left out.
- The shed file (`ShedStore`) keeps each tool's condition: a tool read back has the condition it was saved with.
- A shed file written before conditions existed loads every tool as `Good`.
- Borrowing a damaged tool is refused with the new `BorrowResult.ToolDamaged`, and no loan is made.
- Borrowing a worn tool works as before.

Out of scope:
- Which refusal is given when a damaged tool is also on loan or reserved, or when the member is unknown.
- Reserving a damaged tool: reserving stays as it is.
- Changing a tool's condition after it is made, and any way for a keeper to record one.
- Returns, late fees and reports for damaged tools.
- A shed file changed by hand so that a tool's condition is none of the three, or so that only some of its tools have a condition: the shed writes no such file.

Assumptions:
- A tool is "free" when it is in the catalogue, is not on loan and is not reserved by anyone. The member who borrows is a known member.
- A shed file written before conditions existed is a file in which no tool has a condition. Its tools, members and loans are otherwise read as they are today.
- A damaged tool stays in the catalogue and is still found by a search: only borrowing it changes.

## Acceptance criteria
- [ ] 1. Given a tool made without a condition, when its condition is read, then it is `Good`.
- [ ] 2. Given a shed with one `Good`, one `Worn` and one `Damaged` tool that was saved, when the shed is loaded again, then each tool has the condition it was saved with.
- [ ] 3. Given a shed file written before conditions existed, when it is loaded, then every tool in it is `Good`.
- [ ] 4. Given a damaged tool that is free, when a member borrows it, then the result is the refusal `BorrowResult.ToolDamaged`.
- [ ] 5. Given a damaged tool that is free, when a member borrows it, then no loan is made: the list of loans is the same as before, and the tool is still not on loan.
- [ ] 6. Given a worn tool that is free, when a member borrows it, then the loan is made, due 14 days after the day it is borrowed.

What still works as before:
- [ ] 7. Given a good tool that is free, when a member borrows it, then the loan is made, due 14 days after the day it is borrowed. Test: the existing `Assert_a_loan_is_due_in_14_days`.
- [ ] 8. Given a shed file that cannot be read as a shed, when it is loaded, then loading it is refused with an error. Test: the existing `Assert_a_broken_file_is_refused`.
