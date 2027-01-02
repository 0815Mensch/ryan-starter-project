# Opening hours

## Description
A member cannot tell from the tool library whether it is open, so they may set off and find it closed. The library gets to know its opening hours: `OpeningHours.Parse` reads them from a text with one opening day per line, such as `Mon 09:00-17:00`, and `IsOpen` then tells whether the library is open on a given day of the week at a given time.

What is read from two lines for the same day, or from a closing time that is not after the opening time, is not defined. Lending and returning do not ask for the opening hours.

## Acceptance criteria

### Open and closed
- [x] 1. Given the line `Mon 09:00-17:00`, when the library is asked about Monday at 09:00, then it is open.
- [x] 2. Given the line `Mon 09:00-17:00`, when the library is asked about Monday at a time after 09:00 and before 17:00, then it is open.
- [x] 3. Given a line for a day, when the library is asked about that day at its closing time, then it is closed.
- [x] 4. Given a line for a day, when the library is asked about that day at a time after its closing time, then it is closed.
- [x] 5. Given a line for a day, when the library is asked about that day at a time before its opening time, then it is closed.
- [x] 6. Given a day without a line, when the library is asked about that day at any time, then it is closed.
- [x] 11. Given a line for each of the seven day names, in any order, when the library is asked about each day at a time from its opening time and before its closing time, then it is open.
- [x] 12. Given lines that are not in the order of the week, when the text is read, then each day has the opening hours of its own line.
- [x] 13. Given a line with the opening time `00:00` and the closing time `23:59`, when the library is asked about that day, then it is open from 00:00 up to, but not at, 23:59: these are the earliest and the latest time a line can hold.

### Lines and line breaks
- [x] 7. Given lines that end with CR LF, when they are read, then the opening hours are the same as for the same lines ending with LF.
- [x] 8. Given the text ends with exactly one line break after the last opening day, when the text is read, then it starts no further line: the opening hours are the same as without that line break.
- [x] 14. Given a text in which some lines end with CR LF and others with LF, when it is read, then each line's ending is read on its own: the opening hours are the same as for the same lines all ending with LF.
- [x] 15. Given the empty text, when it is read, then it has no line and no opening day: the library is closed all week.

### Lines that are not an opening day
- [x] 9. Given a line that is not an opening day, when the text is read, then `Parse` throws a `FormatException` whose message holds `line <n>`, where `<n>` is the number of that line counted from 1.
- [x] 10. Given an empty line between two lines, when the text is read, then `Parse` throws a `FormatException` whose message holds `line <n>`, where `<n>` is the number of the empty line counted from 1, so an empty line is counted like every other line.
- [x] 16. Given a line, when the text is read, then it is an opening day only if it is exactly this: one of the day names `Mon`, `Tue`, `Wed`, `Thu`, `Fri`, `Sat` and `Sun` (for Monday to Sunday), one space, the opening time, `-` and the closing time, each time with two digits for the hour, `:` and two digits for the minute on the 24-hour clock. A line that differs in anything, such as another case, another day name, a further space or a time that does not exist like `24:00`, is not an opening day, as in criterion 9.
- [x] 17. Given a CR without an LF after it, when the text is read, then it ends no line, as only CR LF and LF do: it stays in its line, which is therefore not an opening day, as in criterion 9.
- [x] 18. Given two line breaks after the last line, when the text is read, then only the first starts no further line: the line between the two is an empty line and not an opening day, as in criterion 9.
- [x] 19. Given a text that is only a line break, when it is read, then it has one line, an empty one: `Parse` throws a `FormatException` whose message holds `line 1`.
- [x] 20. Given more than one line that is not an opening day, when the text is read, then the message holds the number of the first of them only.
