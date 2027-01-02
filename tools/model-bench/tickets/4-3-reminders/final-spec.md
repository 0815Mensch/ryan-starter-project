# Reminders for overdue tools

## Description

Members keep tools past their due day, and nothing tells them, so the tools do not come back. The tool library has a reminder service for this: `ReminderService.SendOverdue` is given the loans and today's date and sends one reminder for each overdue loan through an `IReminderChannel`; both types are public in the namespace `Toolshed`. One call of the channel's `TrySend` is one try, and the reminder is sent when it gives `true`. The service tries again when `TrySend` gives `false`, and it does not remind twice for the same loan. What happens with a channel that throws, or with a loan listed twice in one call, is not specified. It keeps the sent reminders in its own memory only, so a new service starts with none.

## Acceptance criteria

### Which loans are reminded

- [x] 1. Given an open loan whose due day is before `today`, when `SendOverdue` is called with it and the channel gives `true`, then the channel was asked once, with the loan's member id and tool id.
- [x] 2. Given an open loan whose due day is `today` or later, when `SendOverdue` is called with it, then the channel is not asked for it.
- [x] 3. Given a returned loan whose due day is before `today`, when `SendOverdue` is called with it, then the channel is not asked for it.
- [x] 13. Given an open loan whose due day is before the given `today` but after the day on the computer's clock, when `SendOverdue` is called with it, then the channel is asked to send a reminder for it: the service reads no clock, only the given `today` counts.

### One reminder for each loan

- [x] 4. Given a reminder was sent for a loan, when `SendOverdue` is called again on the same service with that loan, still overdue, then the channel is not asked for it again.
- [x] 8. Given a reminder was sent for a loan, the loan was returned and the same member borrowed the tool again on a later day, when `SendOverdue` is called on the same service with the new loan, overdue, then the channel is asked to send a reminder for the new loan, with its member id and tool id.
- [x] 9. Given a reminder was sent for a loan, the loan was returned and another member borrowed the tool on a later day, when `SendOverdue` is called on the same service with the new loan, overdue, then the channel is asked to send a reminder for the new loan, with its member id and tool id.
- [x] 14. Given a reminder was sent for a loan, when `SendOverdue` is called again on the same service with a loan that has the same tool id, member id and borrow day but another due day, overdue, then the channel is not asked for it: these three make it the same loan.
- [x] 15. Given a reminder was sent for a loan, when `SendOverdue` is called on the same service with an overdue loan of another member that has the same tool id and borrow day, then the channel is asked to send a reminder for it, with its member id and tool id.
- [x] 16. Given a reminder was sent for a loan, when `SendOverdue` is called on the same service with an overdue loan of another tool that has the same member id and borrow day, then the channel is asked to send a reminder for it, with its member id and tool id.

### Tries when the channel fails

- [x] 5. Given the channel gives `false` for a loan and then `true` on the second or the third try, when `SendOverdue` is called once, then the tries for that loan end in that call with the one that gave `true`: 2 or 3 tries.
- [x] 6. Given the channel gives `false` on every try for a loan, when `SendOverdue` is called once, then the channel is asked exactly 3 times for that loan in that call.
- [x] 7. Given all 3 tries for a loan failed in one call, when `SendOverdue` is called again on the same service with that loan, still overdue, and the channel gives `false` on every try again, then the channel is asked exactly 3 more times for that loan in that call.
- [x] 10. Given several overdue loans in one call and the channel gives `false` on every try for one of them, when `SendOverdue` is called, then a reminder is still sent for each of the others in that call.
- [x] 11. Given the channel gives `false` for a loan and then `true` on a later try, when `SendOverdue` is called again on the same service with that loan, still overdue, then the channel is not asked for it again: the reminder was sent by the try that gave `true`.
- [x] 12. Given the channel gives `false` on the first or the second try for a loan, when `SendOverdue` is called, then the next try for that loan follows at once: the service does not wait, and it asks the channel for no other loan in between.
