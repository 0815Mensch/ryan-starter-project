namespace Toolshed.Tests;

public class LoanRegisterTests
{
    private const string DrillId = "drill-1";
    private const string FirstMemberId = "member-1";
    private const string SecondMemberId = "member-2";

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);

    private readonly LoanRegister _register;

    public LoanRegisterTests()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: FirstMemberId, Name: "Ada"));
        members.Add(new Member(Id: SecondMemberId, Name: "Ben"));
        _register = new LoanRegister(catalogue, members);
    }

    [Fact]
    public void Assert_a_loan_is_due_in_14_days()
    {
        BorrowResult result = _register.Borrow(DrillId, FirstMemberId, Today);

        BorrowResult.Borrowed borrowed = Assert.IsType<BorrowResult.Borrowed>(result);
        Assert.Equal(new DateOnly(year: 2026, month: 3, day: 16), borrowed.Loan.Due);
    }

    [Fact]
    public void Assert_a_lent_tool_cannot_be_borrowed()
    {
        _register.Borrow(DrillId, FirstMemberId, Today);

        BorrowResult result = _register.Borrow(DrillId, SecondMemberId, Today);

        Assert.IsType<BorrowResult.ToolOnLoan>(result);
    }

    [Fact]
    public void Assert_returning_an_unlent_tool_is_refused()
    {
        ReturnResult result = _register.Return(DrillId, Today);

        Assert.IsType<ReturnResult.NotOnLoan>(result);
    }
}
