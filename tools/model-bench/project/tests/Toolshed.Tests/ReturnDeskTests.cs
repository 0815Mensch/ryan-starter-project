namespace Toolshed.Tests;

public class ReturnDeskTests
{
    private const string DrillId = "drill-1";
    private const string MemberId = "member-1";
    private const int ThreeDays = 3;
    private const int ThreeDaysLateCents = 150;

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);

    private readonly FeeLedger _fees = new FeeLedger();
    private readonly LoanRegister _loans;
    private readonly ReturnDesk _desk;

    public ReturnDeskTests()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: MemberId, Name: "Ada"));
        _loans = new LoanRegister(catalogue, members);
        _desk = new ReturnDesk(_loans, _fees);
    }

    [Fact]
    public void Assert_a_late_return_is_charged()
    {
        _loans.Borrow(toolId: DrillId, memberId: MemberId, Today);
        DateOnly due = Today.AddDays(LoanRegister.LoanDays);

        _desk.Return(DrillId, due.AddDays(ThreeDays));

        Assert.Equal(ThreeDaysLateCents, _fees.BalanceCents(MemberId));
    }
}
