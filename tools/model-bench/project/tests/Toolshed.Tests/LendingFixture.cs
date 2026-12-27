namespace Toolshed.Tests;

public static class LendingFixture
{
    public const string DrillId = "drill-1";
    public const string LadderId = "ladder-1";
    public const string AdaId = "member-1";
    public const string BenId = "member-2";
    public const string UnknownToolId = "saw-9";
    public const string UnknownMemberId = "member-9";
    public const int ThreeDays = 3;
    public const int ThreeDaysLateCents = 150;
    public const int NoOpenLoans = 0;

    public static readonly DateOnly StartDay = new DateOnly(year: 2026, month: 3, day: 2);

    public static MemberList CreateMembers()
    {
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada"));
        members.Add(new Member(Id: BenId, Name: "Ben"));
        return members;
    }

    public static ToolCatalogue CreateCatalogue()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        catalogue.Add(new Tool(Id: LadderId, Name: "Folding Ladder"));
        return catalogue;
    }

    public static ReservationBook CreateReservations(ToolCatalogue catalogue, MemberList members) =>
        new ReservationBook(catalogue, members, countOpenLoans: _ => NoOpenLoans);

    public static LoanRegister CreateRegister() => CreateRegister(CreateMembers());

    public static LoanRegister CreateRegister(MemberList members)
    {
        ToolCatalogue catalogue = CreateCatalogue();
        return new LoanRegister(catalogue, members, CreateReservations(catalogue, members));
    }
}
