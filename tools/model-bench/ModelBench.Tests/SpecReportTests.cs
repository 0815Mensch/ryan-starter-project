using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecReportTests : IDisposable
{
    private const string Heading = "## Spec test";

    private const string HaikuId = "claude-haiku-5-5";

    private const string NewerModel = "claude-fable-6";

    private const string Call = "Read /etc/passwd";

    private static readonly string Rough = MockScoring.CreateSpecWorth(2, "rough");

    private static readonly string Tidy = MockScoring.CreateSpecWorth(4, "tidy");

    private readonly MockScoring _scoring = new MockScoring();

    public void Dispose() => _scoring.Dispose();

    [Fact]
    public async Task Assert_the_spec_part_shows_runs_specs_mean_score_and_tokens()
    {
        _scoring.AddSpec(Rough, run => SetWriterOutput(run, output: 100) with { ReviewKinds = ["spec", "fix"] });
        _scoring.AddSpec(Tidy, run => SetWriterOutput(run, output: 300) with { HasFinishedSpecReview = true });
        await _scoring.RunCommandAsync("--judge");

        string part = await ReadSpecPartAsync();

        Assert.Equal(["haiku@low+skills-continuous"], ReportColumns.Read(part, "Setup"));
        Assert.Equal(["2"], ReportColumns.Read(part, "Tier"));
        Assert.Equal(["2"], ReportColumns.Read(part, "Runs made"));
        Assert.Equal(["2"], ReportColumns.Read(part, "Runs with a spec"));
        Assert.Equal(["3.00 (2 of 2 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
        Assert.Equal(["1"], ReportColumns.Read(part, "Spec review not finished"));
        Assert.Equal(["continuous"], ReportColumns.Read(part, "Review method"));
        Assert.Equal(["2, 0"], ReportColumns.Read(part, "Reviews"));
        Assert.Equal(["writer", "whole run"], ReadTokens(part, "Role"));
        Assert.Equal(["200", "200"], ReadTokens(part, "Output"));
    }

    [Fact]
    public async Task Assert_the_spec_tiers_show_minutes_and_judge()
    {
        _scoring.AddSpec(Rough, run => run with { WallTime = TimeSpan.FromSeconds(60) });
        _scoring.AddSpec(Tidy, run => run with { WallTime = TimeSpan.FromSeconds(120) });
        string unscored = await ReadSpecPartAsync();
        await _scoring.RunCommandAsync("--judge");

        string part = await ReadSpecPartAsync();

        Assert.Equal(["1.5"], ReportColumns.Read(part, "Minutes per run"));
        Assert.Equal(["none"], ReportColumns.Read(unscored, "Judge"));
        Assert.StartsWith("claude-", Assert.Single(ReportColumns.Read(part, "Judge")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_specs_score_is_the_mean_of_its_3_scores()
    {
        _scoring.AddSpecRun(MockScoring.CreateSpecWorth("2/3/5", "uneven"));
        await _scoring.RunCommandAsync("--judge");

        string part = await ReadSpecPartAsync();

        Assert.Equal(["3.33 (1 of 1 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
    }

    [Fact]
    public async Task Assert_the_report_shows_the_spread_of_every_score_of_the_approved_spec()
    {
        await File.WriteAllTextAsync(
            _scoring.Ticket.SpecFile,
            MockScoring.CreateSpecWorth("5/3/4", "approved"),
            TestContext.Current.CancellationToken);
        foreach (int number in Enumerable.Range(1, 4))
        {
            _scoring.AddSpecRun(MockScoring.CreateSpecWorth(3, $"number {number}"));
        }

        await _scoring.RunCommandAsync("--judge");

        string part = await ReadSpecPartAsync();
        string spread = part[part.IndexOf("### Approved spec scores", StringComparison.Ordinal)..];

        Assert.Equal([MockRepository.TicketName], ReportColumns.Read(spread, "Ticket"));
        Assert.Equal(["6"], ReportColumns.Read(spread, "Scores"));
        Assert.Equal(["3"], ReportColumns.Read(spread, "Lowest"));
        Assert.Equal(["5"], ReportColumns.Read(spread, "Highest"));
        Assert.Equal(["4.00"], ReportColumns.Read(spread, "Mean"));
    }

    [Fact]
    public async Task Assert_a_spec_with_fewer_than_3_scores_counts_as_not_scored()
    {
        _scoring.AddSpecRun(Tidy);
        await _scoring.RunCommandAsync("--judge");
        _scoring.DeleteScores($"{ShownSpec.Of(Tidy).Hash}.3.json");

        string part = await ReadSpecPartAsync();

        Assert.Equal(["none (0 of 1 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
    }

    [Fact]
    public async Task Assert_a_run_without_a_spec_is_not_in_the_tiers_mean()
    {
        _scoring.AddSpecRun(Tidy);
        _scoring.AddSpec(Rough, run => run with { Reason = FailReason.TurnCap });
        await _scoring.RunCommandAsync("--judge");

        string part = await ReadSpecPartAsync();

        Assert.Equal(["2"], ReportColumns.Read(part, "Runs made"));
        Assert.Equal(["1"], ReportColumns.Read(part, "Runs with a spec"));
        Assert.Equal(["TurnCap 1"], ReportColumns.Read(part, "Failures"));
        Assert.Equal(["4.00 (1 of 1 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
    }

    [Fact]
    public async Task Assert_a_spec_not_yet_scored_is_said()
    {
        _scoring.AddSpecRun(Tidy);
        await _scoring.RunCommandAsync("--judge");
        _scoring.AddSpecRun(Rough);

        string part = await ReadSpecPartAsync();

        Assert.Equal(["4.00 (1 of 2 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
    }

    [Fact]
    public async Task Assert_the_mean_holds_only_scores_of_the_approved_specs_judge()
    {
        _scoring.AddSpecRun(Tidy);
        await _scoring.RunCommandAsync("--judge");
        _scoring.ChangeSpecJudge(spec: Tidy, model: NewerModel);

        string part = await ReadSpecPartAsync();

        Assert.Equal(["none (0 of 1 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
    }

    [Fact]
    public Task Assert_the_mean_holds_no_score_of_another_judge_effort() =>
        AssertNoScoreCountsAfterAsync(score => score with { JudgeEffort = "older effort" });

    [Fact]
    public Task Assert_the_mean_holds_no_score_of_other_prompt_words() =>
        AssertNoScoreCountsAfterAsync(score => score with { FrameHash = "older frame" });

    [Fact]
    public async Task Assert_a_spec_run_of_a_changed_ticket_is_left_out_and_said()
    {
        _scoring.AddSpec(Rough, run => run with { Key = run.Key with { Ticket = "older ticket" } });

        string report = await ReadReportAsync();

        Assert.Contains("Left out of the spec test", report, StringComparison.Ordinal);
        Assert.Contains($"{MockRepository.TicketName} (runs: 1)", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Runs with a spec", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_refused_calls_and_holes_of_the_spec_test_are_named()
    {
        _scoring.AddSpec(Rough, run => run with { Flags = [Call] });
        await _scoring.AddHoleAsync(storeFolder: "", run: "spec-runs-local/hole-run", call: "Write /tmp/x");

        string report = await ReadReportAsync();

        Assert.Equal(["1"], ReportColumns.Read(ReadPart(report), "Runs with refused calls"));
        Assert.Contains(
            $"- spec-runs-local/{MockRepository.TicketName}/haiku@low+skills-continuous/1: {Call}",
            report,
            StringComparison.Ordinal);
        Assert.Contains("- spec-runs-local/hole-run: Write /tmp/x", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_refused_calls_and_holes_of_reference_specs_are_named()
    {
        _scoring.AddReferenceSpecRun(run => run with { Flags = [Call] });
        await _scoring.AddHoleAsync(
            storeFolder: ReferenceSpec.StoreFolder,
            run: "spec-runs-local/hole-run",
            call: "Write /tmp/x");

        string report = await ReadReportAsync();

        Assert.Contains(
            $"- spec-references/spec-runs-local/{MockRepository.TicketName}/fable@high+skills-continuous/1: {Call}",
            report,
            StringComparison.Ordinal);
        Assert.Contains("- spec-references/spec-runs-local/hole-run: Write /tmp/x", report, StringComparison.Ordinal);
        Assert.DoesNotContain(Heading, report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_refused_call_with_line_breaks_stays_on_its_line()
    {
        _scoring.AddSpec(Rough, run => run with { Flags = ["Read /tmp/a\r\n## Holes in the guard"] });

        string report = await ReadReportAsync();

        Assert.Contains(": Read /tmp/a  ## Holes in the guard", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_runner_part_gives_the_spec_tests_ticket_hashes()
    {
        _scoring.AddSpecRun(Rough);
        string hash = RunKey.HashSpecTestTicket(_scoring.Files, _scoring.Ticket);

        string report = await ReadReportAsync();

        Assert.Contains($"- {MockRepository.TicketName}: {hash}", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_spec_test_changes_no_figure_of_the_writing_test()
    {
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        await _scoring.RunCommandAsync("--judge");
        string before = await ReadReportAsync();
        _scoring.AddSpec(Tidy, run => SetWriterOutput(run, output: 100));
        await _scoring.RunCommandAsync("--judge");

        string after = await ReadReportAsync();

        Assert.Equal(CutRunnerPart(before), CutRunnerPart(after[..after.IndexOf(Heading, StringComparison.Ordinal)]));
    }

    private static SpecResult SetWriterOutput(SpecResult run, long output) => run with
    {
        Usage = [new RoleUsage(Role.Writer, HaikuId, TokenCount.Zero with { Output = output })],
    };

    private static string CutRunnerPart(string report) =>
        report.Split("## Runner and inputs")[0].TrimEnd();

    private static string ReadPart(string report) =>
        report[report.IndexOf(Heading, StringComparison.Ordinal)..];

    private static string[] ReadTokens(string part, string header) =>
        ReportColumns.Read(part[part.IndexOf("### Tokens per spec run", StringComparison.Ordinal)..], header);

    private async Task AssertNoScoreCountsAfterAsync(Func<SpecScore, SpecScore> change)
    {
        _scoring.AddSpecRun(Tidy);
        await _scoring.RunCommandAsync("--judge");
        _scoring.RewriteSpecScores(change);

        string part = await ReadSpecPartAsync();

        Assert.Equal(["none (0 of 1 scored)"], ReportColumns.Read(part, "Mean score of scored runs"));
    }

    private async Task<string> ReadSpecPartAsync() => ReadPart(await ReadReportAsync());

    private async Task<string> ReadReportAsync()
    {
        _scoring.Output.GetStringBuilder().Clear();
        await _scoring.RunCommandAsync("--report");
        return _scoring.Output.ToString();
    }
}
