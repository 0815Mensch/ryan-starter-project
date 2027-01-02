# Closed days

## Description
A loan can be due on a day of the week on which the tool library is closed, and then the member cannot bring the tool back on its due date. The function `LoanDates.DueDate(DateOnly borrowed, int days, IReadOnlySet<DayOfWeek> closedDays)` works out a due date that never falls on a closed day: it counts `days` calendar days from the borrow day, closed ones included, and, if the day it reaches is closed, moves on to the first open day after it. `closedDays` holds the days of the week on which the library is closed.

Loans do not use the function yet: the loan register sets due dates as before. Only days of the week can be closed, not holidays or other single dates. What the function does with a negative `days` is not defined, and `closedDays` must not be null.

## Acceptance criteria

### The loan ends on an open day
- [x] 1. Given the day `days` days after `borrowed` is open, when `DueDate` is called, then it returns that day.
- [x] 5. Given `closedDays` is empty, when `DueDate` is called, then it returns the day `days` days after `borrowed`.
- [x] 6. Given the day `days` days after `borrowed` is open and closed days lie between `borrowed` and that day, when `DueDate` is called, then it returns that day.
- [x] 7. Given the day `days` days after `borrowed` is open and `borrowed` itself is a closed day, when `DueDate` is called, then it returns that day.

### The loan ends on a closed day
- [x] 2. Given the day `days` days after `borrowed` is closed and the day after it is open, when `DueDate` is called, then it returns the day after it.
- [x] 3. Given the day `days` days after `borrowed` is the first of several closed days that follow each other, also ones that go on into the next week (such as Saturday, Sunday and Monday), when `DueDate` is called, then it returns the first open day after all of them.
- [x] 8. Given `days` is 0 and `borrowed` is a closed day, when `DueDate` is called, then it returns the first open day after `borrowed`.

### The library is closed all week
- [x] 4. Given `closedDays` holds all 7 days of the week, when `DueDate` is called, then it throws an `ArgumentException` whose `ParamName` is `closedDays`.
