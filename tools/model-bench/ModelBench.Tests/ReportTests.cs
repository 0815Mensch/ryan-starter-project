using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReportTests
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

    private const string FeeTicket = "1-1-due-day-fee";
    private const string Finding = "- Important: Fee.cs:3: the fee is a cent high";

    private static readonly FindingMatch Match = new FindingMatch(
        Finding: "Fee.cs:3: the fee is a cent high",
        DefectLine: MockRepository.PlantedLine,
        JudgeModel: "claude-fable-5-2",
        JudgeSession: "judge",
        IsMatch: true);

    private static readonly CurrentCases Cases = new CurrentCases(
    [
        Current("clean", new Planted.None()),
        Current("planted-1", new Planted.Defect(MockRepository.PlantedLine)),
        Current("planted-2", new Planted.Defect(MockRepository.PlantedLine)),
    ]);

    private static readonly ReviewResult Review = new ReviewResult(
        Ticket: FeeTicket,
        Case: "planted-1",
        Setup: "haiku@low",
        Repeat: 1,
        Key: new RunKey(Ticket: "planted-1", Shared: "shared-a"),
        Verdict: ReviewVerdict.NotClean,
        Findings: Finding,
        Reason: FailReason.None,
        Usage: [],
        ServerRequests: 1,
        Versions: [],
        Place: BuildPlace.Local);

    [Fact]
    public void Assert_an_unjudged_finding_is_shown_as_unjudged()
    {
        string report = WriteReviews(Review with { Findings = "- Critical: Fee.cs:9: something else" });

        Assert.Equal(["1"], ReportColumns.Read(report: report, header: "Unjudged"));
        Assert.Equal(["0"], ReportColumns.Read(report: report, header: "Unmatched"));
        Assert.Contains("0/1 (1 unjudged)", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_review_tokens_are_means_per_review_by_model()
    {
        ReviewResult first = Review with { Usage = [Use(Role.Reviewer, HaikuId, SmallRun)] };
        ReviewResult second = Review with { Repeat = 2, Usage = [Use(Role.Reviewer, HaikuId, LargeRun)] };

        string report = WriteReviews(first, second);

        Assert.Equal(["reviewer"], ReportColumns.Read(report: report, header: "Role"));
        Assert.Equal(["200"], ReportColumns.Read(report: report, header: "Input"));
        Assert.Equal(["0.0300"], ReportColumns.Read(report: report, header: "Cost in USD"));
    }

    [Fact]
    public void Assert_two_wrappers_of_a_model_are_two_rows()
    {
        ReviewResult local = Review with { Setup = "gpt-oss=20b@nothink" };

        string report = WriteReviews(local, local with { Setup = "gpt-oss=20b@nothink~pi" });

        Assert.Equal(
            ["gpt-oss=20b@nothink", "gpt-oss=20b@nothink~pi"],
            ReportColumns.Read(report: report, header: "Setup"));
    }

    [Fact]
    public void Assert_a_model_without_reviews_with_skills_shows_that_part_as_not_run()
    {
        string report = WriteReviews(Review);

        Assert.Contains("Reviews with skills not run: haiku@low", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Reviews without skills not run", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_an_outdated_case_review_is_left_out_and_said()
    {
        ReviewResult outdated = Review with { Repeat = 2, Key = Review.Key with { Ticket = "older-key" } };

        string report = WriteReviews(Review, outdated);

        Assert.Equal(["1/1"], ReportColumns.Read(report: report, header: "Found"));
        Assert.Contains($"changed or is gone: {FeeTicket} planted-1 (reviews: 1)", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_reviews_with_different_shared_keys_are_never_added_up()
    {
        ReviewResult other = Review with { Key = Review.Key with { Shared = "shared-b-and-more" } };

        string report = WriteReviews(Review, other);

        Assert.Equal(["shared-a", "shared-b"], ReportColumns.Read(report: report, header: "Key"));
        Assert.Equal(["1/1", "1/1"], ReportColumns.Read(report: report, header: "Found"));
    }

    [Fact]
    public void Assert_the_review_tables_name_the_build_place()
    {
        string report = WriteReviews(Review, Review with { Place = BuildPlace.Sandbox });

        Assert.Equal(["local", "sandbox"], ReportColumns.Read(report: report, header: "Built"));
        Assert.Equal(["1/1", "1/1"], ReportColumns.Read(report: report, header: "Found"));
    }

    [Fact]
    public void Assert_passes_refused_calls_and_check_failures_are_counted()
    {
        RunResult redCheck = Fail(FailReason.HiddenTestsFailed) with { Flags = ["Read outside the copy"] };

        string report = Write(Passed, redCheck, Fail(FailReason.TurnCap));

        Assert.Equal(["1 of 3"], ReportColumns.Read(report, "Passed"));
        Assert.Equal(["3"], ReportColumns.Read(report, "Runs made"));
        Assert.Equal(["1"], ReportColumns.Read(report, "Runs with refused calls"));
        Assert.Equal(["1"], ReportColumns.Read(report, "Check failures"));
    }

    [Fact]
    public void Assert_different_shared_keys_are_never_added_up()
    {
        RunResult other = Passed with { Key = new RunKey(Ticket: TicketKey, Shared: "shared-b-and-more") };

        string report = WriteTables(Passed, other);

        Assert.Equal(["shared-a", "shared-b"], ReportColumns.Read(report, "Key"));
        Assert.Equal(["1", "1"], ReportColumns.Read(report, "Runs made"));
    }

    [Fact]
    public void Assert_the_build_place_is_named_and_places_are_never_added_up()
    {
        string report = WriteTables(Passed, Passed with { Place = BuildPlace.Sandbox });

        Assert.Equal(["local", "sandbox"], ReportColumns.Read(report, "Built"));
        Assert.Equal(["1", "1"], ReportColumns.Read(report, "Runs made"));
    }

    [Fact]
    public void Assert_a_regraded_result_is_marked()
    {
        RunResult regraded = Passed with { Place = BuildPlace.Sandbox, RegradedFrom = "0123456" };

        string report = Write(Passed, regraded);

        Assert.Equal(["no", "yes"], ReportColumns.Read(report, "Regraded"));
    }

    [Theory]
    [InlineData(TicketName, "older-key")]
    [InlineData("1-2-gone", TicketKey)]
    public void Assert_an_outdated_ticket_run_is_left_out_and_said(string ticket, string key)
    {
        RunResult outdated = Passed with { Ticket = ticket, Key = Passed.Key with { Ticket = key } };

        string report = Write(Passed, outdated);

        Assert.Equal(["1"], ReportColumns.Read(report, "Runs made"));
        Assert.Contains($"changed or is gone: {ticket} (runs: 1)", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_differing_versions_are_named_and_counted_together()
    {
        RunResult older = Passed with { Versions = [new WrapperVersion(Role.Writer, "2.1.0")] };
        RunResult newer = Passed with { Versions = [new WrapperVersion(Role.Writer, "2.1.1")] };

        string report = Write(newer, older);

        Assert.Equal(["2"], ReportColumns.Read(report, "Runs made"));
        Assert.Equal(["writer 2.1.0, writer 2.1.1"], ReportColumns.Read(report, "Wrapper versions"));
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

        Assert.Equal(["writer", "reviewer"], ReportColumns.Read(report, "Role"));
        Assert.Equal([HaikuId, SonnetId], ReportColumns.Read(report, "Model"));
        Assert.Equal(["200", "150"], ReportColumns.Read(report, "Input"));
        Assert.Equal(["20", "15"], ReportColumns.Read(report, "Output"));
        Assert.Equal(["3,000", "2,000"], ReportColumns.Read(report, "Cache write"));
        Assert.Equal(["40,000", "25,000"], ReportColumns.Read(report, "Cache read"));
        Assert.Equal(["0.0300", "0.0200"], ReportColumns.Read(report, "Cost in USD"));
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

        Assert.Equal(["none"], ReportColumns.Read(report, "Cost in USD"));
        Assert.Equal(["none"], ReportColumns.Read(report, "Subagent models"));
    }

    [Fact]
    public void Assert_failures_are_counted_per_reason()
    {
        string report = Write(
            Fail(FailReason.HiddenTestsFailed),
            Fail(FailReason.TurnCap),
            Fail(FailReason.HiddenTestsFailed),
            Passed);

        Assert.Equal(["TurnCap 1, HiddenTestsFailed 2"], ReportColumns.Read(report, "Failures"));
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

        Assert.Equal(["0.0200 (too low)", "0.0300"], ReportColumns.Read(report, "Cost in USD"));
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

        Assert.Equal([$"{HaikuId}, {OpusId}"], ReportColumns.Read(report, "Subagent models"));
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
        RunResult skilled = Passed with { Setup = "haiku@low+skills", Key = Passed.Key with { Shared = "shared-s" } };

        string tables = WriteTables(Passed, skilled);

        Assert.Equal(["haiku@low", "haiku@low+skills"], ReportColumns.Read(tables, "Setup"));
        Assert.Equal(["1 of 1", "1 of 1"], ReportColumns.Read(tables, "Passed"));
    }

    [Fact]
    public void Assert_the_report_says_why_such_a_setup_has_no_runs_without_skills()
    {
        string setup = Setup.Parse("gpt-oss:20b/opus+skills~opencode").FolderName;
        RunResult[] runs =
        [
            .. Enumerable.Range(1, 9)
                .Select(number => Fail(FailReason.TurnCap) with { Setup = setup, Repeat = 1 + (number % 3) }),
            Passed with { Setup = setup, Repeat = 4 },
        ];

        string report = Write(runs);

        Assert.Contains(
            $"## Not run without skills\n\n- {setup}: fails nearly everything with skills, and is not run without",
            report,
            StringComparison.Ordinal);
    }

    private static RunResult Fail(FailReason reason) =>
        Passed with { IsPassed = false, Reason = reason, HasPassedHidden = false, HasPassedCheck = false };

    private static RoleUsage Use(Role role, string model, TokenCount tokens) => new RoleUsage(role, model, tokens);

    private static CurrentCase Current(string name, Planted defect) =>
        new CurrentCase(new CaseName(Ticket: FeeTicket, Case: name), Key: name, defect);

    private static string WriteTables(params RunResult[] results) => Write(results).Split("## Runs")[1];

    private static string Write(params RunResult[] results) =>
        Report.Write(new ReportInputs(results, CurrentKeys, Scores: [], Reviews: [], Matches: [], Cases));

    private static string WriteReviews(params ReviewResult[] reviews) =>
        Report.Write(new ReportInputs(Results: [], CurrentKeys, Scores: [], reviews, [Match], Cases));
}
