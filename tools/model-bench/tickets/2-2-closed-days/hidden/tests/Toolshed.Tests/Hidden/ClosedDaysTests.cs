namespace Toolshed.Tests.Hidden;

public class ClosedDaysTests
{
    private const int TwoWeeks = 14;
    private const int DaysToASaturday = 12;

    private static readonly DateOnly Borrowed = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly MondayTwoWeeksLater = new DateOnly(year: 2026, month: 3, day: 16);
    private static readonly DateOnly SundayAfterTheSaturday = new DateOnly(year: 2026, month: 3, day: 15);
    private static readonly DateOnly FridayAfterTheSaturday = new DateOnly(year: 2026, month: 3, day: 20);

    [Fact]
    public void Assert_an_open_day_stays()
    {
        HashSet<DayOfWeek> closed = [DayOfWeek.Saturday, DayOfWeek.Sunday];

        DateOnly due = LoanDates.DueDate(borrowed: Borrowed, days: TwoWeeks, closedDays: closed);

        Assert.Equal(MondayTwoWeeksLater, due);
    }

    [Fact]
    public void Assert_a_closed_day_moves_forward()
    {
        HashSet<DayOfWeek> closed = [DayOfWeek.Saturday];

        DateOnly due = LoanDates.DueDate(borrowed: Borrowed, days: DaysToASaturday, closedDays: closed);

        Assert.Equal(SundayAfterTheSaturday, due);
    }

    [Fact]
    public void Assert_several_closed_days_are_skipped()
    {
        HashSet<DayOfWeek> allButFriday =
        [
            DayOfWeek.Saturday,
            DayOfWeek.Sunday,
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
        ];

        DateOnly due = LoanDates.DueDate(borrowed: Borrowed, days: DaysToASaturday, closedDays: allButFriday);

        Assert.Equal(FridayAfterTheSaturday, due);
    }

    [Fact]
    public void Assert_a_week_without_open_days_is_refused()
    {
        HashSet<DayOfWeek> everyDay = [.. Enum.GetValues<DayOfWeek>()];

        ArgumentException refusal = Assert.ThrowsAny<ArgumentException>(
            () => LoanDates.DueDate(borrowed: Borrowed, days: TwoWeeks, closedDays: everyDay));

        Assert.Equal("closedDays", refusal.ParamName);
    }
}
