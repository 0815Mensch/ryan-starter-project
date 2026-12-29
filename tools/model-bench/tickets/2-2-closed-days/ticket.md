## Story
As a keeper of the tool library, I want no loan to be due on a day we are closed, so that a member can bring the tool back on its due date.

## In scope
- A new public static class `LoanDates` in the `Toolshed` project, with the function `public static DateOnly DueDate(DateOnly borrowed, int days, IReadOnlySet<DayOfWeek> closedDays)`
- `closedDays` holds the days of the week on which the library is closed
- `days` counts calendar days, closed ones included

## Out of scope
- Using the function for loans: `LoanRegister` keeps setting due dates as it does now
- Holidays and other single closed dates
- A negative number of days

## Acceptance criteria
- [ ] Given the day `days` days after `borrowed` is open, then `DueDate` returns that day.
- [ ] Given that day is closed, then `DueDate` returns the first open day after it.
- [ ] Given several closed days follow each other, then all of them are skipped, also into the next week.
- [ ] Given all 7 days of the week are closed, then `DueDate` throws an `ArgumentException` whose `ParamName` is `closedDays`.
