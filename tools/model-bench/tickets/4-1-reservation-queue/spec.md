# Reservation queue

## Description
Today a tool takes one reservation, and that reservation blocks the tool until its member borrows it or it is cancelled, however long that takes. Members shall be able to queue for a tool, and a member who does not collect a returned tool in time shall lose their place, so that a forgotten reservation does not block the others.

## Scope

In scope:
- A queue of reservations for each tool, in the order they were made
- 3 days to collect the tool after it is returned
- `TryGetHolder` of `ReservationBook` takes the day: `bool TryGetHolder(string toolId, DateOnly today, out string memberId)` gives the first member in the tool's queue on that day

Out of scope:
- How long the next member has when the first place is cancelled while its days are running
- Which place `Cancel` removes when the first has run out and nobody has asked about the tool since
- What `ReservationBook.All` shows of places that have run out
- Whether a return made on `LoanRegister` directly, not at the return desk, starts the days
- Changing how `LoanRegister`, `ReservationBook` and `ReturnDesk` are created: their constructors stay
- Changing `ReservationBook.Cancel(string toolId)`: its signature stays

Words used in the criteria:
- A place is one member's reservation in a tool's queue. The first is the member whose place is first in that queue on the day in question: the member `TryGetHolder` gives for that day.
- Members are waiting for a tool when its queue has at least one place.
- A place leaves the queue when its member borrows the tool, when it is cancelled, or when it runs out. It runs out when its days to collect have passed without its member borrowing the tool.
- A return at the desk is a `Return` on `ReturnDesk` that gives `ReturnResult.Returned`. Day R is the day given to it.
- A member may borrow a tool on a day when `Borrow` on `LoanRegister` with that day gives `BorrowResult.Borrowed`.
- A tool is on the shelf when it is not on loan.

Changed behaviour:
- Until now a tool had one reservation, and a second member who reserved it got `ReserveResult.AlreadyReserved`. Criterion 1 replaces that. The tests `Assert_a_second_reservation_is_refused` and `Assert_a_refused_second_reservation_keeps_the_first_holder` state the old rule and change with it.
- Until now a reservation never ended by itself. Criteria 8 to 17 replace that.

Assumptions:
- The order of a queue is the order of the `Reserve` calls, not the order of the days given to them.
- The days given for one tool never go back: no call names a day before the day of an earlier call for that tool. What happens otherwise is not specified.
- The first member has 4 days in all, the day of the return and the 3 days after it. Every later member has 3 days. This is as the ticket states it, and no mistake to even out.
- Once every place of a tool has run out, nobody is waiting for it and the days its return started are over. A reservation made after that is one for a tool on the shelf that nobody is waiting for (criterion 17).
- A `Return` on `ReturnDesk` that gives `ReturnResult.NotOnLoan` is no return: it starts no days and no place runs out because of it.
- `Borrow` keeps the order of its checks: a tool on loan gives `BorrowResult.ToolOnLoan` to everyone, also to the first member, who keeps their place.
- A `Cancel` for a tool with no place in its queue does nothing, as before.

## Acceptance criteria

Joining the queue:
- [ ] 1. Given a tool somebody has reserved, when another member reserves it, then the result is `ReserveResult.Reserved`. (ticket criterion 1)
- [ ] 2. Given a tool somebody has reserved, when another member reserves it, then they join the end of that tool's queue: they become the first only after every place before theirs has left the queue, in the order the reservations were made. (ticket criterion 1)
- [ ] 3. Given a member anywhere in a tool's queue, first or not, when they reserve it again, then the result is `ReserveResult.AlreadyReserved` and the queue is as it was. (ticket criterion 2)

Borrowing from a queue:
- [ ] 4. Given a queue for a tool that is not on loan, when its first member borrows the tool, then the result is `BorrowResult.Borrowed`. (ticket criterion 3)
- [ ] 5. Given a queue for a tool that is not on loan, when any other member borrows the tool, whether they are later in the queue or not in it, then the result is `BorrowResult.ToolReserved` and the queue is as it was. (ticket criterion 3)
- [ ] 6. Given a queue of several members, when the first member borrows the tool, then only their place leaves the queue: the others keep their order and the member who was second is the first. (ticket criterion 4)

Days to collect:
- [ ] 7. Given members are waiting for a tool, when it is returned at the return desk on day R, then the member whose place is first in the queue is the first, and may borrow the tool, on R and on each of the 3 days after it, up to and including R+3. (ticket criterion 5)
- [ ] 8. Given that first member has not borrowed the tool by the end of R+3, then from R+4 their place is gone: they are not the first, and while another member is the first their borrowing gives `BorrowResult.ToolReserved`. (ticket criterion 5)
- [ ] 9. Given a place ran out on day R+3, then the next member in the queue is the first and may borrow the tool on the 3 days that follow, R+4 to R+6, and their place is gone from R+7. (ticket criterion 6)
- [ ] 10. Given that place ran out too, then the member after them has R+7 to R+9, and so on: each member has the 3 days after the day on which the place before theirs ran out. (ticket criterion 6)
- [ ] 11. Given a member who joined the queue after the return, while at least one place was still in it, then criteria 9 and 10 hold for them as for a member who joined before the return: their 3 days follow the day on which the place before theirs ran out. (ticket criterion 6)
- [ ] 12. Given nobody asked about the tool on the days between, then the first on a day is the same as if somebody had asked on every day since the return: with three members waiting at a return on day R and nothing done since, the third is the first on R+7, R+8 and R+9. (ticket criterion 6)
- [ ] 13. Given three members waiting at a return on day R and nothing done until the second borrows the tool on R+5, then only the third is left in the queue and is the first after the next return. (ticket criterion 6)
- [ ] 14. Given every place of a tool has run out, then `TryGetHolder` gives `false` for it. (ticket criterion 7)
- [ ] 15. Given every place of a tool has run out, then any member may borrow the tool, also a member whose place ran out. (ticket criterion 7)
- [ ] 16. Given a member whose place ran out while other places are still in the queue, when they reserve the tool again, then the result is `ReserveResult.Reserved` and they are at the end of the queue, behind every place still in it, with the days criterion 11 gives them. (ticket criterion 8)
- [ ] 17. Given every place of a tool has run out, when a member reserves the tool, whether their own place ran out or they were never in the queue, then the result is `ReserveResult.Reserved`, they are the first, and their place holds as criterion 21 says. (ticket criteria 7, 8 and 9)

When the days run:
- [ ] 18. Given members are waiting for a tool that is on loan, then no place runs out, however many days pass, until the tool is returned at the return desk. (ticket criterion 9)
- [ ] 19. Given the first member borrowed the tool while others were waiting, whether or not their days were running, when the tool is returned at the desk on day R2, then the days start anew from R2 and not from the earlier return: the member whose place is then first in the queue is the first, and may borrow the tool, on R2 and on each of the 3 days after it, up to and including R2+3. (ticket criteria 5 and 9)
- [ ] 20. Given that return on day R2, then criteria 8 to 13 hold with R2 in place of R: the next member has R2+4 to R2+6, the one after them R2+7 to R2+9, and so on. (ticket criteria 6 and 9)
- [ ] 21. Given a tool on the shelf that nobody is waiting for, when a member reserves it, then their place holds until they borrow the tool or it is cancelled: however many days pass, they are the first and only they may borrow the tool. (ticket criterion 9)
- [ ] 22. Given a tool that was returned at the desk while nobody was waiting for it, when a member reserves it afterwards, then that return starts no days for them: their place holds as criterion 21 says. (ticket criterion 9)
- [ ] 23. Given members joined the queue behind a place that holds as criterion 21 says, then no place in that queue runs out, whichever of them is the first, until a return at the desk while members are waiting. (ticket criterion 9)
- [ ] 24. Given members are waiting for two tools, when one of them is returned at the desk, then days start only in that tool's queue: no place in the other tool's queue runs out. (ticket criterion 9)

Cancel:
- [ ] 25. Given a queue of several members, when `Cancel` is called for the tool, then its first place leaves the queue and the next member is the first; the others keep their order. (ticket criterion 10)
- [ ] 26. Given a queue of one member for a tool on the shelf, when `Cancel` is called for the tool, then `TryGetHolder` gives `false` for it and any member may borrow it. (ticket criterion 10)

Still as before:
- [ ] 27. Given a tool the catalogue does not know, when a member reserves it, then the result is `ReserveResult.ToolUnknown` (test `Assert_an_unknown_tool_cannot_be_reserved`).
- [ ] 28. Given a member the member list does not know, when they reserve a tool, then the result is `ReserveResult.MemberUnknown` (test `Assert_an_unknown_member_cannot_reserve`).
- [ ] 29. Given a tool returned late at the return desk, then its member is charged the late fee as before, whether or not members are waiting for the tool (test `Assert_a_late_return_is_charged`).
