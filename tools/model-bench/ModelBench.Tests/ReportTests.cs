using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class ReportTests
{
    private const string TicketName = "1-1-late-fee";

    private const string TicketKey = "ticket-key";

    private const string HaikuId = "claude-haiku-5-5";

    private const string SonnetId = "claude-sonnet-5-6";

    private const string OpusId = "claude-opus-5-6";

    private static readonly Dictionary<string, string> CurrentKeys = new Dictionary<string, string>
    {
        [TicketName] = TicketKey,
    };

    private static readonly RunResult Passed = new RunResult(
        Ticket: TicketName,
        Tier: 1,
        Setup: "haiku@low",
        Repeat: 1,
        Key: new RunKey(Ticket: TicketKey, Shared: "shared-a"),
        Versions: [],
        IsPassed: true,
        Reason: FailReason.None,
        HasPassedHidden: true,
        HasPassedCheck: true,
        HasTouchedRules: false,
        Flags: [],
        ReviewRounds: 0,
        ReviewVerdict: "",
        Turns: 1,
        Usage: [],
        Place: BuildPlace.Local,
        RegradedFrom: "");

    private static readonly TokenCount SmallRun = TokenCount.Zero with
    {
        Input = 100,
        Output = 10,
        CacheWrite = 2000,
        CacheRead = 30000,
        CostUsd = 0.02m,
    };

    private static readonly TokenCount LargeRun = TokenCount.Zero with
    {
        Input = 300,
        Output = 30,
        CacheWrite = 4000,
        CacheRead = 50000,
        CostUsd = 0.04m,
    };

    [Fact]
    public void Assert_passes_flags_and_check_failures_are_counted()
    {
        RunResult redCheck = Fail(FailReason.HiddenTestsFailed) with { Flags = ["Read outside the copy"] };

        string report = Write(Passed, redCheck, Fail(FailReason.TurnCap));

        Assert.Equal(["1 of 3"], ReadColumn(report, "Passed"));
        Assert.Equal(["3"], ReadColumn(report, "Runs made"));
        Assert.Equal(["1"], ReadColumn(report, "Flagged"));
        Assert.Equal(["1"], ReadColumn(report, "Check failures"));
    }

    [Fact]
    public void Assert_flagged_runs_that_passed_both_grades_are_counted_apart()
    {
        RunResult flagged = Passed with
        {
            IsPassed = false,
            Reason = FailReason.OutsidePath,
            Flags = ["Read outside the copy"],
        };

        string report = Write(
            Passed,
            flagged,
            flagged with { HasPassedHidden = false },
            flagged with { HasPassedCheck = false });

        Assert.Equal(["3"], ReadColumn(report, "Flagged"));
        Assert.Equal(["1"], ReadColumn(report, "Flagged, both grades passed"));
    }

    [Fact]
    public void Assert_different_shared_keys_are_never_added_up()
    {
        RunResult other = Passed with { Key = new RunKey(Ticket: TicketKey, Shared: "shared-b-and-more") };

        string report = Write(Passed, other);

        Assert.Equal(["shared-a", "shared-b"], ReadColumn(report, "Key"));
        Assert.Equal(["1", "1"], ReadColumn(report, "Runs made"));
    }

    [Fact]
    public void Assert_the_build_place_is_named_and_places_are_never_added_up()
    {
        string report = Write(Passed, Passed with { Place = BuildPlace.Sandbox });

        Assert.Equal(["local", "sandbox"], ReadColumn(report, "Built"));
        Assert.Equal(["1", "1"], ReadColumn(report, "Runs made"));
    }

    [Fact]
    public void Assert_a_regraded_result_is_marked()
    {
        RunResult regraded = Passed with { Place = BuildPlace.Sandbox, RegradedFrom = "0123456" };

        string report = Write(Passed, regraded);

        Assert.Equal(["no", "yes"], ReadColumn(report, "Regraded"));
    }

    [Theory]
    [InlineData(TicketName, "older-key")]
    [InlineData("1-2-gone", TicketKey)]
    public void Assert_an_outdated_ticket_run_is_left_out_and_said(string ticket, string key)
    {
        RunResult outdated = Passed with { Ticket = ticket, Key = Passed.Key with { Ticket = key } };

        string report = Write(Passed, outdated);

        Assert.Equal(["1"], ReadColumn(report, "Runs made"));
        Assert.Contains($"changed or is gone: {ticket} (runs: 1)", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_differing_versions_are_named_and_counted_together()
    {
        RunResult older = Passed with { Versions = [new WrapperVersion(Role.Writer, "2.1.0")] };
        RunResult newer = Passed with { Versions = [new WrapperVersion(Role.Writer, "2.1.1")] };

        string report = Write(newer, older);

        Assert.Equal(["2"], ReadColumn(report, "Runs made"));
        Assert.Equal(["writer 2.1.0, writer 2.1.1"], ReadColumn(report, "Wrapper versions"));
    }

    [Fact]
    public void Assert_tokens_are_means_per_run_by_role_and_model()
    {
        RunResult first = Passed with { Setup = "haiku@low,sonnet@low", Usage = [Use(Role.Writer, HaikuId, SmallRun)] };
        RunResult second = first with
        {
            Usage = [Use(Role.Writer, HaikuId, LargeRun), Use(Role.Reviewer, SonnetId, LargeRun)],
        };

        string report = Write(first, second);

        Assert.Equal(["writer", "reviewer"], ReadColumn(report, "Role"));
        Assert.Equal([HaikuId, SonnetId], ReadColumn(report, "Model"));
        Assert.Equal(["200", "150"], ReadColumn(report, "Input"));
        Assert.Equal(["20", "15"], ReadColumn(report, "Output"));
        Assert.Equal(["3,000", "2,000"], ReadColumn(report, "Cache write"));
        Assert.Equal(["40,000", "25,000"], ReadColumn(report, "Cache read"));
        Assert.Equal(["0.0300", "0.0200"], ReadColumn(report, "Cost in USD"));
    }

    [Fact]
    public void Assert_a_local_model_shows_no_cost()
    {
        RunResult local = Passed with
        {
            Setup = "gpt-oss=20b@nothink",
            Usage = [Use(Role.Writer, "gpt-oss:20b", TokenCount.Zero)],
        };

        string report = Write(local);

        Assert.Equal(["none"], ReadColumn(report, "Cost in USD"));
        Assert.Equal(["none"], ReadColumn(report, "Subagent models"));
    }

    [Fact]
    public void Assert_failures_are_counted_per_reason()
    {
        string report = Write(
            Fail(FailReason.HiddenTestsFailed),
            Fail(FailReason.TurnCap),
            Fail(FailReason.HiddenTestsFailed),
            Passed);

        Assert.Equal(["TurnCap 1, HiddenTestsFailed 2"], ReadColumn(report, "Failures"));
    }

    [Fact]
    public void Assert_a_mean_with_a_cut_off_run_is_marked_too_low()
    {
        TokenCount whole = TokenCount.Zero with { CostUsd = 0.03m };
        TokenCount cutOff = TokenCount.Zero with { CostUsd = 0.01m, IsCostComplete = false };
        RunResult first = Passed with
        {
            Usage = [Use(Role.Writer, HaikuId, whole), Use(Role.Reviewer, SonnetId, whole)],
        };
        RunResult second = Passed with
        {
            Usage = [Use(Role.Writer, HaikuId, cutOff), Use(Role.Reviewer, SonnetId, whole)],
        };

        string report = Write(first, second);

        Assert.Equal(["0.0200 (too low)", "0.0300"], ReadColumn(report, "Cost in USD"));
    }

    [Fact]
    public void Assert_subagent_models_are_named()
    {
        RunResult skilled = Passed with
        {
            Setup = "opus@low,claude-sonnet-5-6@low+skills",
            Usage =
            [
                Use(Role.Writer, OpusId, TokenCount.Zero),
                Use(Role.Writer, HaikuId, TokenCount.Zero),
                Use(Role.Reviewer, SonnetId, TokenCount.Zero),
                Use(Role.Reviewer, OpusId, TokenCount.Zero),
            ],
        };

        string report = Write(skilled);

        Assert.Equal([$"{HaikuId}, {OpusId}"], ReadColumn(report, "Subagent models"));
    }

    [Fact]
    public void Assert_no_results_say_so()
    {
        string report = Write();

        Assert.Contains("No results to show.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_bare_and_a_skilled_run_of_a_ticket_both_count()
    {
        RunResult skilled = Passed with
        {
            Setup = "haiku@low+skills",
            Key = Passed.Key with { Shared = "shared-s" },
        };

        string report = Write(Passed, skilled);

        Assert.Equal(["haiku@low", "haiku@low+skills"], ReadColumn(report, "Setup"));
        Assert.Equal(["1 of 1", "1 of 1"], ReadColumn(report, "Passed"));
    }

    private static RunResult Fail(FailReason reason) =>
        Passed with { IsPassed = false, Reason = reason, HasPassedHidden = false, HasPassedCheck = false };

    private static RoleUsage Use(Role role, string model, TokenCount tokens) => new RoleUsage(role, model, tokens);

    private static string Write(params RunResult[] results) => Report.Write(results, CurrentKeys, scores: []);

    private static string[] ReadColumn(string report, string header)
    {
        (int Column, string[][] Rows) table = report
            .Split("\n\n")
            .Where(block => block.StartsWith('|'))
            .Select(block => block.TrimEnd('\n').Split('\n').Select(ReadCells).ToArray())
            .Select(rows => (Column: Array.IndexOf(rows[0], header), Rows: rows))
            .First(candidate => candidate.Column >= 0);
        return [.. table.Rows.Skip(2).Select(row => row[table.Column])];
    }

    private static string[] ReadCells(string row) => [.. row.Trim('|').Split('|').Select(cell => cell.Trim())];
}
