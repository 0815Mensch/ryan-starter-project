## Story
As a keeper of the tool library, I want members to queue for a tool and to lose their place if they do not collect it, so that a forgotten reservation does not block the others.

## In scope
- A queue of reservations for each tool, in the order they were made
- 3 days to collect the tool after it is returned
- `TryGetHolder` of `ReservationBook` takes the day: `bool TryGetHolder(string toolId, DateOnly today, out string memberId)` gives the first member in the tool's queue on that day

## Out of scope
- How long the next member has when the first place is cancelled while its days are running
- Which place `Cancel` removes when the first has run out and nobody has asked about the tool since
- What `ReservationBook.All` shows of places that have run out
- Whether a return made on `LoanRegister` directly, not at the return desk, starts the days
- Changing how `LoanRegister`, `ReservationBook` and `ReturnDesk` are created: their constructors stay
- Changing `ReservationBook.Cancel(string toolId)`: its signature stays

## Acceptance criteria
- [ ] Given a tool somebody has reserved, when another member reserves it, then the result is `ReserveResult.Reserved` and they join the end of that tool's queue.
- [ ] Given a member anywhere in a tool's queue, when they reserve it again, then the result is `ReserveResult.AlreadyReserved`.
- [ ] Given a queue for a tool that is not on loan, then only its first member can borrow the tool and anyone else gets `BorrowResult.ToolReserved`.
- [ ] Given the first member borrows the tool, then only their place leaves the queue: the others keep their order.
- [ ] Given members are waiting, when the tool is returned at the return desk on day R, then the first may borrow it on R and on the 3 days after it, up to and including R+3. From R+4 their place is gone.
- [ ] Given a place ran out on day R+3, then the next member has the 3 days that follow, R+4 to R+6, the one after them R+7 to R+9, and so on, also for members who joined after the return and also when nobody asked about the tool in between.
- [ ] Given every place has run out, then `TryGetHolder` gives `false` and anyone may borrow the tool.
- [ ] Given a member whose place ran out, when they reserve the tool again, then the result is `ReserveResult.Reserved` and they are at the end of the queue.
- [ ] Days only start with a return at the desk while members are waiting, and only for that tool. So no place runs out while the tool is still on loan, and a reservation made for a tool on the shelf that nobody is waiting for holds until its member borrows the tool or it is cancelled.
- [ ] Given a queue, when `Cancel` is called for the tool, then its first place leaves the queue and the next member is first.
