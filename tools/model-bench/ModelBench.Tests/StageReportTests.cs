using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Tests;

public sealed class StageReportTests : IDisposable
{
    private const string OldWinner = "pi\n";

    private const string OldTwoBest = "pi\ngoose\n";

    private const long UsualTokens = 100;

    private static readonly RunKey CurrentKey = new RunKey(Ticket: "ticket-key", Shared: "shared-key");

    private static readonly ModelChoice Oss = ModelChoice.Parse("gpt-oss:20b");

    private static readonly ModelChoice Qwen = ModelChoice.Parse("qwen3:8b");

    private static readonly RunResult Template = new RunResult(
        Ticket: "",
        Tier: 1,
        Setup: "",
        Repeat: 1,
        Key: CurrentKey,
        Versions: [new WrapperVersion(Role.Writer, "1.0")],
        IsPassed: true,
        Reason: FailReason.None,
        HasPassedHidden: true,
        HasPassedCheck: true,
        HasTouchedRules: false,
        Flags: [],
        ReviewRounds: 0,
        ReviewVerdict: "",
        Turns: 5,
        Usage: [],
        Place: BuildPlace.Sandbox,
        RegradedFrom: "",
        ServerRequests: 5);

    private readonly TemporaryFolder _results = TemporaryFolder.Create("test-stage-report");

    public void Dispose() => _results.Dispose();

    [Fact]
    public void Assert_the_most_passed_runs_win()
    {
        StageReportResult report = Write(
            Call(Wrapper.ClaudeCode, Wrapper.OpenCode, Wrapper.Codex),
            [
                .. Runs(Wrapper.ClaudeCode, passed: 1),
                .. Runs(Wrapper.OpenCode, passed: 2),
                .. Runs(Wrapper.Codex, passed: 3),
            ]);

        Assert.Equal(new Chosen(Wrapper.Codex), report.Winner);
    }

    [Fact]
    public void Assert_a_tie_goes_to_an_open_source_wrapper_before_claude_code()
    {
        StageReportResult report = Write(
            Call(Wrapper.ClaudeCode, Wrapper.Goose),
            [.. Runs(Wrapper.ClaudeCode, passed: 2, tokens: 10), .. Runs(Wrapper.Goose, passed: 2)]);

        Assert.Equal(new Chosen(Wrapper.Goose), report.Winner);
    }

    [Fact]
    public void Assert_a_tie_among_open_source_wrappers_goes_to_fewer_tokens()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Qwen),
            [.. Runs(Wrapper.OpenCode, passed: 2), .. Runs(Wrapper.Qwen, passed: 2, tokens: 10)]);

        Assert.Equal(new Chosen(Wrapper.Qwen), report.Winner);
    }

    [Fact]
    public void Assert_claude_code_wins_only_with_more_passed_runs_than_every_other()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.ClaudeCode),
            [.. Runs(Wrapper.OpenCode, passed: 2), .. Runs(Wrapper.ClaudeCode, passed: 3)]);

        Assert.Equal(new Chosen(Wrapper.ClaudeCode), report.Winner);
    }

    [Fact]
    public async Task Assert_no_passed_run_names_no_winner_and_keeps_the_record()
    {
        WriteRecords();

        StageReportResult report = await SaveAsync(
            Call(Wrapper.ClaudeCode, Wrapper.OpenCode),
            [.. Runs(Wrapper.ClaudeCode, passed: 0), .. Runs(Wrapper.OpenCode, passed: 0)]);

        Assert.IsType<NoWinner>(report.Winner);
        Assert.IsType<NoPair>(report.Best);
        Assert.Equal(OldWinner, ReadRecord(StageRecords.WinnerFile));
        Assert.Contains("Winner: none, because no run passed.", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_missing_or_outdated_result_makes_a_wrapper_incomplete_and_names_no_winner()
    {
        StageCall call = Call(Wrapper.OpenCode, Wrapper.Codex);
        RunResult[] codex = [.. Runs(Wrapper.Codex, passed: 4)];
        RunResult outdated = codex[^1] with { Key = CurrentKey with { Shared = "old" } };
        RunResult[] allButLast = [.. Runs(Wrapper.OpenCode, passed: 1), .. codex[..^1]];

        Assert.All([Write(call, allButLast), Write(call, [.. allButLast, outdated])], report =>
        {
            Assert.IsType<NoWinner>(report.Winner);
            Assert.False(report.HasEveryRun);
            Assert.Contains(
                "| codex | gpt-oss:20b@nothink | 3 of 4 | 1 |",
                report.Markdown,
                StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Assert_one_named_wrapper_names_no_winner()
    {
        StageReportResult report = Write(Call(Wrapper.OpenCode), [.. Runs(Wrapper.OpenCode, passed: 4)]);

        Assert.IsType<NoWinner>(report.Winner);
        Assert.True(report.HasEveryRun);
    }

    [Fact]
    public void Assert_runs_outside_the_call_are_not_counted()
    {
        RunResult[] claude = [.. Runs(Wrapper.ClaudeCode, passed: 4)];

        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Codex),
            [
                .. Runs(Wrapper.OpenCode, passed: 1),
                .. Runs(Wrapper.Codex, passed: 2),
                .. claude,
                .. Runs(Wrapper.OpenCode, passed: 4, model: Qwen),
                .. Runs(Wrapper.OpenCode, passed: 4).Select(run => run with { Repeat = 2 }),
                .. Runs(Wrapper.OpenCode, passed: 4).Select(run => run with { Place = BuildPlace.Local }),
                Template with { Ticket = "2-1-opening-hours", Setup = claude[0].Setup },
            ]);

        Assert.Equal(new Chosen(Wrapper.Codex), report.Winner);
        Assert.Contains("| opencode | gpt-oss:20b@nothink | 1 of 4 |", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_candidates_not_named_are_shown_as_not_run()
    {
        StageReportResult report = Write(Call(Wrapper.OpenCode), [.. Runs(Wrapper.OpenCode, passed: 4)]);

        Assert.All(
            ["claude", "codex", "pi", "qwen", "goose"],
            name => Assert.Contains($"| {name} | - | not run |", report.Markdown, StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_failures_requests_and_tokens_are_shown_per_wrapper_and_model()
    {
        StageCall call = new StageCall([Wrapper.Pi], [Oss, Qwen]);

        StageReportResult report = Write(
            call,
            [.. Runs(Wrapper.Pi, passed: 3, tokens: 1000), .. Runs(Wrapper.Pi, passed: 0, model: Qwen)]);

        Assert.Contains(
            "| pi | gpt-oss:20b@nothink | 3 of 4 | 0 | HiddenTestsFailed 1 | 20 | 4,000 | 28 | 36 | 1.0 |",
            report.Markdown,
            StringComparison.Ordinal);
        Assert.Contains(
            "| pi | qwen3:8b@nothink | 0 of 4 | 0 | HiddenTestsFailed 4 | 20 | 400 | 28 | 36 | 1.0 |",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_differing_wrapper_versions_are_named()
    {
        RunResult[] runs = [.. Runs(Wrapper.Pi, passed: 4)];
        runs[0] = runs[0] with { Versions = [new WrapperVersion(Role.Writer, "2.0")] };

        StageReportResult report = Write(Call(Wrapper.Pi), runs);

        Assert.Contains(
            "Different versions of pi were counted together: 1.0, 2.0.",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_first_two_in_the_order_with_a_passed_run_are_recorded_as_the_two_best()
    {
        StageReportResult report = await SaveAsync(
            Call(Wrapper.ClaudeCode, Wrapper.OpenCode, Wrapper.Codex),
            [
                .. Runs(Wrapper.ClaudeCode, passed: 4),
                .. Runs(Wrapper.OpenCode, passed: 0),
                .. Runs(Wrapper.Codex, passed: 2),
            ]);

        Assert.Equal(new Pair(Wrapper.ClaudeCode, Wrapper.Codex), report.Best);
        Assert.Equal("claude\n", ReadRecord(StageRecords.WinnerFile));
        Assert.Equal("claude\ncodex\n", ReadRecord(StageRecords.TwoBestFile));
        Assert.Equal(report.Markdown, ReadRecord(StageReport.FileName));
    }

    [Fact]
    public void Assert_a_wrapper_without_subagents_is_shown_so_and_the_next_takes_its_place()
    {
        StageCall call = Call(Wrapper.OpenCode, Wrapper.Codex, Wrapper.Pi) with
        {
            WithoutSubagents = new HashSet<Wrapper> { Wrapper.Codex },
        };

        StageReportResult report = Write(
            call,
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 3), .. Runs(Wrapper.Pi, passed: 2)]);

        Assert.Equal(new Pair(Wrapper.OpenCode, Wrapper.Pi), report.Best);
        Assert.Contains(
            "2. codex: 3 of 4 passed, 428 input and output tokens, no subagents",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_fewer_than_two_such_wrappers_record_no_pair_and_say_why()
    {
        WriteRecords();

        StageReportResult report = await SaveAsync(
            Call(Wrapper.OpenCode, Wrapper.Codex),
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 0)]);

        NoPair none = Assert.IsType<NoPair>(report.Best);
        Assert.Contains(
            $"Two best for the second stage: none, because {none.Why}",
            report.Markdown,
            StringComparison.Ordinal);
        Assert.Equal("opencode\n", ReadRecord(StageRecords.WinnerFile));
        Assert.False(File.Exists(Path.Combine(_results.Path, StageRecords.TwoBestFile)));
    }

    [Fact]
    public async Task Assert_no_winner_keeps_the_two_best_record()
    {
        WriteRecords();

        await SaveAsync(Call(Wrapper.OpenCode), [.. Runs(Wrapper.OpenCode, passed: 4)]);

        Assert.Equal(OldTwoBest, ReadRecord(StageRecords.TwoBestFile));
        Assert.Equal(OldWinner, ReadRecord(StageRecords.WinnerFile));
    }

    private static StageCall Call(params Wrapper[] wrappers) => new StageCall(wrappers, [Oss]);

    private static IEnumerable<RunResult> Runs(
        Wrapper wrapper,
        int passed,
        long tokens = UsualTokens,
        ModelChoice? model = null)
    {
        ModelChoice writer = model ?? Oss;
        TokenCount used = TokenCount.Zero with { Input = tokens, Output = 7, CacheRead = 9 };
        string setup = Call(wrapper).CreateSetup(writer, wrapper).FolderName;
        return FirstStage.TicketNames.Select((ticket, index) => Template with
        {
            Ticket = ticket,
            Setup = setup,
            IsPassed = index < passed,
            Reason = index < passed ? FailReason.None : FailReason.HiddenTestsFailed,
            Usage = [new RoleUsage(Role.Writer, writer.Name, used)],
        });
    }

    private static StageReportResult Write(StageCall call, IReadOnlyList<RunResult> results)
    {
        Dictionary<StageRun, RunKey> currentKeys = results
            .Select(result => new StageRun(Setup: result.Setup, Ticket: result.Ticket))
            .Distinct()
            .ToDictionary(run => run, _ => CurrentKey);
        return StageReport.Write(results, call, currentKeys);
    }

    private async Task<StageReportResult> SaveAsync(StageCall call, IReadOnlyList<RunResult> results)
    {
        StageReportResult report = Write(call, results);
        await new StageRecords(_results.Path).SaveAsync(report);
        return report;
    }

    private void WriteRecords()
    {
        TestFile.Write(Path.Combine(_results.Path, StageRecords.WinnerFile), OldWinner);
        TestFile.Write(Path.Combine(_results.Path, StageRecords.TwoBestFile), OldTwoBest);
    }

    private string ReadRecord(string file) => File.ReadAllText(Path.Combine(_results.Path, file));
}
