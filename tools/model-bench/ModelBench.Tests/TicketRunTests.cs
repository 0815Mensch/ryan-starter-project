using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class TicketRunTests : IDisposable
{
    private const string MendedLine = "    public const int Cents = 7;";

    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-runs");

    private readonly ResultStore _store;

    public TicketRunTests()
    {
        _store = new ResultStore(Path.Combine(_folder.Path, ResultStore.FolderName));
        MockWriterPrompt.Write(_repository.Files);
    }

    private string RunFolder => _store.RunFolder(MockRepository.TicketName, Haiku, repeat: 1, BuildPlace.Local);

    public void Dispose()
    {
        _repository.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Assert_a_run_stores_the_diff_and_transcripts()
    {
        Finished recorded = MockSessions.ReadFixture("session.jsonl");
        MockSessions sessions = new MockSessions(request => MendFee(request, recorded));

        RunResult result = Assert.IsType<Stored>(await RunAsync(sessions)).Result;

        Assert.Contains("+" + MendedLine, ReadRunFile("change.diff"), StringComparison.Ordinal);
        Assert.Equal(NameLists(recorded.Output), ReadRunFile("transcript-1.jsonl"));
        Assert.True(ResultStore.TryRead(RunFolder, out RunResult? stored));
        Assert.Equivalent(result, stored, strict: true);
        Assert.Equal(3, result.Turns);
        Assert.Equal(192, Assert.Single(result.Usage).Tokens.Output);
        Assert.Equal("2.1.358", Assert.Single(result.Versions).Version);
    }

    [Fact]
    public async Task Assert_a_run_that_passes_both_grades_is_stored_as_passed()
    {
        RunResult result = Assert.IsType<Stored>(await RunAsync(MockFixture("session.jsonl"))).Result;

        Assert.True(result.IsPassed);
        Assert.Equal(FailReason.None, result.Reason);
        Assert.True(result is { HasPassedHidden: true, HasPassedCheck: true, HasTouchedRules: false });
        Assert.Contains("built", ReadRunFile("check.log"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_run_that_fails_a_grade_is_stored_as_failed()
    {
        MockBuildHost host = MockBuildHost.Answering(new Ran(MockSessions.Finish("a red test")));

        TicketRunOutcome outcome = await RunAsync(MockFixture("session.jsonl"), host);

        RunResult result = Assert.IsType<Stored>(outcome).Result;

        Assert.False(result.IsPassed);
        Assert.Equal(FailReason.HiddenTestsFailed, result.Reason);
        Assert.Contains("a red test", ReadRunFile("check.log"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_lost_build_host_keeps_the_change_and_transcripts_and_stores_no_result()
    {
        Finished recorded = MockSessions.ReadFixture("session.jsonl");
        MockBuildHost host = MockBuildHost.Answering(new Lost("the sandbox is gone"));

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunAsync(new MockSessions(request => MendFee(request, recorded)), host));

        Assert.Contains("the sandbox is gone", stop.Message, StringComparison.Ordinal);
        Assert.Contains("+" + MendedLine, ReadUnfinishedFile("change.diff"), StringComparison.Ordinal);
        Assert.Equal(NameLists(recorded.Output), ReadUnfinishedFile("transcript-1.jsonl"));
        Assert.False(ResultStore.TryRead(RunFolder, out _));
        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_run_that_reached_a_limit_is_stored_with_its_reason()
    {
        RunResult result = Assert.IsType<Stored>(await RunAsync(MockFixture("turn-cap.jsonl"))).Result;

        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.False(result.IsPassed);
        Assert.True(ResultStore.TryRead(RunFolder, out _));
    }

    [Fact]
    public async Task Assert_a_timed_out_run_is_stored_with_the_tokens_it_sent()
    {
        TimedOut cutOff = new TimedOut(Output: Fixture.Read("cut-off.jsonl"), Errors: "");

        RunResult result = Assert.IsType<Stored>(await RunAsync(new MockSessions(_ => cutOff))).Result;

        Assert.Equal(FailReason.TimeCap, result.Reason);
        TokenCount tokens = Assert.Single(result.Usage).Tokens;
        Assert.Equal(30, tokens.CacheRead);
        Assert.False(tokens.IsCostComplete);
    }

    [Fact]
    public async Task Assert_a_stopped_run_stores_no_result()
    {
        Stopped stopped = Assert.IsType<Stopped>(await RunAsync(MockFixture("not-logged-in.jsonl")));

        Assert.Contains("Not logged in", stopped.Reason, StringComparison.Ordinal);
        Assert.Equal(["change.diff", "stopped.jsonl", "transcript-1.jsonl"], ListUnfinishedFiles());
        Assert.Empty(ListRunFiles());
        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_stopped_run_keeps_the_change_it_made()
    {
        Finished stopped = MockSessions.ReadFixture("not-logged-in.jsonl");

        Assert.IsType<Stopped>(await RunAsync(new MockSessions(request => MendFee(request, stopped))));

        Assert.Contains("+" + MendedLine, ReadUnfinishedFile("change.diff"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_stop_whose_diff_throws_keeps_the_transcripts_and_the_error()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no mkfifo.");
        Finished stopped = MockSessions.ReadFixture("not-logged-in.jsonl");

        TicketRunOutcome outcome = await RunAsync(new MockSessions(request => BreakDiff(request, stopped)));

        Assert.IsType<Stopped>(outcome);
        Assert.Equal(["keep-error.txt", "stopped.jsonl", "transcript-1.jsonl"], ListUnfinishedFiles());
        Assert.NotEmpty(ReadUnfinishedFile("keep-error.txt"));
        Assert.Empty(ListRunFiles());
    }

    [Fact]
    public async Task Assert_a_usage_limit_whose_diff_throws_is_still_waited_out()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no mkfifo.");
        Finished limited = MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);

        TicketRunOutcome outcome = await RunAsync(new MockSessions(request => BreakDiff(request, limited)));

        Assert.Equal(new Waiting(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds)), outcome);
        Assert.Equal(["keep-error.txt", "stopped.jsonl", "transcript-1.jsonl"], ListUnfinishedFiles());
    }

    [Fact]
    public async Task Assert_a_usage_limited_run_stores_no_result()
    {
        Finished limited = MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);

        TicketRunOutcome outcome = await RunAsync(new MockSessions(_ => limited));

        Assert.Equal(new Waiting(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds)), outcome);
        Assert.Equal(["change.diff", "stopped.jsonl", "transcript-1.jsonl"], ListUnfinishedFiles());
        Assert.Empty(ListRunFiles());
    }

    [Fact]
    public async Task Assert_a_stopped_repeat_keeps_the_earlier_result_until_one_is_stored()
    {
        await RunAsync(new MockSessions(request => MendFee(request, MockSessions.ReadFixture("session.jsonl"))));
        await RunAsync(MockFixture("not-logged-in.jsonl"));

        Assert.Equal(["change.diff", "check.log", "result.json", "transcript-1.jsonl"], ListRunFiles());
        Assert.Equal(NameLists(Fixture.Read("session.jsonl")), ReadRunFile("transcript-1.jsonl"));
        Assert.Contains("+" + MendedLine, ReadRunFile("change.diff"), StringComparison.Ordinal);
        Assert.Equal(["change.diff", "stopped.jsonl", "transcript-1.jsonl"], ListUnfinishedFiles());

        await RunAsync(MockFixture("turn-cap.jsonl"));

        Assert.Equal(["change.diff", "check.log", "result.json", "transcript-1.jsonl"], ListRunFiles());
        Assert.False(Directory.Exists(UnfinishedFolder), "A stored result removes what was kept.");
    }

    [Fact]
    public async Task Assert_the_session_gets_the_ticket_the_exact_model_and_the_limits()
    {
        MockSessions sessions = MockFixture("session.jsonl");

        await RunAsync(sessions);

        SessionRequest request = Assert.Single(sessions.Requests);
        Assert.Equal(
            $"{MockWriterPrompt.Text}\n\n{MockRepository.TicketTitle}\n\n{MockRepository.SpecText}\n",
            request.Prompt);
        Assert.Equal(MockSessions.ExactModel, request.ExactModel);
        Assert.Equal(20, request.TurnsLeft);
        Assert.Equal(TimeSpan.FromMinutes(5), request.TimeLeft);
        Assert.Equal("1", request.ExtraEnvironment["GIT_CONFIG_NOSYSTEM"]);
        Assert.False(Directory.Exists(request.Folder), "The work folder is removed after the run.");
    }

    [Fact]
    public async Task Assert_the_scope_and_log_lie_outside_the_work_folder()
    {
        MockSessions sessions = new MockSessions(request =>
        {
            Assert.True(File.Exists(request.SettingsFile));
            return MockSessions.ReadFixture("session.jsonl");
        });

        await RunAsync(sessions);

        SessionRequest request = Assert.Single(sessions.Requests);
        string workFolder = Path.GetFullPath(Path.Combine(request.Folder, ".."));
        string guardFolder = Path.GetFullPath(Path.Combine(request.SettingsFile, ".."));
        Assert.Equal(Path.GetDirectoryName(workFolder), Path.GetDirectoryName(guardFolder));
        Assert.NotEqual(workFolder, guardFolder);
        Assert.False(Directory.Exists(guardFolder), "The guard folder is removed after the run.");
    }

    [Fact]
    public async Task Assert_a_shell_call_missing_in_the_log_stops_the_run()
    {
        Finished unguarded = MockSessions.Finish(string.Join(
            '\n',
            GuardedCalls.FormatCall("toolu_missed"),
            GuardedCalls.FormatResult("toolu_missed", "built"),
            Fixture.Read("session.jsonl")));

        Stopped stopped = Assert.IsType<Stopped>(await RunAsync(new MockSessions(_ => unguarded)));

        Assert.Contains("toolu_missed", stopped.Reason, StringComparison.Ordinal);
        Assert.Equal(["change.diff", "stopped.jsonl", "transcript-1.jsonl"], ListUnfinishedFiles());
    }

    [Fact]
    public async Task Assert_a_malformed_call_or_one_without_result_does_not_stop()
    {
        Finished harmless = MockSessions.Finish(string.Join(
            '\n',
            GuardedCalls.FormatCall("toolu_malformed"),
            GuardedCalls.FormatResult("toolu_malformed", GuardedCalls.ValidationError),
            GuardedCalls.FormatCall("toolu_killed"),
            Fixture.Read("session.jsonl")));

        Assert.IsType<Stored>(await RunAsync(new MockSessions(_ => harmless)));
    }

    [Theory]
    [InlineData("session.jsonl", FailReason.None)]
    [InlineData("turn-cap.jsonl", FailReason.TurnCap)]
    public async Task Assert_a_run_with_a_refused_call_keeps_its_reason(string fixture, FailReason reason)
    {
        Finished flagged = MockSessions.Finish(string.Join(
            '\n',
            GuardedCalls.FormatFileCall("toolu_no_match", "Edit", "/etc/x"),
            GuardedCalls.FormatResult("toolu_no_match", GuardedCalls.TextNotFound),
            Fixture.Read(fixture)));

        RunResult result = Assert.IsType<Stored>(await RunAsync(new MockSessions(_ => flagged))).Result;

        Assert.Equal(reason == FailReason.None, result.IsPassed);
        Assert.Equal(reason, result.Reason);
        Assert.Equal(["Edit: /etc/x"], result.Flags);
    }

    [Fact]
    public async Task Assert_the_grade_decides_a_run_with_a_call_without_a_result()
    {
        Finished flagged = MockSessions.Finish(string.Join(
            '\n',
            GuardedCalls.FormatFileCall("toolu_killed", "Read", "/etc/x"),
            Fixture.Read("session.jsonl")));

        RunResult result = Assert.IsType<Stored>(await RunAsync(new MockSessions(_ => flagged))).Result;

        Assert.True(result is { IsPassed: true, HasPassedHidden: true, HasPassedCheck: true });
        Assert.Equal(["Read: /etc/x"], result.Flags);
        Assert.Contains("built", ReadRunFile("check.log"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_in_a_sandbox_only_the_file_tools_are_flagged()
    {
        Finished recorded = MockSessions.Finish(string.Join(
            '\n',
            GuardedCalls.FormatCommand("toolu_shell", "cat /etc/x"),
            GuardedCalls.FormatFileCall("toolu_unjudged", "Read", "/etc/x"),
            Fixture.Read("session.jsonl")));

        TicketRunOutcome outcome =
            await RunAsync(new MockSessions(_ => recorded), MockBuildHost.PassingInSandbox);

        Assert.Equal(["Read: /etc/x"], Assert.IsType<Stored>(outcome).Result.Flags);
    }

    [Fact]
    public async Task Assert_only_in_a_sandbox_the_prompt_tells_how_the_shell_works()
    {
        MockSessions sessions = MockFixture("session.jsonl");

        await RunAsync(sessions, MockBuildHost.Passing);
        await RunAsync(sessions, MockBuildHost.PassingInSandbox);

        string plain = sessions.Requests[0].Prompt;
        string closedIn = sessions.Requests[1].Prompt;
        Assert.DoesNotContain("sandbox", plain, StringComparison.Ordinal);
        Assert.StartsWith(
            "Each of your shell commands runs in a new sandbox",
            closedIn,
            StringComparison.Ordinal);
        Assert.Contains("Ignore the line below about a temporary folder", closedIn, StringComparison.Ordinal);
        Assert.Contains("`git add` and `git commit` do not work there", closedIn, StringComparison.Ordinal);
        Assert.EndsWith($"\n\n{plain}", closedIn, StringComparison.Ordinal);
    }

    private static string NameLists(string output) =>
        MockLaunch.NameMissingLists(output, MockLaunch.Expect(LaunchMode.WithoutSkills));

    private static MockSessions MockFixture(string name) => new MockSessions(_ => MockSessions.ReadFixture(name));

    private static Finished MendFee(SessionRequest request, Finished outcome)
    {
        string file = Path.Combine(request.Folder, MockRepository.CodeFile);
        string mended = File.ReadAllText(file).Replace(
            MockRepository.StartLine,
            MendedLine,
            StringComparison.Ordinal);
        File.WriteAllText(file, mended);
        return outcome;
    }

    private static Finished BreakDiff(SessionRequest request, Finished outcome)
    {
        MockPipe.AddPipeThatGitRefuses(request.Folder);
        return outcome;
    }

    private Task<TicketRunOutcome> RunAsync(MockSessions sessions) =>
        RunAsync(sessions, MockBuildHost.Passing);

    private Task<TicketRunOutcome> RunAsync(MockSessions sessions, MockBuildHost host)
    {
        Limits limits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);
        TicketRun run = new TicketRun(
            _repository.Files,
            sessions,
            MockSessions.LoadModelAsync,
            new RunOptions(_store, limits, host));
        return run.RunAsync(_repository.ReadTicket(), Haiku, repeat: 1);
    }

    private string UnfinishedFolder => Path.Combine(RunFolder, RunRecord.UnfinishedFolder);

    private string ReadRunFile(string name) => File.ReadAllText(Path.Combine(RunFolder, name));

    private string ReadUnfinishedFile(string name) => File.ReadAllText(Path.Combine(UnfinishedFolder, name));

    private IEnumerable<string?> ListUnfinishedFiles() =>
        Directory.EnumerateFiles(UnfinishedFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal);

    private IEnumerable<string?> ListRunFiles() =>
        Directory.EnumerateFiles(RunFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal);
}
