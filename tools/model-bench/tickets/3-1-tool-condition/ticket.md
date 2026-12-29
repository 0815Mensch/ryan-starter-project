## Story
As a keeper of the tool library, I want a damaged tool to be refused when a member borrows it, so that no member takes a broken tool home.

## In scope
- A condition for each tool: `Good`, `Worn` or `Damaged`, in the enum `ToolCondition`
- `Tool` takes the condition as a third parameter, `Condition`; it is `Good` when left out
- The shed file (`ShedStore`) keeps each tool's condition: a tool read back has the condition it was saved with
- A shed file written before conditions existed loads every tool as `Good`
- Borrowing a damaged tool is refused with the new `BorrowResult.ToolDamaged`, and no loan is made
- Borrowing a worn tool works as before

## Out of scope
- Which refusal is given when a damaged tool is also on loan or reserved, or when the member is unknown
- Reserving a damaged tool
- Changing a tool's condition after it is made, and any way for a keeper to record one
- Returns, late fees and reports for damaged tools

## Acceptance criteria
- [ ] Given tools saved with each of the three conditions, when the shed is loaded again, then each tool has the condition it was saved with.
- [ ] Given a shed file written before conditions existed, when it is loaded, then its tools are `Good`.
- [ ] Given a damaged tool that is free, when a member borrows it, then the refusal is `BorrowResult.ToolDamaged` and no loan is made.
- [ ] Given a worn tool that is free, when a member borrows it, then the loan is made.
