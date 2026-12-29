## Story
As a member, I want the tool library to know its opening hours, so that I can tell whether it is open before I set off.

## In scope
- A new public class `OpeningHours` in the `Toolshed` project
- `static OpeningHours OpeningHours.Parse(string text)`, which reads one opening day per line, such as `Mon 09:00-17:00`
- `bool IsOpen(DayOfWeek day, TimeOnly time)`
- The day names `Mon`, `Tue`, `Wed`, `Thu`, `Fri`, `Sat` and `Sun`

## Out of scope
- Two lines for the same day
- A closing time that is not after the opening time
- Lending and returning, which do not ask for the opening hours

## Acceptance criteria
- [ ] Given a line `Mon 09:00-17:00`, then the library is open on Monday from 09:00, 09:00 included, until 17:00.
- [ ] Given a line for a day, then at its closing time and before its opening time the library is closed.
- [ ] Given a day without a line, then the library is closed all that day.
- [ ] Given lines that end with CR LF or with LF, then they are read the same.
- [ ] Given a line break after the last line, then it starts no further line.
- [ ] Given any other line, an empty one between two lines too, then `Parse` throws a `FormatException` whose message holds `line <n>`, where `<n>` is the number of that line counted from 1.
