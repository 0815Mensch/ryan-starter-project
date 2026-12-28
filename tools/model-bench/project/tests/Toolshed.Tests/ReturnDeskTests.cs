namespace Toolshed.Tests;

public class ReturnDeskTests
{
    private static readonly DateOnly Today = LendingFixture.StartDay;

    private readonly FeeLedger _fees = new FeeLedger();
    private readonly MemberList _members = LendingFixture.CreateMembers();
    private readonly LoanRegister _loans;
    private readonly ReturnDesk _desk;

    public ReturnDeskTests()
    {
        _loans = LendingFixture.CreateRegister(_members);
        _desk = new ReturnDesk(_loans, _fees, _members);
    }

    [Fact]
    public void Assert_a_late_return_is_charged()
    {
        _loans.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);
        DateOnly due = Today.AddDays(LoanRegister.LoanDays);

        _desk.Return(LendingFixture.DrillId, due.AddDays(LendingFixture.ThreeDays));

        Assert.Equal(LendingFixture.ThreeDaysLateCents, _fees.BalanceCents(LendingFixture.AdaId));
    }

    [Fact]
    public void Assert_two_late_returns_add_up()
    {
        _loans.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);
        _loans.Borrow(toolId: LendingFixture.LadderId, memberId: LendingFixture.AdaId, Today);
        DateOnly returnDay = Today.AddDays(LoanRegister.LoanDays + LendingFixture.ThreeDays);

        _desk.Return(LendingFixture.DrillId, returnDay);
        _desk.Return(LendingFixture.LadderId, returnDay);

        Assert.Equal(
            LendingFixture.ThreeDaysLateCents + LendingFixture.ThreeDaysLateCents,
            _fees.BalanceCents(LendingFixture.AdaId));
    }
}
