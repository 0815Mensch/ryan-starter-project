using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecRunTests : IDisposable
{
    private const string Written = "# The spec the session wrote";

    private const string SpecName = $"specs/{MockRepository.TicketName}/spec.md";

    private const string TicketName = $"specs/{MockRepository.TicketName}/ticket.md";

    private const string Continuous = "haiku@low+skills-continuous";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly List<SessionRequest> _requests = [];

    private Action<string> _write = copy => TestFile.Write(Path.Combine(copy, SpecName), Written);

    private Func<SessionRequest, Finished> _answer = request =>
        MockReviewedRun.Finish("spec-session", request.ExactModel, "READY");

    public SpecRunTests()
    {
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(Ticket);
    }

    private Ticket Ticket => _repository.ReadTicket();

    private ResultStore Store => new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName));

    private string RunFolder =>
        Store.SpecRunFolder(Ticket.Name, Setup.Parse(Continuous), repeat: 1, BuildPlace.Local);

    private string SpecBeside => Path.Combine(RunFolder, ResultStore.SpecFile);

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task Assert_a_spec_test_stores_the_spec_the_session_wrote()
    {
        SpecResult result = await RunToResultAsync();

        Assert.Equal(FailReason.None, result.Reason);
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal((Ticket.Name, 2, "haiku@low+skills-continuous", 1), Identify(result));
        Assert.Equal(BuildPlace.Local, result.Place);
        Assert.NotEmpty(result.Usage);
        Assert.Equal(Written, await ReadAsync(SpecBeside));
        Assert.True(ResultStore.TryReadSpec(RunFolder, out SpecResult? stored));
        Assert.Equal(result.Key, stored.Key);
        Assert.StartsWith("spec-runs-local/", Store.NameRun(RunFolder), StringComparison.Ordinal);
        Assert.Empty(Store.ReadAll());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n")]
    public async Task Assert_a_session_without_a_spec_file_is_stored_as_failed(string? text)
    {
        _write = text is null ? _ => { } : copy => TestFile.Write(Path.Combine(copy, SpecName), text);

        SpecResult result = await RunToResultAsync();

        Assert.Equal(FailReason.NoSpec, result.Reason);
        Assert.False(File.Exists(SpecBeside));
    }

    [Fact]
    public async Task Assert_a_spec_run_that_reaches_a_cap_is_failed_whatever_file_it_left()
    {
        _answer = _ => MockSessions.ReadFixture("turn-cap.jsonl");

        SpecResult result = await RunToResultAsync();

        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.Equal(Written, await ReadAsync(SpecBeside));
    }

    [Fact]
    public async Task Assert_a_linked_spec_file_is_not_read()
    {
        string outside = Path.Combine(_repository.Files.Root, "outside.txt");
        TestFile.Write(outside, "a file of this computer");
        _write = copy =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(copy, SpecName))!);
            LinkOrSkip.CreateFileLink(Path.Combine(copy, SpecName), outside);
        };

        SpecResult result = await RunToResultAsync();

        Assert.Equal(FailReason.NoSpec, result.Reason);
        Assert.False(File.Exists(SpecBeside));
    }

    [Fact]
    public async Task Assert_the_spec_writers_copy_holds_the_ticket_and_no_approved_spec()
    {
        string[] files = [];
        string[] commits = [];
        string committed = "";
        string head = "";
        string pushed = "";
        _write = copy =>
        {
            files = [.. Directory.EnumerateFiles(copy, "*", SearchOption.AllDirectories).Select(Path.GetFileName)!];
            commits = RunGit(copy, "log", "--all", "--format=%H").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            committed = RunGit(copy, "show", $"HEAD:{TicketName}");
            head = RunGit(copy, "rev-parse", "HEAD").Trim();
            pushed = RunGit(copy, "ls-remote", "origin", "refs/heads/main").Split('\t')[0];
        };

        await RunToResultAsync();

        Assert.Equal(Ticket.Text.ReplaceLineEndings("\n"), committed);
        Assert.Equal([head], commits);
        Assert.Equal(head, pushed);
        Assert.Contains("ticket.md", files);
        Assert.DoesNotContain("spec.md", files);
        Assert.DoesNotContain(MockRepository.HiddenFile, files);
        Assert.DoesNotContain("reference.diff", files);
    }

    [Fact]
    public async Task Assert_the_spec_brief_asks_for_a_spec_and_no_code()
    {
        await RunToResultAsync();

        string prompt = Assert.Single(_requests).Prompt;
        Assert.All(
            [
                $"Goal: write the spec of the ticket `{Ticket.Name}` to `{SpecName}`.",
                "Do only the spec phase of the skills, the spec and its review: no plan, no code and no later phase",
                MockSkills.Story,
                MockSkills.InScope,
                MockSkills.OutOfScope,
                MockSkills.Criteria,
                "\nEdit only: `specs/`\n",
                "\nCheck: none: no code is written.\n",
                $"`The spec was written from the ticket in {TicketName}.`",
            ],
            part => Assert.Contains(part, prompt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_the_spec_brief_names_no_approved_spec()
    {
        await RunToResultAsync();

        string prompt = Assert.Single(_requests).Prompt;
        Assert.DoesNotContain("approved", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(MockRepository.SpecText, prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_new_approved_spec_outdates_no_spec_run()
    {
        RunKey before = await CreateKeyAsync();

        await File.AppendAllTextAsync(Ticket.SpecFile, "One more criterion.\n", TestContext.Current.CancellationToken);
        await File.AppendAllTextAsync(
            Path.Combine(Ticket.HiddenFolder, MockRepository.HiddenFile), "// more\n",
            TestContext.Current.CancellationToken);
        await File.AppendAllTextAsync(Ticket.ReferenceDiff, "\n", TestContext.Current.CancellationToken);

        Assert.Equal(before, await CreateKeyAsync());
    }

    [Theory]
    [InlineData("tools/model-bench/spec-writer.md")]
    [InlineData($"tools/model-bench/tickets/{MockRepository.TicketName}/ticket.md")]
    public async Task Assert_a_changed_brief_or_ticket_outdates_a_spec_run(string file)
    {
        RunKey before = await CreateKeyAsync();

        await File.AppendAllTextAsync(
            Path.Combine(_repository.Files.Root, file), "One more line.\n",
            TestContext.Current.CancellationToken);

        Assert.NotEqual(before, await CreateKeyAsync());
    }

    [Fact]
    public async Task Assert_a_spec_run_with_a_hole_in_the_guard_stores_nothing()
    {
        _answer = request => MockOutsideRead.GotThrough(
            request,
            MockReviewedRun.Finish("spec-session", request.ExactModel, "READY"));

        TicketRunOutcome outcome = await RunAsync(Continuous);

        Assert.IsType<ThrownOut>(outcome);
        Assert.False(ResultStore.TryReadSpec(RunFolder, out _));
        Assert.False(File.Exists(SpecBeside));
        Assert.Equal(Store.NameRun(RunFolder), Assert.Single(Store.Holes.ReadAll()).Run);
    }

    [Fact]
    public async Task Assert_a_spec_run_at_the_usage_limit_stores_only_its_transcript()
    {
        _answer = _ => MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);

        TicketRunOutcome outcome = await RunAsync(Continuous);

        Assert.IsType<Waiting>(outcome);
        AssertOnlyUnfinished();
    }

    [Fact]
    public async Task Assert_a_lost_spec_session_stops_and_stores_no_result()
    {
        _answer = _ => MockSessions.Finish(output: "", errors: "Not logged in");

        TicketRunOutcome outcome = await RunAsync(Continuous);

        Assert.Contains("Not logged in", Assert.IsType<Stopped>(outcome).Reason, StringComparison.Ordinal);
        AssertOnlyUnfinished();
    }

    [Theory]
    [InlineData("haiku@low")]
    [InlineData("haiku@low+skills")]
    public async Task Assert_a_setup_that_is_no_continuous_worker_starts_no_spec_session(string setup)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(setup));

        Assert.Empty(_requests);
    }

    private static (string, int, string, int) Identify(SpecResult result) =>
        (result.Ticket, result.Tier, result.Setup, result.Repeat);

    private static Task<string> ReadAsync(string file) =>
        File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);

    private static string RunGit(string copy, params string[] arguments)
    {
        using TemporaryFolder settings = TemporaryFolder.Create("spec-git");
        return Git.Run(copy, Git.CreateBenchEnvironment(settings), arguments);
    }

    private void AssertOnlyUnfinished()
    {
        Assert.False(ResultStore.TryReadSpec(RunFolder, out _));
        Assert.True(File.Exists(Path.Combine(RunFolder, RunRecord.UnfinishedFolder, "stopped.jsonl")));
    }

    private SpecRun CreateRun()
    {
        MockSessions sessions = new MockSessions(request =>
        {
            _requests.Add(request);
            _write(request.Folder);
            return _answer(request);
        });
        return new SpecRun(
            _repository.Files,
            sessions,
            model => Task.FromResult(
                new LoadedModel(MockReviewedRun.CreateModelId(model.Name), RunInputs.ModelsOwnContext)),
            new RunOptions(Store, MockReviewedRun.UsualLimits, MockBuildHost.Passing));
    }

    private Task<RunKey> CreateKeyAsync() => CreateRun().CreateKeyAsync(Ticket, Setup.Parse(Continuous));

    private Task<TicketRunOutcome> RunAsync(string setup) =>
        CreateRun().RunAsync(Ticket, Setup.Parse(setup), repeat: 1);

    private async Task<SpecResult> RunToResultAsync() =>
        Assert.IsType<SpecStored>(await RunAsync(Continuous)).Result;
}
