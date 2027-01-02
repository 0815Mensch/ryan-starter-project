using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ScreenTests : IDisposable
{
    private const int TriesOfOneRun = 4;

    private const string LocalSetup = "gpt-oss:20b+skills";

    private const string SubagentCall =
        """{"model":"gpt-oss:20b","max_tokens":100,"messages":[{"role":"user","content":"Read the story"}]}""";

    private static readonly Wrapper[] Wrappers = [Wrapper.ClaudeCode, Wrapper.OpenCode];

    private static readonly ModelChoice[] Models =
        [ModelChoice.Parse("gpt-oss:20b"), ModelChoice.Parse("qwen3:8b")];

    private static readonly string[] StageSetups =
    [
        "gpt-oss=20b@nothink+skills",
        "gpt-oss=20b@nothink+skills~opencode",
        "qwen3=8b@nothink+skills",
        "qwen3=8b@nothink+skills~opencode",
    ];

    private static readonly RunKey CurrentKey = new RunKey(Ticket: "ticket-key", Shared: "shared-key");

    private readonly MockRepository _repository = MockStageRepository.Create();

    private readonly StringWriter _output = new StringWriter();

    private readonly MockSessions _sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_the_screen_runs_each_ticket_once_by_handoff_and_saves_screen_md()
    {
        StageReportResult report = await RunStageAsync(_sessions);

        RunResult[] stored = [.. new ResultStore(ResultsFolder).ReadAll()];
        string[] expected =
        [
            .. StageSetups.SelectMany(setup => ScreenTickets.Names.Select(ticket => $"{setup} {ticket}")),
        ];
        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            stored.Select(result => $"{result.Setup} {result.Ticket}").Order(StringComparer.Ordinal));
        Assert.All(stored, result => Assert.Equal(1, result.Repeat));
        Assert.Equal(expected.Length, _sessions.Requests.Count);
        Assert.True(report.HasEveryRun);
        Assert.StartsWith("# Screen\n", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("Reviews are by handoff", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("| Passed and followed | Passed, not followed |", report.Markdown, StringComparison.Ordinal);
        Assert.Equal(report.Markdown, ReadRecord("screen.md"));
    }

    [Fact]
    public async Task Assert_screen_runs_have_skills_and_no_reviewer_or_thinking()
    {
        await RunStageAsync(_sessions);

        Assert.NotEmpty(_sessions.Requests);
        Assert.All(_sessions.Requests, request =>
        {
            Assert.Equal(Role.Writer, request.Role);
            Assert.Equal(ModelChoice.ThinkingOff, request.Model.Level);
            Assert.Equal(SkillSet.WithoutSubagents, request.Skills);
        });
    }

    [Fact]
    public async Task Assert_the_screen_records_no_winner()
    {
        StageReportResult report = await RunStageAsync(_sessions);

        Assert.DoesNotContain("Winner", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Two best", report.Markdown, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(ResultsFolder, StageRecords.WinnerFile)));
    }

    [Fact]
    public async Task Assert_holed_runs_are_tried_again_and_do_not_end_the_screen()
    {
        MockSessions holed = MockHoledSessions();

        await RunStageAsync(holed);

        int tries = StageSetups.Length * ScreenTickets.Names.Count * TriesOfOneRun;
        Assert.Equal(tries, holed.Requests.Count);
        Assert.Equal(tries, new HoleStore(ResultsFolder).ReadAll().Count);
        Assert.Empty(new ResultStore(ResultsFolder).ReadAll());
    }

    [Fact]
    public async Task Assert_a_run_thrown_out_for_a_hole_does_not_end_the_screen()
    {
        int calls = 0;
        MockSessions sessions = new MockSessions(request => calls++ < TriesOfOneRun
            ? MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl"))
            : MockSessions.ReadFixture("session.jsonl"));

        StageReportResult report = await RunStageAsync(sessions);

        Assert.Equal(StageSetups.Length * ScreenTickets.Names.Count - 1 + TriesOfOneRun, sessions.Requests.Count);
        Assert.Equal(
            StageSetups.Length * ScreenTickets.Names.Count - 1,
            new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.False(report.HasEveryRun);
        Assert.Contains(
            "gpt-oss=20b@nothink+skills on 2-1-opening-hours, repeat 1: Nothing stored, a hole in the guard",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_sandbox_that_is_still_there_ends_the_screen_without_another_try()
    {
        MockSessions sessions = new MockSessions(_ => throw new SandboxLeftException("still there"));

        await Assert.ThrowsAsync<SandboxLeftException>(() => RunStageAsync(sessions));

        Assert.Single(sessions.Requests);
    }

    [Fact]
    public async Task Assert_an_invalid_operation_that_a_run_throws_stores_nothing_and_the_screen_goes_on() =>
        await AssertThrowingRunGoesOnAsync(message => new InvalidOperationException(message));

    [Fact]
    public async Task Assert_an_io_error_that_a_run_throws_stores_nothing_and_the_screen_goes_on() =>
        await AssertThrowingRunGoesOnAsync(message => new IOException(message));

    [Fact]
    public async Task Assert_the_runs_that_store_nothing_are_listed_at_the_end()
    {
        StageReportResult report = await RunStageAsync(MockHoledSessions());

        Assert.Contains("## Runs that stored nothing", report.Markdown, StringComparison.Ordinal);
        Assert.All(ScreenTickets.Names, ticket => Assert.Contains(
            $"- gpt-oss=20b@nothink+skills on {ticket}, repeat 1: Nothing stored, a hole in the guard",
            report.Markdown,
            StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_cancelled_run_ends_the_screen_at_once()
    {
        MockSessions cancelled = new MockSessions(_ => throw new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() => RunStageAsync(cancelled));

        Assert.Single(cancelled.Requests);
    }

    [Fact]
    public async Task Assert_a_stopped_screen_still_reports_the_stored_runs_it_did_not_reach()
    {
        await RunStageAsync(_sessions);
        DeleteStoredRuns(0);
        MockSessions broken = new MockSessions(_ => MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(broken);

        Assert.False(report.HasEveryRun);
        Assert.Contains("| claude | gpt-oss:20b@nothink | 0 of 4 | 3 | 1 |", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("| opencode | qwen3:8b@nothink | 0 of 4 | 4 | 0 |", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_second_call_starts_no_session()
    {
        await RunStageAsync(_sessions);
        int sessions = _sessions.Requests.Count;

        await RunStageAsync(_sessions);

        Assert.Equal(sessions, _sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_subagent_requests_and_tokens_count_to_their_session()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(
            LocalSetup,
            new TextAnswer("Start a subagent.") { InputTokens = 100, OutputTokens = 10 },
            new TextAnswer("The subagent's answer.") { InputTokens = 200, OutputTokens = 20 },
            new TextAnswer("READY") { InputTokens = 300, OutputTokens = 30 });
        run.Work = async call =>
        {
            await call.AskModelAsync();
            await call.AskModelAsync(SubagentCall);
            return await call.AnswerAsync("READY");
        };
        RunResult result = await run.RunToResultAsync();
        StageCall stage = new StageCall(Wrappers, [Models[0]]);

        StageReportResult report = Write(stage, [result with { Ticket = ScreenTickets.Names[0], Key = CurrentKey }]);

        Assert.Equal(3, result.ServerRequests);
        Assert.Contains(
            "| claude | gpt-oss:20b@nothink | 0 of 4 | 1 | 3 | none | 3 | 600 | 60 |",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private static MockSessions MockHoledSessions() => new MockSessions(request =>
        MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl")));

    private static StageReportResult Write(StageCall call, IReadOnlyList<RunResult> results)
    {
        Dictionary<StageRun, RunKey> currentKeys = results.ToDictionary(
            result => new StageRun(Setup: result.Setup, Ticket: result.Ticket),
            _ => CurrentKey);
        return StageReport.Write(results, call, currentKeys);
    }

    private Task<StageReportResult> RunStageAsync(MockSessions sessions) =>
        RunStageAsync(sessions, new StageCall(Wrappers, Models));

    private Task<StageReportResult> RunStageAsync(MockSessions sessions, StageCall call)
    {
        (TicketRun run, RepeatedRuns repeated) = MockStageRuns.Create(
            _repository.Files,
            sessions,
            new MockTime(DateTimeOffset.UnixEpoch),
            _output,
            MockSessions.LoadModelAsync);
        return new StageRuns(repeated, run, _repository.Files, ResultsFolder).RunAsync(call);
    }

    private string RunFolderOfPlanned(int planned)
    {
        Setup setup = new StageCall(Wrappers, Models).ListSetups().ElementAt(planned / ScreenTickets.Names.Count);
        return new ResultStore(ResultsFolder).RunFolder(
            ScreenTickets.Names[planned % ScreenTickets.Names.Count],
            setup,
            repeat: 1,
            BuildPlace.Sandbox);
    }

    private void DeleteStoredRuns(params int[] planned)
    {
        foreach (int run in planned)
        {
            Directory.Delete(RunFolderOfPlanned(run), recursive: true);
        }
    }

    private async Task AssertThrowingRunGoesOnAsync(Func<string, Exception> thrown)
    {
        const string message = "broken\nagain";
        int calls = 0;
        MockSessions sessions = new MockSessions(_ =>
        {
            if (calls++ < TriesOfOneRun)
            {
                throw thrown(message);
            }
            return MockSessions.ReadFixture("session.jsonl");
        });

        StageReportResult report = await RunStageAsync(sessions);

        Assert.Equal(StageSetups.Length * ScreenTickets.Names.Count - 1 + TriesOfOneRun, sessions.Requests.Count);
        Assert.Equal(
            StageSetups.Length * ScreenTickets.Names.Count - 1,
            new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.Contains(
            "gpt-oss=20b@nothink+skills on 2-1-opening-hours, repeat 1: Stopped, nothing stored: broken again",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private void WriteRecord(string file, string text) => TestFile.Write(Path.Combine(ResultsFolder, file), text);

    private string ReadRecord(string file) => File.ReadAllText(Path.Combine(ResultsFolder, file));
}
