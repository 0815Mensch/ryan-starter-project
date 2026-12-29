namespace Toolshed.Tests.Hidden;

public sealed class ToolConditionTests : IDisposable
{
    private const string DrillId = "drill-1";
    private const string AdaId = "member-1";
    private const int NoOpenLoans = 0;

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);

    private readonly string _folder;
    private readonly string _path;

    public ToolConditionTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "shed.json");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData(ToolCondition.Good)]
    [InlineData(ToolCondition.Worn)]
    [InlineData(ToolCondition.Damaged)]
    public void Assert_each_condition_is_read_back_after_a_save(ToolCondition condition)
    {
        ShedStore store = new ShedStore(_path);
        Tool tool = new Tool(Id: DrillId, Name: "Cordless Drill", Condition: condition);

        store.Save(new ShedState(Tools: [tool], Members: [], Loans: []));
        ShedState loaded = store.Load();

        Assert.Equal(condition, loaded.Tools.Single().Condition);
    }

    [Fact]
    public void Assert_a_file_without_a_condition_loads_the_tool_as_good()
    {
        File.WriteAllText(_path, """{"Tools":[{"Id":"drill-1","Name":"Cordless Drill"}],"Members":[],"Loans":[]}""");

        ShedState loaded = new ShedStore(_path).Load();

        Assert.Equal(ToolCondition.Good, loaded.Tools.Single().Condition);
    }

    [Fact]
    public void Assert_a_damaged_tool_cannot_be_borrowed()
    {
        LoanRegister register = CreateRegister(ToolCondition.Damaged);

        BorrowResult borrowed = register.Borrow(toolId: DrillId, memberId: AdaId, Today);

        Assert.IsType<BorrowResult.ToolDamaged>(borrowed);
        Assert.Empty(register.Loans);
    }

    [Fact]
    public void Assert_a_worn_tool_can_be_borrowed()
    {
        LoanRegister register = CreateRegister(ToolCondition.Worn);

        BorrowResult borrowed = register.Borrow(toolId: DrillId, memberId: AdaId, Today);

        Assert.IsType<BorrowResult.Borrowed>(borrowed);
    }

    private static LoanRegister CreateRegister(ToolCondition condition)
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill", Condition: condition));
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada"));
        ReservationBook reservations = new ReservationBook(catalogue, members, countOpenLoans: _ => NoOpenLoans);
        return new LoanRegister(catalogue, members, reservations);
    }
}
