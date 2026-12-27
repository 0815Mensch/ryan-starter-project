namespace Toolshed.Tests;

public class OverdueListTests
{
    private const string DrillId = "drill-1";
    private const string MemberId = "member-1";

    private static readonly DateOnly Borrowed = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateTimeOffset NoonOnTheDayAfterDue = new DateTimeOffset(
        year: 2026, month: 3, day: 17, hour: 12, minute: 0, second: 0, offset: TimeSpan.Zero);

    [Fact]
    public void Assert_a_loan_past_due_is_overdue()
    {
        Loan loan = new Loan(
            ToolId: DrillId,
            MemberId: MemberId,
            Borrowed: Borrowed,
            Due: Borrowed.AddDays(LoanRegister.LoanDays),
            State: new ReturnState.Open());
        OverdueList overdue = new OverdueList(new MockClock(NoonOnTheDayAfterDue));

        IReadOnlyList<Loan> result = overdue.Of([loan]);

        Assert.Equal([loan], result);
    }

    private sealed class MockClock(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
