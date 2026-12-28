namespace Toolshed.Tests;

public class LoanRegisterTests
{
    private const string DrillId = "drill-1";
    private const string LadderId = "ladder-2";
    private const string FirstMemberId = "member-1";
    private const string SecondMemberId = "member-2";
    private const string UnknownToolId = "saw-9";
    private const string UnknownMemberId = "member-9";

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly ReturnDay = new DateOnly(year: 2026, month: 3, day: 9);

    private readonly LoanRegister _register;

    public LoanRegisterTests()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        catalogue.Add(new Tool(Id: LadderId, Name: "Ladder"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: FirstMemberId, Name: "Ada"));
        members.Add(new Member(Id: SecondMemberId, Name: "Ben"));
        _register = new LoanRegister(catalogue, members);
    }

    [Fact]
    public void Assert_a_loan_is_due_in_14_days()
    {
        BorrowResult result = _register.Borrow(toolId: DrillId, memberId: FirstMemberId, Today);

        BorrowResult.Borrowed borrowed = Assert.IsType<BorrowResult.Borrowed>(result);
        Assert.Equal(new DateOnly(year: 2026, month: 3, day: 16), borrowed.Loan.Due);
    }

    [Fact]
    public void Assert_a_lent_tool_cannot_be_borrowed()
    {
        _register.Borrow(toolId: DrillId, memberId: FirstMemberId, Today);

        BorrowResult result = _register.Borrow(toolId: DrillId, memberId: SecondMemberId, Today);

        Assert.IsType<BorrowResult.ToolOnLoan>(result);
    }

    [Fact]
    public void Assert_an_unknown_tool_cannot_be_borrowed()
    {
        BorrowResult result = _register.Borrow(toolId: UnknownToolId, memberId: FirstMemberId, Today);

        Assert.IsType<BorrowResult.ToolUnknown>(result);
    }

    [Fact]
    public void Assert_an_unknown_member_cannot_borrow()
    {
        BorrowResult result = _register.Borrow(toolId: DrillId, memberId: UnknownMemberId, Today);

        Assert.IsType<BorrowResult.MemberUnknown>(result);
    }

    [Fact]
    public void Assert_a_returned_loan_keeps_the_return_day()
    {
        _register.Borrow(toolId: DrillId, memberId: FirstMemberId, Today);

        ReturnResult result = _register.Return(DrillId, ReturnDay);

        ReturnResult.Returned returned = Assert.IsType<ReturnResult.Returned>(result);
        Assert.Equal(new ReturnState.ReturnedOn(ReturnDay), returned.Loan.State);
        Assert.Equal(returned.Loan, Assert.Single(_register.Loans));
    }

    [Fact]
    public void Assert_returning_an_unlent_tool_is_refused()
    {
        ReturnResult result = _register.Return(DrillId, Today);

        Assert.IsType<ReturnResult.NotOnLoan>(result);
    }

    [Fact]
    public void Assert_a_loan_leaves_another_tool_free()
    {
        _register.Borrow(toolId: DrillId, memberId: FirstMemberId, Today);

        ReturnResult returnOfOtherTool = _register.Return(LadderId, Today);
        BorrowResult borrowOfOtherTool = _register.Borrow(toolId: LadderId, memberId: SecondMemberId, Today);

        Assert.IsType<ReturnResult.NotOnLoan>(returnOfOtherTool);
        Assert.IsType<BorrowResult.Borrowed>(borrowOfOtherTool);
    }
}
