namespace Toolshed.Tests;

public class ReturnDeskTests
{
    private const int ThreeDays = 3;
    private const int ThreeDaysLateCents = 150;

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);

    private readonly FeeLedger _fees = new FeeLedger();
    private readonly LoanRegister _loans = LendingFixture.CreateRegister();
    private readonly ReturnDesk _desk;

    public ReturnDeskTests()
    {
        _desk = new ReturnDesk(_loans, _fees);
    }

    [Fact]
    public void Assert_a_late_return_is_charged()
    {
        _loans.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);
        DateOnly due = Today.AddDays(LoanRegister.LoanDays);

        _desk.Return(LendingFixture.DrillId, due.AddDays(ThreeDays));

        Assert.Equal(ThreeDaysLateCents, _fees.BalanceCents(LendingFixture.AdaId));
    }

    [Fact]
    public void Assert_two_late_returns_add_up()
    {
        _loans.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);
        _loans.Borrow(toolId: LendingFixture.LadderId, memberId: LendingFixture.AdaId, Today);
        DateOnly returnDay = Today.AddDays(LoanRegister.LoanDays + ThreeDays);

        _desk.Return(LendingFixture.DrillId, returnDay);
        _desk.Return(LendingFixture.LadderId, returnDay);

        Assert.Equal(ThreeDaysLateCents + ThreeDaysLateCents, _fees.BalanceCents(LendingFixture.AdaId));
    }
}
