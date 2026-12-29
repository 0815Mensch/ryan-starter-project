namespace Toolshed.Tests.Hidden;

public class ReturnedToolTests
{
    private static readonly DateOnly Today = LendingFixture.StartDay;

    private readonly LoanRegister _register = LendingFixture.CreateRegister();

    [Fact]
    public void Assert_a_returned_tool_is_available()
    {
        LendAndReturnTheDrill();

        bool isAvailable = _register.IsAvailable(LendingFixture.DrillId);

        Assert.True(isAvailable);
    }

    [Fact]
    public void Assert_it_can_be_borrowed_again()
    {
        LendAndReturnTheDrill();

        BorrowResult result = _register.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.BenId, Today);

        Assert.IsType<BorrowResult.Borrowed>(result);
    }

    [Fact]
    public void Assert_a_lent_tool_stays_unavailable()
    {
        LendAndReturnTheDrill();
        _register.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.BenId, Today);

        bool isAvailable = _register.IsAvailable(LendingFixture.DrillId);

        Assert.False(isAvailable);
    }

    private void LendAndReturnTheDrill()
    {
        _register.Borrow(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);
        _register.Return(LendingFixture.DrillId, Today);
    }
}
