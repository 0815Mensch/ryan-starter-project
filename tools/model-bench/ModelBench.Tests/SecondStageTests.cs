using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SecondStageTests : IDisposable
{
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

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly MockSessions _sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

    public SecondStageTests()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        foreach (string ticket in FirstStage.TicketNames)
        {
            _repository.AddTicket(ticket);
        }

        foreach (Ticket ticket in Ticket.ReadAll(_repository.Files.BenchFolder))
        {
            MockSkills.WriteStory(ticket);
        }
    }

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_each_wrapper_runs_each_model_once_on_each_first_stage_ticket_by_handoff()
    {
        StageReportResult report = await RunStageAsync();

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
        Assert.StartsWith("# Second stage\n", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("Reviews are by handoff", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("| Passed and followed | Passed, not followed |", report.Markdown, StringComparison.Ordinal);
        Assert.Equal(report.Markdown, ReadRecord(StageReport.SkillsFileName));
    }

    [Fact]
    public async Task Assert_second_stage_runs_have_skills_and_no_reviewer_or_thinking()
    {
        await RunStageAsync();

        Assert.NotEmpty(_sessions.Requests);
        Assert.All(_sessions.Requests, request =>
        {
            Assert.Equal(Role.Writer, request.Role);
            Assert.Equal(ModelChoice.ThinkingOff, request.Model.Level);
            Assert.Equal(SkillSet.WithoutSubagents, request.Skills);
        });
    }

    [Fact]
    public async Task Assert_the_second_stage_needs_no_recorded_two_best_and_records_no_winner()
    {
        WriteRecord(StageRecords.WinnerFile, "pi\n");
        WriteRecord(StageReport.FileName, "# First stage\n");

        StageReportResult report = await RunStageAsync();

        Assert.True(report.HasEveryRun);
        Assert.DoesNotContain("Winner", report.Markdown, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(ResultsFolder, StageRecords.SkillsWinnerFile)));
        Assert.Equal("pi\n", ReadRecord(StageRecords.WinnerFile));
        Assert.Equal("# First stage\n", ReadRecord(StageReport.FileName));
    }

    [Theory]
    [InlineData("--wrappers-skills")]
    [InlineData("--finals")]
    public async Task Assert_it_is_refused_while_skills_are_not_built_for_a_named_wrapper(string stage)
    {
        ExitCode exitCode = await CallAsync(
            MockSkillsLaunches.WithoutQwen,
            stage, "claude,qwen", "--models", "gpt-oss:20b");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains("skills in the wrapper qwen", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("--wrappers-skills claude --models haiku", "A Claude model is refused")]
    [InlineData("--finals claude,opencode --models gpt-oss:20b,sonnet@low", "A Claude model is refused")]
    [InlineData("--wrappers-skills claude", "no local model is picked by default")]
    [InlineData("--finals claude,opencode --models gpt-oss:20b@think", "Thinking is off")]
    [InlineData("--wrappers-skills claude --wrappers claude --models gpt-oss:20b", "one stage at a time")]
    [InlineData("--finals claude --wrappers-skills claude --models gpt-oss:20b", "one stage at a time")]
    [InlineData("--wrappers-skills claude --models gpt-oss:20b --repeats 3", "take no --repeats")]
    [InlineData("--finals claude,opencode --models gpt-oss:20b --builds bwrap", "Not possible with --builds bwrap")]
    public async Task Assert_a_claude_model_or_a_call_without_models_is_refused(string arguments, string refusal)
    {
        ExitCode exitCode = await CallAsync(arguments.Split(' '));

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public void Assert_a_setup_with_skills_uses_the_winner_with_skills_else_claude_code()
    {
        string[] arguments = [LocalSetup, "--results", ResultsFolder];
        Setup unrecorded = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);
        WriteRecord(StageRecords.SkillsWinnerFile, "qwen\n");

        Winners recorded = new StageRecords(ResultsFolder).ReadWinners();

        Assert.Equal(Wrapper.ClaudeCode, unrecorded.LocalWrapper);
        Assert.Equal(Wrapper.Qwen, Setup.Parse(LocalSetup).Resolve(recorded).LocalWrapper);
        FormatException refused = Assert.Throws<FormatException>(
            () => CommandLine.Parse(arguments, _repository.Files, MockSkillsLaunches.WithoutQwen));
        Assert.Contains("skills in the wrapper qwen", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_setup_without_skills_still_uses_the_first_stages_winner()
    {
        WriteRecord(StageRecords.WinnerFile, "opencode\n");
        WriteRecord(StageRecords.SkillsWinnerFile, "claude\n");

        Winners recorded = new StageRecords(ResultsFolder).ReadWinners();

        Assert.Equal(Wrapper.OpenCode, Setup.Parse("gpt-oss:20b").Resolve(recorded).LocalWrapper);
        Assert.Equal(Wrapper.ClaudeCode, Setup.Parse(LocalSetup).Resolve(recorded).LocalWrapper);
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
        StageCall stage = new StageCall(Wrappers, [Models[0]]) { Method = ReviewMethod.Handoff };

        StageReportResult report = Write(stage, [result with { Ticket = FirstStage.TicketNames[0], Key = CurrentKey }]);

        Assert.Equal(3, result.ServerRequests);
        Assert.Contains(
            "| claude | gpt-oss:20b@nothink | 0 of 4 | 1 | 3 | none | 3 | 600 | 60 |",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private static StageReportResult Write(StageCall call, IReadOnlyList<RunResult> results)
    {
        Dictionary<StageRun, RunKey> currentKeys = results.ToDictionary(
            result => new StageRun(Setup: result.Setup, Ticket: result.Ticket),
            _ => CurrentKey);
        return StageReport.Write(results, call, currentKeys);
    }

    private Task<StageReportResult> RunStageAsync()
    {
        RunOptions options = new RunOptions(
            new ResultStore(ResultsFolder),
            MockReviewedRun.UsualLimits,
            MockBuildHost.PassingAs(BuildPlace.Sandbox));
        TicketRun run = new TicketRun(_repository.Files, _sessions, MockSessions.LoadModelAsync, options);
        RepeatedRuns repeated = new RepeatedRuns(run, options, TimeProvider.System, _output);
        return new SecondStage(repeated, run, _repository.Files, ResultsFolder).RunAsync(Wrappers, Models);
    }

    private Task<ExitCode> CallAsync(params string[] arguments) => CallAsync(SkillsLaunches.Usual, arguments);

    private Task<ExitCode> CallAsync(SkillsLaunches skillsLaunches, params string[] arguments) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
        { SkillsLaunches = skillsLaunches }.RunAsync(arguments, _repository.Files.ProjectFolder);

    private void WriteRecord(string file, string text) => TestFile.Write(Path.Combine(ResultsFolder, file), text);

    private string ReadRecord(string file) => File.ReadAllText(Path.Combine(ResultsFolder, file));
}
