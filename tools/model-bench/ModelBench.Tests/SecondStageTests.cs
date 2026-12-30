using System.Globalization;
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
    private const string TwoBestRecord = "claude\nopencode\n";

    private const string LocalSetup = "gpt-oss:20b+skills";

    private const string SubagentCall =
        """{"model":"gpt-oss:20b","max_tokens":100,"messages":[{"role":"user","content":"Read the story"}]}""";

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
    public async Task Assert_each_of_the_two_best_runs_each_model_on_each_first_stage_ticket_with_skills()
    {
        WriteRecord(StageRecords.TwoBestFile, TwoBestRecord);

        StageReportResult report = Assert.IsType<SecondStageDone>(await RunStageAsync()).Report;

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
        Assert.Contains("Winner with skills: ", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Two best", report.Markdown, StringComparison.Ordinal);
        Assert.Equal(report.Markdown, ReadRecord(StageReport.SkillsFileName));
    }

    [Fact]
    public async Task Assert_second_stage_runs_have_skills_and_no_reviewer_or_thinking()
    {
        WriteRecord(StageRecords.TwoBestFile, TwoBestRecord);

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
    public Task Assert_it_is_refused_while_nothing_is_recorded() => AssertRefusedWithoutTwoBestAsync();

    [Theory]
    [InlineData("claude\n")]
    [InlineData("claude\nclaude\n")]
    public Task Assert_it_is_refused_while_no_two_best_are_recorded(string record)
    {
        WriteRecord(StageRecords.TwoBestFile, record);

        return AssertRefusedWithoutTwoBestAsync();
    }

    [Fact]
    public async Task Assert_a_damaged_two_best_file_is_refused_and_names_the_file()
    {
        string twoBestFile = Path.Combine(ResultsFolder, StageRecords.TwoBestFile);
        WriteRecord(StageRecords.TwoBestFile, "claude\nnot-a-wrapper\n");

        ExitCode exitCode = await CallAsync("--wrappers-skills", "--models", "gpt-oss:20b");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(twoBestFile, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Correct the file", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public async Task Assert_it_is_refused_while_skills_are_not_built_for_one_of_the_two()
    {
        WriteRecord(StageRecords.TwoBestFile, "claude\nqwen\n");

        ExitCode exitCode =
            await CallAsync(MockSkillsLaunches.WithoutQwen, "--wrappers-skills", "--models", "gpt-oss:20b");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains("skills in the wrapper qwen", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("--wrappers-skills --models haiku", "A Claude model is refused")]
    [InlineData("--wrappers-skills --models gpt-oss:20b,sonnet@low", "A Claude model is refused")]
    [InlineData("--wrappers-skills", "no local model is picked by default")]
    [InlineData("--wrappers-skills --models gpt-oss:20b@think", "Thinking is off")]
    [InlineData("--wrappers-skills --wrappers claude --models gpt-oss:20b", "takes no --wrappers")]
    [InlineData("--wrappers-skills --models gpt-oss:20b --repeats 3", "take no --repeats")]
    [InlineData("--wrappers-skills --models gpt-oss:20b --builds bwrap", "Not possible with --builds bwrap")]
    public async Task Assert_a_claude_model_or_a_call_without_models_is_refused(string arguments, string refusal)
    {
        WriteRecord(StageRecords.TwoBestFile, TwoBestRecord);

        ExitCode exitCode = await CallAsync(arguments.Split(' '));

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("claude=3 opencode=2", 100, "claude")]
    [InlineData("claude=2 opencode=2", 10, "opencode")]
    [InlineData("opencode=2 codex=2", 100, "codex")]
    public async Task Assert_the_winner_with_skills_follows_the_first_stages_order(
        string passedRuns,
        long firstTokens,
        string winner)
    {
        (Wrapper Wrapper, int Passed)[] ran =
        [
            .. passedRuns.Split(' ').Select(text => text.Split('=')).Select(parts =>
                (WrapperNames.Parse(parts[0]), int.Parse(parts[1], CultureInfo.InvariantCulture))),
        ];
        StageCall call = StageCall.WithSkills(new Pair(First: ran[0].Wrapper, Second: ran[1].Wrapper), [Models[0]]);

        StageReportResult report = await SaveWithSkillsAsync(
            call,
            [
                .. Runs(call, ran[0].Wrapper, ran[0].Passed, firstTokens),
                .. Runs(call, ran[1].Wrapper, ran[1].Passed, tokens: 50),
            ]);

        Assert.Equal(new Chosen(WrapperNames.Parse(winner)), report.Winner);
        Assert.Equal(winner + "\n", ReadRecord(StageRecords.SkillsWinnerFile));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(2, 3)]
    public async Task Assert_no_passed_run_or_a_missing_result_names_none_and_keeps_the_record(
        int passed,
        int stored)
    {
        WriteRecord(StageRecords.SkillsWinnerFile, "pi\n");
        StageCall call = StageCall.WithSkills(
            new Pair(First: Wrapper.ClaudeCode, Second: Wrapper.OpenCode),
            [Models[0]]);

        StageReportResult report = await SaveWithSkillsAsync(
            call,
            [
                .. Runs(call, Wrapper.ClaudeCode, passed),
                .. Runs(call, Wrapper.OpenCode, passed).Take(stored),
            ]);

        Assert.IsType<NoWinner>(report.Winner);
        Assert.Contains("Winner with skills: none", report.Markdown, StringComparison.Ordinal);
        Assert.Equal("pi\n", ReadRecord(StageRecords.SkillsWinnerFile));
    }

    [Fact]
    public async Task Assert_the_first_stages_winner_record_is_untouched()
    {
        WriteRecord(StageRecords.WinnerFile, "pi\n");
        WriteRecord(StageRecords.TwoBestFile, TwoBestRecord);
        WriteRecord(StageReport.FileName, "# First stage\n");

        await RunStageAsync();

        Assert.True(File.Exists(Path.Combine(ResultsFolder, StageRecords.SkillsWinnerFile)));
        Assert.Equal("pi\n", ReadRecord(StageRecords.WinnerFile));
        Assert.Equal(TwoBestRecord, ReadRecord(StageRecords.TwoBestFile));
        Assert.Equal("# First stage\n", ReadRecord(StageReport.FileName));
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
        StageCall stage = StageCall.WithSkills(
            new Pair(First: Wrapper.ClaudeCode, Second: Wrapper.OpenCode),
            [Models[0]]);

        StageReportResult report = Write(stage, [result with { Ticket = FirstStage.TicketNames[0], Key = CurrentKey }]);

        Assert.Equal(3, result.ServerRequests);
        Assert.Contains(
            "| claude | gpt-oss:20b@nothink | 1 of 4 | 3 | none | 3 | 600 | 60 |",
            report.Markdown,
            StringComparison.Ordinal);
    }

    private static IEnumerable<RunResult> Runs(StageCall call, Wrapper wrapper, int passed, long tokens = 100)
    {
        string setup = call.CreateSetup(Models[0], wrapper).FolderName;
        TokenCount used = TokenCount.Zero with { Input = tokens };
        return FirstStage.TicketNames.Select((ticket, index) => new RunResult(
            Ticket: ticket,
            Tier: 1,
            Setup: setup,
            Repeat: 1,
            Key: CurrentKey,
            Versions: [new WrapperVersion(Role.Writer, "1.0")],
            IsPassed: index < passed,
            Reason: index < passed ? FailReason.None : FailReason.HiddenTestsFailed,
            HasPassedHidden: index < passed,
            HasPassedCheck: true,
            HasTouchedRules: false,
            Flags: [],
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: 5,
            Usage: [new RoleUsage(Role.Writer, Models[0].Name, used)],
            Place: BuildPlace.Sandbox,
            RegradedFrom: "",
            ServerRequests: 5));
    }

    private static StageReportResult Write(StageCall call, IReadOnlyList<RunResult> results)
    {
        Dictionary<StageRun, RunKey> currentKeys = results.ToDictionary(
            result => new StageRun(Setup: result.Setup, Ticket: result.Ticket),
            _ => CurrentKey);
        return StageReport.Write(results, call, currentKeys);
    }

    private async Task<StageReportResult> SaveWithSkillsAsync(StageCall call, IReadOnlyList<RunResult> results)
    {
        StageReportResult report = Write(call, results);
        await new StageRecords(ResultsFolder).SaveWithSkillsAsync(report);
        return report;
    }

    private Task<SecondStageResult> RunStageAsync()
    {
        RunOptions options = new RunOptions(
            new ResultStore(ResultsFolder),
            MockReviewedRun.UsualLimits,
            MockBuildHost.PassingAs(BuildPlace.Sandbox));
        TicketRun run = new TicketRun(_repository.Files, _sessions, MockSessions.LoadModelAsync, options);
        RepeatedRuns repeated = new RepeatedRuns(run, options, TimeProvider.System, _output);
        return new SecondStage(repeated, run, _repository.Files, ResultsFolder).RunAsync(Models);
    }

    private Task<ExitCode> CallAsync(params string[] arguments) => CallAsync(SkillsLaunches.Usual, arguments);

    private Task<ExitCode> CallAsync(SkillsLaunches skillsLaunches, params string[] arguments) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
        { SkillsLaunches = skillsLaunches }.RunAsync(arguments, _repository.Files.ProjectFolder);

    private async Task AssertRefusedWithoutTwoBestAsync()
    {
        ExitCode exitCode = await CallAsync("--wrappers-skills", "--models", "gpt-oss:20b");
        SecondStageResult result = await RunStageAsync();

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(StageRecords.TwoBestFile, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains(
            StageRecords.TwoBestFile,
            Assert.IsType<SecondStageRefused>(result).Why,
            StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    private void WriteRecord(string file, string text) => TestFile.Write(Path.Combine(ResultsFolder, file), text);

    private string ReadRecord(string file) => File.ReadAllText(Path.Combine(ResultsFolder, file));
}
