using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReportTests
{
    [Fact]
    public void Assert_the_report_shows_what_each_local_setup_used()
    {
        ModelShare partly = new ModelShare(Bytes: 1000, GraphicsBytes: 485);
        LocalLoad small = new LocalLoad(Role.Writer, "gpt-oss:20b", 64_000, 9000, partly, IsPromptRefused: false);
        RunResult first = Passed with { Setup = "gpt-oss_20b", LocalLoads = [small] };
        RunResult second = first with
        {
            Repeat = 2,
            LocalLoads = [small with { LargestPromptTokens = 61_000, IsPromptRefused = true }],
        };

        string report = Write(first, second);

        Assert.Equal(["64,000"], ReportColumns.Read(report, "Context size"));
        Assert.Equal(["61,000"], ReportColumns.Read(report, "Largest prompt"));
        Assert.Equal(["48%"], ReportColumns.Read(report, "On graphics card"));
        Assert.Equal(["52%"], ReportColumns.Read(report, "On processor"));
        Assert.Contains(
            $"refused as too long:\n- gpt-oss_20b, {TicketName}, run 2",
            report,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_an_unknown_share_or_prompt_size_is_shown_as_unknown()
    {
        LocalLoad unknown = new LocalLoad(Role.Writer, "gpt-oss:20b", 64_000, 0, Share: null, IsPromptRefused: false);

        string report = Write(Passed with { LocalLoads = [unknown] });

        Assert.Equal(["-"], ReportColumns.Read(report, "Largest prompt"));
        Assert.Equal(["-"], ReportColumns.Read(report, "On graphics card"));
        Assert.Equal(["-"], ReportColumns.Read(report, "On processor"));
        Assert.Contains("No prompt was refused as too long.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_each_part_shows_the_local_models_of_its_own_runs()
    {
        string report = Report.Write(CreateLocalInputs());

        Assert.Equal(["gpt-oss_20b"], ReadLocalSetups(report, "## Local models"));
        Assert.Equal(["gpt-oss_120b"], ReadLocalSetups(report, "### Local models of the spec test"));
        Assert.Equal(["qwen3_8b+skills"], ReadLocalSetups(report, "## Local models of the review test"));
        Assert.Equal(["qwen3_32b+skills"], ReadLocalSetups(report, "### Local models of the spec review test"));
        Assert.Contains($"- qwen3_8b+skills, {TicketName}, clean, run 1", report, StringComparison.Ordinal);
        Assert.Contains($"- qwen3_32b+skills, {TicketName}, clean, run 1", report, StringComparison.Ordinal);
    }

    private static ReportInputs CreateLocalInputs()
    {
        LocalLoad load = new LocalLoad(Role.Writer, "gpt-oss:20b", 64_000, 9000, Share: null, IsPromptRefused: false);
        LocalLoad refused = load with { Role = Role.Reviewer, IsPromptRefused = true };
        ReviewResult review = CreateLocalReview("qwen3_8b+skills", refused);
        CurrentCase clean = new CurrentCase(new CaseName(TicketName, "clean"), review.Key.Ticket, new Planted.None());
        return new ReportInputs(
            Results: [Passed with { Setup = "gpt-oss_20b", LocalLoads = [load] }],
            CurrentKeys,
            Scores: [],
            Reviews: [review],
            Matches: [],
            new CurrentCases([clean]))
        {
            SpecRuns = [CreateLocalSpecRun(load)],
            CurrentSpecTicketKeys = CurrentKeys,
            SpecReviews = [CreateLocalReview("qwen3_32b+skills", refused) with { IsOfSpec = true }],
        };
    }

    private static SpecResult CreateLocalSpecRun(LocalLoad load) => new SpecResult(
        Ticket: TicketName,
        Tier: 1,
        Setup: "gpt-oss_120b",
        Repeat: 1,
        Key: Passed.Key,
        Reason: FailReason.None,
        Reply: null,
        Usage: [],
        Place: BuildPlace.Local)
    {
        LocalLoads = [load],
    };

    private static string[] ReadLocalSetups(string report, string heading) =>
        ReportColumns.Read(report[report.IndexOf($"\n{heading}\n", StringComparison.Ordinal)..], "Setup");

    private static ReviewResult CreateLocalReview(string setup, LocalLoad load) => new ReviewResult(
        Ticket: TicketName,
        Case: "clean",
        Setup: setup,
        Repeat: 1,
        Key: new RunKey(Ticket: "case-key", Shared: "shared"),
        Verdict: ReviewVerdict.Clean,
        Findings: "",
        Reason: FailReason.None,
        Usage: [],
        ServerRequests: 1,
        Versions: [],
        Place: BuildPlace.Local)
    {
        LocalLoads = [load],
    };

    [Fact]
    public void Assert_the_report_shows_the_minutes_per_run()
    {
        string report = Write(
            Passed with { WallTime = TimeSpan.FromMinutes(2) },
            Passed with { Repeat = 2, WallTime = TimeSpan.FromMinutes(5) });

        Assert.Equal(["3.5"], ReportColumns.Read(report, "Minutes per run"));
    }
}
