namespace Toolshed.Tests;

public class OverdueListTests
{
    private const string DrillId = "drill-1";
    private const string MemberId = "member-1";

    private static readonly DateOnly Borrowed = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateTimeOffset NoonOnTheDayBorrowed = new DateTimeOffset(
        year: 2026, month: 3, day: 2, hour: 12, minute: 0, second: 0, offset: TimeSpan.Zero);
    private static readonly DateTimeOffset NoonOnTheDayAfterDue = new DateTimeOffset(
        year: 2026, month: 3, day: 17, hour: 12, minute: 0, second: 0, offset: TimeSpan.Zero);

    [Fact]
    public void Assert_a_loan_past_due_is_overdue()
    {
        Loan loan = OpenLoan();
        OverdueList overdue = new OverdueList(new MockClock(NoonOnTheDayAfterDue));

        IReadOnlyList<Loan> result = overdue.Of([loan]);

        Assert.Equal([loan], result);
    }

    [Fact]
    public void Assert_a_loan_not_yet_due_is_not_overdue()
    {
        OverdueList overdue = new OverdueList(new MockClock(NoonOnTheDayBorrowed));

        IReadOnlyList<Loan> result = overdue.Of([OpenLoan()]);

        Assert.Empty(result);
    }

    [Fact]
    public void Assert_a_returned_loan_is_not_overdue()
    {
        Loan returned = OpenLoan() with { State = new ReturnState.ReturnedOn(Borrowed.AddDays(LoanRegister.LoanDays)) };
        OverdueList overdue = new OverdueList(new MockClock(NoonOnTheDayAfterDue));

        IReadOnlyList<Loan> result = overdue.Of([returned]);

        Assert.Empty(result);
    }

    private static Loan OpenLoan() => new Loan(
        ToolId: DrillId,
        MemberId: MemberId,
        Borrowed: Borrowed,
        Due: Borrowed.AddDays(LoanRegister.LoanDays),
        State: new ReturnState.Open());

    private sealed class MockClock(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
