using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FirstStageTests : IDisposable
{
    private const int TriesOfOneRun = 4;

    private static readonly ModelChoice[] Models =
        [ModelChoice.Parse("gpt-oss:20b"), ModelChoice.Parse("qwen3:8b")];

    private static readonly Wrapper[] Wrappers = [Wrapper.ClaudeCode, Wrapper.OpenCode];

    private static readonly string[] StageSetups =
    [
        "gpt-oss=20b@nothink",
        "gpt-oss=20b@nothink~opencode",
        "qwen3=8b@nothink",
        "qwen3=8b@nothink~opencode",
    ];

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockSessions _sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

    public FirstStageTests()
    {
        MockWriterPrompt.Write(_repository.Files);
        foreach (string ticket in ScreenTickets.Names)
        {
            _repository.AddTicket(ticket);
        }
    }

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_each_wrapper_runs_each_model_on_each_first_stage_ticket()
    {
        StageReportResult report = await RunStageAsync(_sessions, Wrappers);

        string[] runs =
        [
            .. new ResultStore(ResultsFolder).ReadAll().Select(result => $"{result.Setup} {result.Ticket}"),
        ];
        string[] expected =
        [
            .. StageSetups.SelectMany(setup => ScreenTickets.Names.Select(ticket => $"{setup} {ticket}")),
        ];
        Assert.Equal(expected.Order(StringComparer.Ordinal), runs.Order(StringComparer.Ordinal));
        Assert.Equal(expected.Length, _sessions.Requests.Count);
        Assert.True(report.HasEveryRun);
    }

    [Fact]
    public async Task Assert_the_first_stage_runs_each_ticket_once_and_records_no_winner()
    {
        StageReportResult report = await RunStageAsync(_sessions, Wrappers);

        Assert.All(new ResultStore(ResultsFolder).ReadAll(), result => Assert.Equal(1, result.Repeat));
        Assert.DoesNotContain("Winner", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Two best", report.Markdown, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(ResultsFolder, StageRecords.SkillsWinnerFile)));
        Assert.True(File.Exists(Path.Combine(ResultsFolder, StageReport.FileName)));
    }

    [Fact]
    public async Task Assert_stage_runs_have_no_skills_reviewer_or_thinking()
    {
        await RunStageAsync(_sessions, Wrappers);

        Assert.All(_sessions.Requests, request =>
        {
            Assert.Equal(Role.Writer, request.Role);
            Assert.Equal(ModelChoice.ThinkingOff, request.Model.Level);
            Assert.Equal(SkillSet.None, request.Skills);
        });
    }

    [Fact]
    public async Task Assert_holed_runs_are_tried_again_and_do_not_end_the_stage()
    {
        MockSessions holed = MockHoledSessions();

        await RunStageAsync(holed, Wrappers);

        int tries = StageSetups.Length * ScreenTickets.Names.Count * TriesOfOneRun;
        Assert.Equal(tries, holed.Requests.Count);
        Assert.Equal(tries, new HoleStore(ResultsFolder).ReadAll().Count);
        Assert.Empty(new ResultStore(ResultsFolder).ReadAll());
    }

    [Fact]
    public async Task Assert_a_run_thrown_out_for_a_hole_does_not_end_the_stage()
    {
        int calls = 0;
        MockSessions sessions = new MockSessions(request => calls++ < TriesOfOneRun
            ? MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl"))
            : MockSessions.ReadFixture("session.jsonl"));

        StageReportResult report = await RunStageAsync(sessions, Wrappers);

        Assert.Equal(StageSetups.Length * ScreenTickets.Names.Count - 1 + TriesOfOneRun, sessions.Requests.Count);
        Assert.Equal(
            StageSetups.Length * ScreenTickets.Names.Count - 1,
            new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.False(report.HasEveryRun);
        Assert.Contains(
            "gpt-oss=20b@nothink on 2-1-opening-hours, repeat 1: Nothing stored, a hole in the guard",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_invalid_operation_that_a_run_throws_stores_nothing_and_the_stage_goes_on() =>
        await AssertThrowingRunGoesOnAsync(message => new InvalidOperationException(message));

    [Fact]
    public async Task Assert_an_io_error_that_a_run_throws_stores_nothing_and_the_stage_goes_on() =>
        await AssertThrowingRunGoesOnAsync(message => new IOException(message));

    [Fact]
    public async Task Assert_the_runs_that_store_nothing_are_listed_at_the_end()
    {
        StageReportResult report = await RunStageAsync(MockHoledSessions(), Wrappers);

        Assert.Contains("## Runs that stored nothing", report.Markdown, StringComparison.Ordinal);
        Assert.All(ScreenTickets.Names, ticket => Assert.Contains(
            $"- gpt-oss=20b@nothink on {ticket}, repeat 1: Nothing stored, a hole in the guard",
            report.Markdown,
            StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_cancelled_run_ends_the_stage_at_once()
    {
        MockSessions cancelled = new MockSessions(_ => throw new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() => RunStageAsync(cancelled, Wrappers));

        Assert.Single(cancelled.Requests);
    }

    [Fact]
    public async Task Assert_a_stopped_stage_still_reports_the_stored_runs_it_did_not_reach()
    {
        await RunStageAsync(_sessions, Wrappers);
        DeleteStoredRuns(0);
        MockSessions broken = new MockSessions(_ => MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(broken, Wrappers);

        Assert.False(report.HasEveryRun);
        Assert.Contains("| claude | gpt-oss:20b@nothink | 3 of 4 | 1 |", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("| opencode | qwen3:8b@nothink | 4 of 4 | 0 |", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_second_call_starts_no_session()
    {
        await RunStageAsync(_sessions, Wrappers);
        int sessions = _sessions.Requests.Count;

        await RunStageAsync(_sessions, Wrappers);

        Assert.Equal(sessions, _sessions.Requests.Count);
    }

    [Theory]
    [InlineData("haiku", "A Claude model is refused")]
    [InlineData("gpt-oss:20b,sonnet@low", "A Claude model is refused")]
    public async Task Assert_a_claude_model_is_refused(string models, string refusal)
    {
        ExitCode exitCode = await CallAsync("--wrappers", "claude", "--models", models);

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_call_without_models_is_refused()
    {
        ExitCode exitCode = await CallAsync("--wrappers", "claude");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains("no local model is picked by default", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("--models gpt-oss:20b", "--models needs --wrappers, --wrappers-skills or --finals")]
    [InlineData("--wrappers claude --models gpt-oss:20b qwen3:8b", "take no qwen3:8b")]
    [InlineData("--wrappers claude --models gpt-oss:20b --repeats 3", "take no --repeats")]
    [InlineData("--wrappers claude --models gpt-oss:20b@think", "Thinking is off")]
    [InlineData("--wrappers claude --models gpt-oss:20b --builds local", "Not possible with --builds local")]
    public async Task Assert_a_call_the_stage_cannot_make_is_refused(string arguments, string refusal)
    {
        ExitCode exitCode = await CallAsync(arguments.Split(' '));

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public void Assert_a_setup_without_a_wrapper_uses_the_recorded_one_else_claude_code()
    {
        string[] arguments = ["gpt-oss:20b+skills", "--results", ResultsFolder];
        Setup unrecorded = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);
        TestFile.Write(Path.Combine(ResultsFolder, StageRecords.SkillsWinnerFile), "opencode\n");

        Winners recorded = new StageRecords(ResultsFolder).ReadWinners();

        Assert.Equal(Wrapper.ClaudeCode, unrecorded.LocalWrapper);
        Assert.Equal(Wrapper.OpenCode, Setup.Parse("gpt-oss:20b+skills").Resolve(recorded).LocalWrapper);
        Setup recordedSetup = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);
        Assert.Equal(Wrapper.OpenCode, recordedSetup.LocalWrapper);
    }

    [Fact]
    public void Assert_a_damaged_winner_file_stops_a_run_that_needs_it_and_names_the_file()
    {
        string winnerFile = Path.Combine(ResultsFolder, StageRecords.SkillsWinnerFile);
        TestFile.Write(winnerFile, "not-a-wrapper\n");

        FormatException refused = Assert.Throws<FormatException>(() =>
            CommandLine.Parse(["gpt-oss:20b+skills", "--results", ResultsFolder], _repository.Files));

        Assert.Contains(winnerFile, refused.Message, StringComparison.Ordinal);
        Assert.Contains("Delete the file", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_damaged_winner_file_does_not_stop_a_claude_setup_that_needs_no_winner()
    {
        TestFile.Write(Path.Combine(ResultsFolder, StageRecords.SkillsWinnerFile), "not-a-wrapper\n");

        string[] arguments = ["haiku+skills", "--results", ResultsFolder];

        Setup setup = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);

        Assert.Equal(Wrapper.ClaudeCode, setup.LocalWrapper);
    }

    private static MockSessions MockHoledSessions() => new MockSessions(request =>
        MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl")));

    private Task<StageReportResult> RunStageAsync(MockSessions sessions, Wrapper[] wrappers)
    {
        (TicketRun run, RepeatedRuns repeated) = MockStageRuns.Create(
            _repository.Files,
            sessions,
            new MockTime(DateTimeOffset.UnixEpoch),
            _output,
            MockSessions.LoadModelAsync);
        return new FirstStage(repeated, run, _repository.Files, ResultsFolder).RunAsync(wrappers, Models);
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

        StageReportResult report = await RunStageAsync(sessions, Wrappers);

        Assert.Equal(StageSetups.Length * ScreenTickets.Names.Count - 1 + TriesOfOneRun, sessions.Requests.Count);
        Assert.Equal(
            StageSetups.Length * ScreenTickets.Names.Count - 1,
            new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.Contains(
            "gpt-oss=20b@nothink on 2-1-opening-hours, repeat 1: Stopped, nothing stored: broken again",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private Task<ExitCode> CallAsync(params string[] arguments) =>
        MockCommandLine.Create(_sessions, _output)
            .RunAsync(arguments, _repository.Files.ProjectFolder);
}
