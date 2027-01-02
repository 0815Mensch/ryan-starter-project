# Reservation queue

## Description
Before, a tool took one reservation, and it blocked the tool until its member borrowed it or it was cancelled, however long that took. Now members queue for a tool, in the order they reserved, and a member who does not collect a returned tool in time loses their place, so that a forgotten reservation does not block the others. `TryGetHolder` of `ReservationBook` takes the day, `TryGetHolder(string toolId, DateOnly today, out string memberId)`, and gives the first member in the tool's queue on that day.

Words used in the criteria:
- A place is one member's reservation in a tool's queue. The first is the member whose place is first in that queue on the day in question: the member `TryGetHolder` gives for that day.
- Members are waiting for a tool when its queue has at least one place.
- A place leaves the queue when its member borrows the tool, when it is cancelled, or when it runs out. It runs out when its days to collect have passed without its member borrowing the tool.
- A return at the desk is a `Return` on `ReturnDesk` that gives `ReturnResult.Returned`. Day R is the day given to it.
- A member may borrow a tool on a day when `Borrow` on `LoanRegister` with that day gives `BorrowResult.Borrowed`.
- A tool is on the shelf when it is not on loan.

By criteria 7 and 9 the first member has 4 days in all, the day of the return and the 3 days after it, and every later member has 3 days. This is as the ticket states it, and no mistake to even out.

The criteria hold while the days given for one tool never go back: no call names a day before the day of an earlier call for that tool. What happens otherwise is not specified.

Also not specified:
- How long the next member has when the first place is cancelled while its days are running
- Which place `Cancel` removes when the first has run out and nobody has asked about the tool since
- What `ReservationBook.All` shows of places that have run out
- Whether a return made on `LoanRegister` directly, not at the return desk, starts the days

## Acceptance criteria

### Joining the queue
- [x] 1. Given a tool somebody has reserved, when another member reserves it, then the result is `ReserveResult.Reserved`. (ticket criterion 1)
- [x] 2. Given a tool somebody has reserved, when another member reserves it, then they join the end of that tool's queue: they become the first only after every place before theirs has left the queue, in the order the reservations were made. (ticket criterion 1)
- [x] 3. Given a member anywhere in a tool's queue, first or not, when they reserve it again, then the result is `ReserveResult.AlreadyReserved` and the queue is as it was. (ticket criterion 2)
- [x] 30. Given members reserve a tool, then their order in the queue is the order in which they reserved, not the order of the days given to the reservations: members who reserve on the same day queue in the order they reserved.

### Borrowing from a queue
- [x] 4. Given a queue for a tool that is not on loan, when its first member borrows the tool, then the result is `BorrowResult.Borrowed`. (ticket criterion 3)
- [x] 5. Given a queue for a tool that is not on loan, when any other member borrows the tool, whether they are later in the queue or not in it, then the result is `BorrowResult.ToolReserved` and the queue is as it was. (ticket criterion 3)
- [x] 6. Given a queue of several members, when the first member borrows the tool, then only their place leaves the queue: the others keep their order and the member who was second is the first. (ticket criterion 4)
- [x] 32. Given members are waiting for a tool that is on loan, when any member borrows it, also the first, then the result is `BorrowResult.ToolOnLoan` and the queue is as it was: the first keeps their place.

### Days to collect
- [x] 7. Given members are waiting for a tool, when it is returned at the return desk on day R, then the member whose place is first in the queue is the first, and may borrow the tool, on R and on each of the 3 days after it, up to and including R+3. (ticket criterion 5)
- [x] 8. Given that first member has not borrowed the tool by the end of R+3, then from R+4 their place is gone: they are not the first, and while another member is the first their borrowing gives `BorrowResult.ToolReserved`. (ticket criterion 5)
- [x] 9. Given a place ran out on day R+3, then the next member in the queue is the first and may borrow the tool on the 3 days that follow, R+4 to R+6, and their place is gone from R+7. (ticket criterion 6)
- [x] 10. Given that place ran out too, then the member after them has R+7 to R+9, and so on: each member has the 3 days after the day on which the place before theirs ran out. (ticket criterion 6)
- [x] 11. Given a member who joined the queue after the return, while at least one place was still in it, then criteria 9 and 10 hold for them as for a member who joined before the return: their 3 days follow the day on which the place before theirs ran out. (ticket criterion 6)
- [x] 12. Given nobody asked about the tool on the days between, then the first on a day is the same as if somebody had asked on every day since the return: with three members waiting at a return on day R and nothing done since, the third is the first on R+7, R+8 and R+9. (ticket criterion 6)
- [x] 13. Given three members waiting at a return on day R and nothing done until the second borrows the tool on R+5, then only the third is left in the queue and is the first after the next return. (ticket criterion 6)
- [x] 14. Given every place of a tool has run out, then `TryGetHolder` gives `false` for it. (ticket criterion 7)
- [x] 15. Given every place of a tool has run out, then any member may borrow the tool, also a member whose place ran out. (ticket criterion 7)
- [x] 16. Given a member whose place ran out while other places are still in the queue, when they reserve the tool again, then the result is `ReserveResult.Reserved` and they are at the end of the queue, behind every place still in it, with the days criterion 11 gives them. (ticket criterion 8)
- [x] 17. Given every place of a tool has run out, when a member reserves the tool, whether their own place ran out or they were never in the queue, then the result is `ReserveResult.Reserved`, they are the first, and their place holds as criterion 21 says. (ticket criteria 7, 8 and 9)

### When the days run
- [x] 18. Given members are waiting for a tool that is on loan, then no place runs out, however many days pass, until the tool is returned at the return desk. (ticket criterion 9)
- [x] 19. Given the first member borrowed the tool while others were waiting, whether or not their days were running, when the tool is returned at the desk on day R2, then the days start anew from R2 and not from the earlier return: the member whose place is then first in the queue is the first, and may borrow the tool, on R2 and on each of the 3 days after it, up to and including R2+3. (ticket criteria 5 and 9)
- [x] 20. Given that return on day R2, then criteria 8 to 13 hold with R2 in place of R: the next member has R2+4 to R2+6, the one after them R2+7 to R2+9, and so on. (ticket criteria 6 and 9)
- [x] 21. Given a tool on the shelf that nobody is waiting for, when a member reserves it, then their place holds until they borrow the tool or it is cancelled: however many days pass, they are the first and only they may borrow the tool. (ticket criterion 9)
- [x] 22. Given a tool that was returned at the desk while nobody was waiting for it, when a member reserves it afterwards, then that return starts no days for them: their place holds as criterion 21 says. (ticket criterion 9)
- [x] 23. Given members joined the queue behind a place that holds as criterion 21 says, then no place in that queue runs out, whichever of them is the first, until a return at the desk while members are waiting. (ticket criterion 9)
- [x] 24. Given members are waiting for two tools, when one of them is returned at the desk, then days start only in that tool's queue: no place in the other tool's queue runs out. (ticket criterion 9)
- [x] 31. Given a tool that is not on loan, when `Return` on `ReturnDesk` is called for it, then the result is `ReturnResult.NotOnLoan`, which is no return at the desk: it starts no days and no place runs out because of it.

### Cancel
- [x] 25. Given a queue of several members, when `Cancel` is called for the tool, then its first place leaves the queue and the next member is the first; the others keep their order. (ticket criterion 10)
- [x] 26. Given a queue of one member for a tool on the shelf, when `Cancel` is called for the tool, then `TryGetHolder` gives `false` for it and any member may borrow it. (ticket criterion 10)
- [x] 33. Given a tool with no place in its queue, when `Cancel` is called for it, then nothing changes: a member who reserves the tool afterwards gets `ReserveResult.Reserved` and is the first.

### Still as before
- [x] 27. Given a tool the catalogue does not know, when a member reserves it, then the result is `ReserveResult.ToolUnknown` (test `Assert_an_unknown_tool_cannot_be_reserved`).
- [x] 28. Given a member the member list does not know, when they reserve a tool, then the result is `ReserveResult.MemberUnknown` (test `Assert_an_unknown_member_cannot_reserve`).
- [x] 29. Given a tool returned late at the return desk, then its member is charged the late fee as before, whether or not members are waiting for the tool (test `Assert_a_late_return_is_charged`).
