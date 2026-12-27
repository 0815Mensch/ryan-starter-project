namespace Toolshed.Tests;

public static class LendingFixture
{
    public const string DrillId = "drill-1";
    public const string LadderId = "ladder-1";
    public const string AdaId = "member-1";
    public const string BenId = "member-2";

    public static LoanRegister CreateRegister()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        catalogue.Add(new Tool(Id: LadderId, Name: "Folding Ladder"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada"));
        members.Add(new Member(Id: BenId, Name: "Ben"));
        return new LoanRegister(catalogue, members);
    }
}
