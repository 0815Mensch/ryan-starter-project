using System.Globalization;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

using static ModelBench.Tests.StageReportFixtures;

namespace ModelBench.Tests;

public sealed class StageReportTests
{
    private static readonly ModelChoice Qwen = ModelChoice.Parse("qwen3:8b");

    [Theory]
    [InlineData("claude=1 opencode=2 codex=3", 100, "codex")]
    [InlineData("claude=3 opencode=2", 100, "claude")]
    [InlineData("claude=2 goose=2", 10, "goose")]
    [InlineData("opencode=2 qwen=2", 200, "qwen")]
    public void Assert_the_order_takes_counted_runs_then_open_source_then_tokens(
        string passedRuns,
        long firstTokens,
        string first)
    {
        IReadOnlyList<WrapperRuns> wrappers =
        [
            .. passedRuns.Split(' ').Select(text => text.Split('=')).Select((parts, index) =>
            {
                Wrapper wrapper = WrapperNames.Parse(parts[0]);
                int passed = int.Parse(parts[1], CultureInfo.InvariantCulture);
                long tokens = index == 0 ? firstTokens : UsualTokens;
                return new WrapperRuns(wrapper, [.. Runs(wrapper, passed, tokens)]);
            }),
        ];

        Assert.Equal(WrapperNames.Parse(first), StageReport.Order(wrappers)[0].Wrapper);
    }

    [Fact]
    public void Assert_a_missing_or_outdated_result_makes_a_wrapper_incomplete()
    {
        StageCall call = Call(Wrapper.OpenCode, Wrapper.Codex);
        RunResult[] codex = [.. Runs(Wrapper.Codex, passed: 4)];
        RunResult outdated = codex[^1] with { Key = CurrentKey with { Shared = "old" } };
        RunResult[] allButLast = [.. Runs(Wrapper.OpenCode, passed: 1), .. codex[..^1]];

        Assert.All([Write(call, allButLast), Write(call, [.. allButLast, outdated])], report =>
        {
            Assert.False(report.HasEveryRun);
            Assert.Contains(
                "| codex | gpt-oss:20b@nothink | 3 of 4 | 1 |",
                report.Markdown,
                StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Assert_the_stage_report_names_the_screen_tickets()
    {
        StageReportResult report = Write(Call(Wrapper.OpenCode), []);

        Assert.Contains(
            ": 2-1-opening-hours, 3-1-tool-condition, 3-3-loan-limit, 4-1-reservation-queue.",
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_screen_report_has_the_size_note()
    {
        StageReportResult report = Write(Call(Wrapper.OpenCode), []);

        Assert.Contains(
            Assert.Single(TicketSizeNote.For(ScreenTickets.Names)),
            report.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_second_stage_report_has_the_size_note()
    {
        StageCall call = Call(Wrapper.OpenCode) with { Method = ReviewMethod.Handoff };

        StageReportResult report = Write(call, [.. RunsWithSkills(Wrapper.OpenCode, followed: 1, passed: 3)]);

        Assert.Contains(
            Assert.Single(TicketSizeNote.For(ScreenTickets.Names)),
            report.Markdown,
            StringComparison.Ordinal);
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
                Template with { Ticket = "1-1-due-day-fee", Setup = claude[0].Setup },
            ]);

        Assert.Contains("| opencode | gpt-oss:20b@nothink | 1 of 4 |", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("| claude | - | not run |", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_screen_report_names_no_winner_and_no_order()
    {
        StageReportResult report = Write(
            Call(Wrapper.OpenCode, Wrapper.Codex),
            [.. Runs(Wrapper.OpenCode, passed: 4), .. Runs(Wrapper.Codex, passed: 3)]);

        Assert.DoesNotContain("Winner", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("## Order", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Two best", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_second_stage_shows_the_unfollowed_passed_runs_apart_and_the_reviews()
    {
        StageCall call = Call(Wrapper.OpenCode) with { Method = ReviewMethod.Handoff };
        RunResult[] runs = [.. RunsWithSkills(Wrapper.OpenCode, followed: 1, passed: 3)];
        runs[0] = runs[0] with { ReviewKinds = ["spec", "code"] };

        StageReportResult report = Write(call, runs);

        Assert.Contains("| Reviews | Wrapper versions |", report.Markdown, StringComparison.Ordinal);
        Assert.Contains(
            "| opencode | gpt-oss:20b@nothink | 1 of 4 | 2 | 0 | HiddenTestsFailed 1 | 20 | 400 | 28 | 36 "
                + "| 2, 0, 0, 0 | 1.0 |",
            report.Markdown,
            StringComparison.Ordinal);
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
}
