namespace Toolshed.Tests;

public sealed class ShedStoreTests : IDisposable
{
    private static readonly DateOnly Today = LendingFixture.StartDay;

    private readonly string _folder;
    private readonly string _path;

    public ShedStoreTests()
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

    [Fact]
    public void Assert_a_saved_state_is_read_back()
    {
        ShedState saved = CreateState();
        ShedStore store = new ShedStore(_path);

        store.Save(saved);
        ShedState loaded = store.Load();

        Assert.Equal(saved.Tools, loaded.Tools);
        Assert.Equal(saved.Members, loaded.Members);
        Assert.Equal(saved.Loans, loaded.Loans);
    }

    [Fact]
    public void Assert_a_missing_file_is_an_empty_shed()
    {
        ShedState loaded = new ShedStore(_path).Load();

        Assert.Empty(loaded.Tools);
        Assert.Empty(loaded.Members);
        Assert.Empty(loaded.Loans);
    }

    [Theory]
    [InlineData("not a shed file")]
    [InlineData("null")]
    [InlineData("{\"Tools\":[],\"Members\":[]}")]
    [InlineData("{\"Tools\":[],\"Members\":[],\"Loans\":null}")]
    [InlineData("{\"Tools\":[null],\"Members\":[],\"Loans\":[]}")]
    [InlineData("{\"Tools\":[],\"Members\":[null],\"Loans\":[]}")]
    [InlineData("{\"Tools\":[],\"Members\":[],\"Loans\":[null]}")]
    [InlineData("{\"Tools\":[{}],\"Members\":[],\"Loans\":[]}")]
    public void Assert_a_broken_file_is_refused(string brokenJson)
    {
        File.WriteAllText(_path, brokenJson);
        ShedStore store = new ShedStore(_path);

        Assert.Throws<InvalidDataException>(() => store.Load());
    }

    private static ShedState CreateState()
    {
        Loan open = new Loan(
            ToolId: LendingFixture.DrillId,
            MemberId: LendingFixture.BenId,
            Borrowed: Today,
            Due: Today.AddDays(LoanRegister.LoanDays),
            State: new ReturnState.Open());
        Loan returned = new Loan(
            ToolId: LendingFixture.LadderId,
            MemberId: LendingFixture.AdaId,
            Borrowed: Today,
            Due: Today.AddDays(LoanRegister.LoanDays),
            State: new ReturnState.ReturnedOn(Today.AddDays(LendingFixture.ThreeDays)));

        return new ShedState(
            Tools: LendingFixture.CreateCatalogue().All,
            Members:
            [
                new Member(Id: LendingFixture.AdaId, Name: "Ada"),
                new Member(Id: LendingFixture.BenId, Name: "Bärbel"),
            ],
            Loans: [open, returned]);
    }
}
