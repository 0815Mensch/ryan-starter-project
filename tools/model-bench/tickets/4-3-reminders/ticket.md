## Story
As a keeper of the tool library, I want members to be reminded of overdue tools, so that the tools come back.

## In scope
- A public `interface IReminderChannel` in the namespace `Toolshed` with `bool TrySend(string memberId, string toolId)`: it sends one reminder and gives `false` if it could not
- A public class `ReminderService`, created with `new ReminderService(IReminderChannel channel)`
- Its method `void SendOverdue(IEnumerable<Loan> loans, DateOnly today)`, which sends the reminders for the overdue loans among `loans`: the open loans whose due day is before `today`

## Out of scope
- A real channel, such as mail
- Remembering sent reminders after the program ends, or sharing them between two services
- A channel that throws
- The order of the reminders
- The same loan listed twice in one call

## Acceptance criteria
- [ ] Given an overdue loan, when `SendOverdue` is called, then the channel is asked to send a reminder with the loan's member id and tool id.
- [ ] Given a loan that is due today or later, or a returned loan, then nothing is sent for it.
- [ ] Given a reminder was sent for a loan, then later calls on the same service send nothing more for that loan.
- [ ] Given `TrySend` gives `false`, then it is tried again in the same call until it works, at most 3 tries for each loan.
- [ ] Given all 3 tries failed, then the next call tries that loan again, again at most 3 times.
- [ ] Given a reminded loan was returned and the tool was borrowed again on a later day, when the new loan is overdue, then it is reminded too, also for the same member.
