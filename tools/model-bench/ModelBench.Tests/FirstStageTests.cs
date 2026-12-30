using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FirstStageTests : IDisposable
{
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
        foreach (string ticket in FirstStage.TicketNames)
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
            .. StageSetups.SelectMany(setup => FirstStage.TicketNames.Select(ticket => $"{setup} {ticket}")),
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
        Assert.False(File.Exists(Path.Combine(ResultsFolder, StageRecords.WinnerFile)));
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
    public async Task Assert_three_runs_in_a_row_that_store_nothing_end_the_stage()
    {
        MockSessions broken = new MockSessions(_ => MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(broken, Wrappers);

        Assert.Equal(3, broken.Requests.Count);
        Assert.False(report.HasEveryRun);
    }

    [Fact]
    public async Task Assert_a_hole_in_the_guard_counts_toward_the_runs_that_end_the_stage()
    {
        MockSessions holed = new MockSessions(request =>
            MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl")));

        await RunStageAsync(holed, Wrappers);

        Assert.Equal(3, holed.Requests.Count);
        Assert.Equal(3, new HoleStore(ResultsFolder).ReadAll().Count);
        Assert.Empty(new ResultStore(ResultsFolder).ReadAll());
    }

    [Fact]
    public async Task Assert_a_run_that_stores_nothing_does_not_end_the_stage()
    {
        int calls = 0;
        MockSessions sessions = new MockSessions(_ =>
            calls++ == 0 ? MockSessions.Finish("") : MockSessions.ReadFixture("session.jsonl"));

        StageReportResult report = await RunStageAsync(sessions, Wrappers);

        Assert.Equal(StageSetups.Length * FirstStage.TicketNames.Count, sessions.Requests.Count);
        Assert.Equal(
            StageSetups.Length * FirstStage.TicketNames.Count - 1,
            new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.False(report.HasEveryRun);
        Assert.Contains(
            "gpt-oss=20b@nothink on 1-1-due-day-fee: Stopped, nothing stored:",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_stored_run_starts_the_count_again()
    {
        int calls = 0;
        MockSessions sessions = new MockSessions(_ =>
            calls++ % 3 == 2 ? MockSessions.ReadFixture("session.jsonl") : MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(sessions, Wrappers);

        Assert.Equal(StageSetups.Length * FirstStage.TicketNames.Count, sessions.Requests.Count);
        Assert.Equal(5, new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.False(report.HasEveryRun);
    }

    [Fact]
    public async Task Assert_a_reused_run_starts_the_count_again()
    {
        await RunStageAsync(_sessions, Wrappers);
        DeleteStoredRuns(0, 1, 3, 4);
        MockSessions broken = new MockSessions(_ => MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(broken, Wrappers);

        Assert.Equal(4, broken.Requests.Count);
        Assert.Contains(
            "gpt-oss=20b@nothink on 3-3-loan-limit: Stopped, nothing stored:",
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
    public async Task Assert_three_failures_at_the_end_leave_no_run_unattempted()
    {
        await RunStageAsync(_sessions, Wrappers);
        DeleteStoredRuns(13, 14, 15);
        MockSessions broken = new MockSessions(_ => MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(broken, Wrappers);

        Assert.Equal(3, broken.Requests.Count);
        Assert.DoesNotContain("Runs not attempted", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_runs_that_store_nothing_are_listed_at_the_end()
    {
        MockSessions broken = new MockSessions(_ => MockSessions.Finish(""));

        StageReportResult report = await RunStageAsync(broken, Wrappers);

        Assert.Contains("## Runs that stored nothing", report.Markdown, StringComparison.Ordinal);
        Assert.Contains(
            "- gpt-oss=20b@nothink on 1-1-due-day-fee: Stopped, nothing stored:",
            report.Markdown,
            StringComparison.Ordinal);
        Assert.Contains("Runs not attempted: 13.", report.Markdown, StringComparison.Ordinal);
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
        string[] arguments = ["gpt-oss:20b", "--results", ResultsFolder];
        Setup unrecorded = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);
        TestFile.Write(Path.Combine(ResultsFolder, StageRecords.WinnerFile), "opencode\n");

        Winners recorded = new StageRecords(ResultsFolder).ReadWinners();

        Assert.Equal(Wrapper.ClaudeCode, unrecorded.LocalWrapper);
        Assert.Equal(Wrapper.OpenCode, Setup.Parse("gpt-oss:20b").Resolve(recorded).LocalWrapper);
        Setup recordedSetup = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);
        Assert.Equal(Wrapper.OpenCode, recordedSetup.LocalWrapper);
    }

    [Fact]
    public void Assert_a_damaged_winner_file_stops_a_run_that_needs_it_and_names_the_file()
    {
        string winnerFile = Path.Combine(ResultsFolder, StageRecords.WinnerFile);
        TestFile.Write(winnerFile, "not-a-wrapper\n");

        FormatException refused = Assert.Throws<FormatException>(() =>
            CommandLine.Parse(["gpt-oss:20b", "--results", ResultsFolder], _repository.Files));

        Assert.Contains(winnerFile, refused.Message, StringComparison.Ordinal);
        Assert.Contains("Delete the file", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_damaged_winner_file_does_not_stop_a_claude_setup_that_needs_no_winner()
    {
        TestFile.Write(Path.Combine(ResultsFolder, StageRecords.WinnerFile), "not-a-wrapper\n");

        Setup setup = Assert.Single(CommandLine.Parse(["haiku", "--results", ResultsFolder], _repository.Files).Setups);

        Assert.Equal(Wrapper.ClaudeCode, setup.LocalWrapper);
    }

    private Task<StageReportResult> RunStageAsync(MockSessions sessions, Wrapper[] wrappers)
    {
        RunOptions options = new RunOptions(
            new ResultStore(ResultsFolder),
            MockReviewedRun.UsualLimits,
            MockBuildHost.PassingAs(BuildPlace.Sandbox));
        TicketRun run = new TicketRun(_repository.Files, sessions, MockSessions.LoadModelAsync, options);
        RepeatedRuns repeated = new RepeatedRuns(run, options, TimeProvider.System, _output);
        return new FirstStage(repeated, run, _repository.Files, ResultsFolder).RunAsync(wrappers, Models);
    }

    private string RunFolderOfPlanned(int planned)
    {
        Setup setup = new StageCall(Wrappers, Models).ListSetups().ElementAt(planned / FirstStage.TicketNames.Count);
        return new ResultStore(ResultsFolder).RunFolder(
            FirstStage.TicketNames[planned % FirstStage.TicketNames.Count],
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
            if (calls++ == 0)
            {
                throw thrown(message);
            }
            return MockSessions.ReadFixture("session.jsonl");
        });

        StageReportResult report = await RunStageAsync(sessions, Wrappers);

        Assert.Equal(StageSetups.Length * FirstStage.TicketNames.Count, sessions.Requests.Count);
        Assert.Equal(
            StageSetups.Length * FirstStage.TicketNames.Count - 1,
            new ResultStore(ResultsFolder).ReadAll().Count);
        Assert.Contains(
            "gpt-oss=20b@nothink on 1-1-due-day-fee: Stopped, nothing stored: broken again",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private Task<ExitCode> CallAsync(params string[] arguments) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
            .RunAsync(arguments, _repository.Files.ProjectFolder);
}
