# Opening hours

## Description
A member cannot tell from the tool library whether it is open, so they may set off and find it closed. The library gets to know its opening hours: they are read from a text with one opening day per line, such as `Mon 09:00-17:00`, and can then be asked whether the library is open on a given day of the week at a given time.

## Scope
In scope:
- A new public class `OpeningHours` in the `Toolshed` project.
- `static OpeningHours OpeningHours.Parse(string text)`, which reads one opening day per line.
- `bool IsOpen(DayOfWeek day, TimeOnly time)`.
- The day names `Mon`, `Tue`, `Wed`, `Thu`, `Fri`, `Sat` and `Sun`, for Monday to Sunday.

Out of scope:
- Two lines for the same day: what is read from them is not defined.
- A closing time that is not after the opening time: what is read from it is not defined.
- Lending and returning, which do not ask for the opening hours and stay as they are.

Assumptions:
- An opening day is a line of exactly this form: one of the seven day names as written above, one space, the opening time, `-`, the closing time. Both times are on the 24-hour clock with two digits for the hour and two for the minute, from `00:00` to `23:59`. Every line that differs in anything, such as another case, another day name, a further space or a time that does not exist, is a line that is not an opening day (criterion 9).
- Only CR LF and LF end a line. Each line's ending is read on its own, so one text may have both.
- The opening days may come in any order.
- A text without any line, the empty text, has no opening day: the library is closed all week.
- Only one line break after the last line starts no further line. After a second one, the line between the two is an empty line, as in criterion 9.
- A text that is only a line break has one line, an empty one: `Parse` throws with `line 1`.
- With more than one line that is not an opening day, the message names the first of them.

## Acceptance criteria
- [ ] 1. Given the line `Mon 09:00-17:00`, when the library is asked about Monday at 09:00, then it is open.
- [ ] 2. Given the line `Mon 09:00-17:00`, when the library is asked about Monday at a time after 09:00 and before 17:00, then it is open.
- [ ] 3. Given a line for a day, when the library is asked about that day at its closing time, then it is closed.
- [ ] 4. Given a line for a day, when the library is asked about that day at a time after its closing time, then it is closed.
- [ ] 5. Given a line for a day, when the library is asked about that day at a time before its opening time, then it is closed.
- [ ] 6. Given a day without a line, when the library is asked about that day at any time, then it is closed.
- [ ] 7. Given lines that end with CR LF, when they are read, then the opening hours are the same as for the same lines ending with LF.
- [ ] 8. Given the text ends with exactly one line break after the last opening day, when the text is read, then it starts no further line: the opening hours are the same as without that line break.
- [ ] 9. Given a line that is not an opening day, when the text is read, then `Parse` throws a `FormatException` whose message holds `line <n>`, where `<n>` is the number of that line counted from 1.
- [ ] 10. Given an empty line between two lines, when the text is read, then `Parse` throws a `FormatException` whose message holds `line <n>`, where `<n>` is the number of the empty line counted from 1, so an empty line is counted like every other line.
- [ ] 11. Given a line for each of the seven day names, in any order, when the library is asked about each day at a time from its opening time and before its closing time, then it is open.
