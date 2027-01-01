# Reminders for overdue tools

## Description

Members keep tools past their due day, and nothing tells them, so the tools do not come back. The tool library gets a reminder service: given the loans and today's date, it sends one reminder for each overdue loan through a reminder channel. It tries again when the channel fails, and it does not remind twice for the same loan.

## Scope

In scope:

- A public `interface IReminderChannel` in the namespace `Toolshed` with `bool TrySend(string memberId, string toolId)`: it sends one reminder and gives `false` if it could not
- A public class `ReminderService`, created with `new ReminderService(IReminderChannel channel)`
- Its method `void SendOverdue(IEnumerable<Loan> loans, DateOnly today)`, which sends the reminders for the overdue loans among `loans`: the open loans whose due day is before `today`

Out of scope:

- A real channel, such as mail
- Remembering sent reminders after the program ends, or sharing them between two services
- A channel that throws
- The order of the reminders
- The same loan listed twice in one call

Assumptions:

- `ReminderService` is in the namespace `Toolshed` too, like `Loan`.
- A try is one call of `TrySend`. A reminder is sent when `TrySend` gives `true`.
- After a failed try the next try follows at once, with no wait between them.
- "Today" is only the `today` that `SendOverdue` is given: the service reads no clock.
- A loan in a later call is the same loan as one in an earlier call when its tool id, member id and borrow day are the same. The project's loans fit this: a tool has one open loan at a time, and a reminder comes only after the due day, so a later loan of the same tool has a later borrow day.

## Acceptance criteria

- [ ] 1. Given an open loan whose due day is before `today`, when `SendOverdue` is called with it and the channel gives `true`, then the channel was asked once, with the loan's member id and tool id.
- [ ] 2. Given an open loan whose due day is `today` or later, when `SendOverdue` is called with it, then the channel is not asked for it.
- [ ] 3. Given a returned loan whose due day is before `today`, when `SendOverdue` is called with it, then the channel is not asked for it.
- [ ] 4. Given a reminder was sent for a loan, when `SendOverdue` is called again on the same service with that loan, still overdue, then the channel is not asked for it again.
- [ ] 5. Given the channel gives `false` for a loan and then `true` on the second or the third try, when `SendOverdue` is called once, then the tries for that loan end in that call with the one that gave `true`: 2 or 3 tries.
- [ ] 6. Given the channel gives `false` on every try for a loan, when `SendOverdue` is called once, then the channel is asked exactly 3 times for that loan in that call.
- [ ] 7. Given all 3 tries for a loan failed in one call, when `SendOverdue` is called again on the same service with that loan, still overdue, and the channel gives `false` on every try again, then the channel is asked exactly 3 more times for that loan in that call.
- [ ] 8. Given a reminder was sent for a loan, the loan was returned and the same member borrowed the tool again on a later day, when `SendOverdue` is called on the same service with the new loan, overdue, then the channel is asked to send a reminder for the new loan, with its member id and tool id.
- [ ] 9. Given a reminder was sent for a loan, the loan was returned and another member borrowed the tool on a later day, when `SendOverdue` is called on the same service with the new loan, overdue, then the channel is asked to send a reminder for the new loan, with its member id and tool id.
- [ ] 10. Given several overdue loans in one call and the channel gives `false` on every try for one of them, when `SendOverdue` is called, then a reminder is still sent for each of the others in that call.
