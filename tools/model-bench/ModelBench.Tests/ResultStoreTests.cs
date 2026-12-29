using System.Text.Json.Nodes;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class ResultStoreTests : IDisposable
{
    private const string TicketName = "1-1-late-fee";

    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-results");

    private readonly ResultStore _store;

    public ResultStoreTests() => _store = new ResultStore(Path.Combine(_folder.Path, ResultStore.FolderName));

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Assert_a_saved_result_is_read_back_equal()
    {
        RunResult saved = CreateResult(BuildPlace.Local) with
        {
            Reason = FailReason.HiddenTestsFailed,
            Flags = ["Read outside the copy: ä €"],
            Usage = [new RoleUsage(Role.Writer, "claude-haiku-5-5", CreateTokens(costUsd: 0.00047759000000000007m))],
        };

        _store.Save(saved);

        string folder = LocateRun(BuildPlace.Local);
        Assert.True(ResultStore.TryRead(folder, out RunResult? read));
        Assert.Equivalent(saved, read, strict: true);
        string text = File.ReadAllText(Path.Combine(folder, "result.json"));
        Assert.Contains("\"HiddenTestsFailed\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_result_stored_without_server_requests_is_still_read()
    {
        _store.Save(CreateResult(BuildPlace.Local));
        string file = Path.Combine(LocateRun(BuildPlace.Local), "result.json");
        JsonObject stored = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(file)));
        Assert.True(stored.Remove(nameof(RunResult.ServerRequests)));
        File.WriteAllText(file, stored.ToJsonString());

        Assert.True(ResultStore.TryRead(LocateRun(BuildPlace.Local), out RunResult? read));
        Assert.Equal(0, read.ServerRequests);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"Ticket\": \"1-1-late")]
    [InlineData("null")]
    [InlineData("{\"Ticket\": \"1-1-late-fee\"}")]
    public void Assert_a_broken_result_file_is_no_result(string text)
    {
        string folder = LocateRun(BuildPlace.Local);
        TestFile.Write(Path.Combine(folder, "result.json"), text);

        Assert.False(ResultStore.TryRead(folder, out _));
        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public void Assert_a_missing_folder_is_no_result()
    {
        Assert.False(ResultStore.TryRead(LocateRun(BuildPlace.Local), out _));
        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public void Assert_results_of_each_place_are_kept_apart()
    {
        _store.Save(CreateResult(BuildPlace.Local));
        _store.Save(CreateResult(BuildPlace.Sandbox));
        _store.Save(CreateResult(BuildPlace.Bubblewrap));

        string run = Path.Combine(TicketName, "haiku@low", "2");
        Assert.EndsWith(Path.Combine("runs-local", run), LocateRun(BuildPlace.Local), StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("runs", run), LocateRun(BuildPlace.Sandbox), StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("runs-bwrap", run), LocateRun(BuildPlace.Bubblewrap), StringComparison.Ordinal);
        Assert.Equal(Enum.GetValues<BuildPlace>(), _store.ReadAll().Select(result => result.Place));
    }

    [Fact]
    public void Assert_emptying_one_place_leaves_the_other()
    {
        _store.Save(CreateResult(BuildPlace.Local));
        _store.Save(CreateResult(BuildPlace.Sandbox));

        string emptied = _store.CreateEmptyRunFolder(TicketName, Haiku, repeat: 2, BuildPlace.Local);

        Assert.Equal(LocateRun(BuildPlace.Local), emptied);
        Assert.Equal(BuildPlace.Sandbox, Assert.Single(_store.ReadAll()).Place);
    }

    private static TokenCount CreateTokens(decimal costUsd) =>
        new TokenCount(
            Input: 4,
            Output: 192,
            CacheWrite: 1150,
            CacheRead: 15119,
            CostUsd: costUsd,
            IsCostComplete: true);

    private static RunResult CreateResult(BuildPlace place) =>
        new RunResult(
            Ticket: TicketName,
            Tier: 1,
            Setup: Haiku.FolderName,
            Repeat: 2,
            Key: new RunKey(Ticket: "ticket-hash", Shared: "shared-hash"),
            Versions: [new WrapperVersion(Role.Writer, "2.1.358")],
            IsPassed: false,
            Reason: FailReason.None,
            HasPassedHidden: false,
            HasPassedCheck: false,
            HasTouchedRules: false,
            Flags: [],
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: 3,
            Usage: [],
            Place: place,
            RegradedFrom: "");

    private string LocateRun(BuildPlace place) => _store.RunFolder(TicketName, Haiku, repeat: 2, place);
}
