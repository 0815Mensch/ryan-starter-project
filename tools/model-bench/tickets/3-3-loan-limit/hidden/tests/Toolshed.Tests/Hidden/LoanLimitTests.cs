namespace Toolshed.Tests.Hidden;

public class LoanLimitTests
{
    private const string DrillId = "drill-1";
    private const string LadderId = "ladder-1";
    private const string SawId = "saw-1";
    private const string SanderId = "sander-1";
    private const string JigsawId = "jigsaw-1";
    private const string AdaId = "member-1";
    private const string BenId = "member-2";

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);

    private readonly ReservationBook _reservations;
    private readonly LoanRegister _register;

    public LoanLimitTests()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        catalogue.Add(new Tool(Id: LadderId, Name: "Folding Ladder"));
        catalogue.Add(new Tool(Id: SawId, Name: "Hand Saw"));
        catalogue.Add(new Tool(Id: SanderId, Name: "Belt Sander"));
        catalogue.Add(new Tool(Id: JigsawId, Name: "Jigsaw"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada"));
        members.Add(new Member(Id: BenId, Name: "Ben"));
        _reservations = new ReservationBook(catalogue, members, countOpenLoans: CountOpenLoans);
        _register = new LoanRegister(catalogue, members, _reservations);
    }

    [Fact]
    public void Assert_the_third_loan_is_allowed()
    {
        Borrow(DrillId);
        Borrow(LadderId);

        BorrowResult third = Borrow(SawId);

        Assert.IsType<BorrowResult.Borrowed>(third);
    }

    [Fact]
    public void Assert_the_fourth_loan_is_refused()
    {
        Borrow(DrillId);
        Borrow(LadderId);
        Borrow(SawId);

        BorrowResult fourth = Borrow(SanderId);

        Assert.IsType<BorrowResult.LoanLimitReached>(fourth);
    }

    [Fact]
    public void Assert_reservations_count_when_borrowing()
    {
        Borrow(DrillId);
        Reserve(LadderId);
        Reserve(SawId);

        BorrowResult fourth = Borrow(SanderId);

        Assert.IsType<BorrowResult.LoanLimitReached>(fourth);
    }

    [Fact]
    public void Assert_loans_count_when_reserving()
    {
        Borrow(DrillId);
        Borrow(LadderId);
        ReserveResult third = Reserve(SawId);

        ReserveResult fourth = Reserve(SanderId);

        Assert.IsType<ReserveResult.Reserved>(third);
        Assert.IsType<ReserveResult.LoanLimitReached>(fourth);
    }

    [Fact]
    public void Assert_the_reserved_tool_can_be_borrowed_at_the_limit()
    {
        Borrow(DrillId);
        Borrow(LadderId);
        Reserve(SawId);

        BorrowResult reserved = Borrow(SawId);

        Assert.IsType<BorrowResult.Borrowed>(reserved);
    }

    [Fact]
    public void Assert_returned_loans_do_not_count()
    {
        Borrow(DrillId);
        Borrow(LadderId);
        Borrow(SawId);
        _register.Return(DrillId, Today);

        BorrowResult next = Borrow(SanderId);

        Assert.IsType<BorrowResult.Borrowed>(next);
    }

    [Fact]
    public void Assert_loans_of_another_member_do_not_count()
    {
        _register.Borrow(toolId: DrillId, memberId: BenId, Today);
        _register.Borrow(toolId: LadderId, memberId: BenId, Today);
        _register.Borrow(toolId: SawId, memberId: BenId, Today);

        BorrowResult borrowed = Borrow(SanderId);
        ReserveResult reserved = Reserve(JigsawId);

        Assert.IsType<BorrowResult.Borrowed>(borrowed);
        Assert.IsType<ReserveResult.Reserved>(reserved);
    }

    [Fact]
    public void Assert_reservations_of_another_member_do_not_count()
    {
        _reservations.Reserve(toolId: DrillId, memberId: BenId, Today);
        _reservations.Reserve(toolId: LadderId, memberId: BenId, Today);
        _reservations.Reserve(toolId: SawId, memberId: BenId, Today);

        BorrowResult borrowed = Borrow(SanderId);
        ReserveResult reserved = Reserve(JigsawId);

        Assert.IsType<BorrowResult.Borrowed>(borrowed);
        Assert.IsType<ReserveResult.Reserved>(reserved);
    }

    private BorrowResult Borrow(string toolId) => _register.Borrow(toolId: toolId, memberId: AdaId, Today);

    private ReserveResult Reserve(string toolId) => _reservations.Reserve(toolId: toolId, memberId: AdaId, Today);

    private int CountOpenLoans(string memberId) =>
        _register.Loans.Count(loan => loan.MemberId == memberId && loan.State is ReturnState.Open);
}
