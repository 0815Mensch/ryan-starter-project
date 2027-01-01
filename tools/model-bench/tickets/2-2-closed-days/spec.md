# Closed days

## Description
A loan can be due on a day of the week on which the tool library is closed, and then the member cannot bring the tool back on its due date. A new function works out a due date that never falls on a closed day: it counts the loan's days from the borrow day and, if the day it reaches is closed, moves on to the first open day after it.

## Scope
In scope:
- A new public static class `LoanDates` in the `Toolshed` project, with the function `public static DateOnly DueDate(DateOnly borrowed, int days, IReadOnlySet<DayOfWeek> closedDays)`.
- `closedDays` holds the days of the week on which the library is closed.
- `days` counts calendar days, closed ones included: closed days between `borrowed` and the day `days` days after it do not make the loan longer.

Out of scope:
- Using the function for loans: `LoanRegister` keeps setting due dates as it does now.
- Holidays and other single closed dates.
- A negative number of days: what `DueDate` does with it is not defined.

Assumptions:
- No day before the day `days` days after `borrowed` is checked against `closedDays`. Whether `borrowed` itself is a closed day does not matter, unless `days` is 0 and it is that day.
- An empty `closedDays` means the library is open every day.
- `closedDays` is never null: the parameter is not nullable.

## Acceptance criteria
- [ ] 1. Given the day `days` days after `borrowed` is open, when `DueDate` is called, then it returns that day.
- [ ] 2. Given the day `days` days after `borrowed` is closed and the day after it is open, when `DueDate` is called, then it returns the day after it.
- [ ] 3. Given the day `days` days after `borrowed` is the first of several closed days that follow each other, also ones that go on into the next week (such as Saturday, Sunday and Monday), when `DueDate` is called, then it returns the first open day after all of them.
- [ ] 4. Given `closedDays` holds all 7 days of the week, when `DueDate` is called, then it throws an `ArgumentException` whose `ParamName` is `closedDays`.
