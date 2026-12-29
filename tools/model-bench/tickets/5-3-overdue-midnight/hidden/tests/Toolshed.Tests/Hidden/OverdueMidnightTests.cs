namespace Toolshed.Tests.Hidden;

public class OverdueMidnightTests
{
    private const int TwoHoursEastOfUtc = 2;
    private const int FiveHoursWestOfUtc = -5;
    private const int DueDay = 0;
    private const int DayAfterDue = 1;
    private const int Midnight = 0;
    private const int JustBeforeMidnight = 1439;

    private static readonly DateOnly Due = new DateOnly(year: 2026, month: 3, day: 16);

    private static readonly DateOnly SummerDue = new DateOnly(year: 2026, month: 7, day: 16);

    private static readonly Loan OpenLoan = new Loan(
        ToolId: "drill-1",
        MemberId: "member-1",
        Borrowed: Due.AddDays(-LoanRegister.LoanDays),
        Due: Due,
        State: new ReturnState.Open());

    [Theory]
    [InlineData(TwoHoursEastOfUtc, Midnight)]
    [InlineData(TwoHoursEastOfUtc, JustBeforeMidnight)]
    [InlineData(FiveHoursWestOfUtc, Midnight)]
    [InlineData(FiveHoursWestOfUtc, JustBeforeMidnight)]
    public void Assert_a_loan_is_not_overdue_on_its_due_day(int offsetHours, int minuteOfDay)
    {
        OverdueList overdue = new OverdueList(CreateClock(DueDay, minuteOfDay, offsetHours));

        IReadOnlyList<Loan> result = overdue.Of([OpenLoan]);

        Assert.Empty(result);
    }

    [Theory]
    [InlineData(TwoHoursEastOfUtc, Midnight)]
    [InlineData(TwoHoursEastOfUtc, JustBeforeMidnight)]
    [InlineData(FiveHoursWestOfUtc, Midnight)]
    [InlineData(FiveHoursWestOfUtc, JustBeforeMidnight)]
    public void Assert_a_loan_is_overdue_the_day_after_it_was_due(int offsetHours, int minuteOfDay)
    {
        OverdueList overdue = new OverdueList(CreateClock(DayAfterDue, minuteOfDay, offsetHours));

        IReadOnlyList<Loan> result = overdue.Of([OpenLoan]);

        Assert.Equal([OpenLoan], result);
    }

    [Fact]
    public void Assert_summer_time_counts()
    {
        Loan loan = OpenLoan with { Due = SummerDue };
        DateTimeOffset halfAnHourIntoTheNextDay = new DateTimeOffset(
            year: 2026, month: 7, day: 16, hour: 22, minute: 30, second: 0, offset: TimeSpan.Zero);
        OverdueList overdue = new OverdueList(new MockClock(halfAnHourIntoTheNextDay, CreateZoneWithSummerTime()));

        IReadOnlyList<Loan> result = overdue.Of([loan]);

        Assert.Equal([loan], result);
    }

    private static TimeZoneInfo CreateZoneWithSummerTime()
    {
        DateTime twoOClock = new DateTime(
            year: 1, month: 1, day: 1, hour: 2, minute: 0, second: 0, DateTimeKind.Unspecified);
        TimeZoneInfo.AdjustmentRule summerTime = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            dateStart: DateTime.MinValue.Date,
            dateEnd: DateTime.MaxValue.Date,
            daylightDelta: TimeSpan.FromHours(1),
            daylightTransitionStart: TimeZoneInfo.TransitionTime.CreateFixedDateRule(twoOClock, month: 3, day: 29),
            daylightTransitionEnd: TimeZoneInfo.TransitionTime.CreateFixedDateRule(twoOClock, month: 10, day: 25));
        return TimeZoneInfo.CreateCustomTimeZone(
            "summer", TimeSpan.FromHours(1), "Shed", "Shed", "Shed summer time", [summerTime]);
    }

    private static MockClock CreateClock(int daysAfterDue, int minuteOfDay, int offsetHours)
    {
        TimeSpan offset = TimeSpan.FromHours(offsetHours);
        DateTime localTime = Due.AddDays(daysAfterDue).ToDateTime(TimeOnly.MinValue).AddMinutes(minuteOfDay);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("shed", offset, "Shed", "Shed");
        return new MockClock(new DateTimeOffset(localTime, offset).ToUniversalTime(), zone);
    }

    private sealed class MockClock(DateTimeOffset utcNow, TimeZoneInfo zone) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;

        public override TimeZoneInfo LocalTimeZone => zone;
    }
}
