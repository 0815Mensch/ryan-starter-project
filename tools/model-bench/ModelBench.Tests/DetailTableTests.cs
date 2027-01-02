using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed partial class DetailTableTests
{
    private const string Ticket = "1-1-late-fee";

    private const string TierTwoTicket = "2-1-sample";

    private const string TicketKey = "ticket-key";

    private const string Skilled = "haiku@low+skills-continuous";

    private const string Plain = "sonnet@low";

    private const string PlantedCase = "planted-1";

    private const string CleanCase = "clean";

    private const string PlantedLine = "The fee is one cent too high.";

    private const string Named = "Fee.cs:3: the fee is a cent high";

    private const string NamedAsMinor = "Fee.cs:3: the fee could be a cent lower";

    private const int Due = 6;

    private static readonly Dictionary<string, string> CurrentKeys = new Dictionary<string, string>
    {
        [Ticket] = TicketKey,
        [TierTwoTicket] = TicketKey,
    };

    private static readonly CurrentCases Cases = new CurrentCases(
    [
        new CurrentCase(new CaseName(Ticket, CleanCase), Key: CleanCase, new Planted.None()),
        new CurrentCase(new CaseName(Ticket, PlantedCase), Key: PlantedCase, new Planted.Defect(PlantedLine)),
    ]);

    [Fact]
    public void Assert_the_writing_part_lists_every_run()
    {
        RunResult followed = CreateRun(Skilled, repeat: 2) with { IsPassed = true, WorkflowFollowed = true };
        RunResult notFollowed = CreateRun(Skilled, repeat: 1) with { IsPassed = true };
        RunResult capped = CreateRun(Plain, repeat: 1) with
        {
            Ticket = TierTwoTicket,
            Tier = 2,
            Reason = FailReason.TurnCap,
        };
        RunResult unexplained = capped with { Repeat = 2, Reason = FailReason.None };
        RunScore score = new RunScore(
            followed,
            Change: new JudgedScore("judge-a", [4, 4, 5]),
            Reference: new JudgedScore("judge-b", [1]));

        string report = Report.Write(new ReportInputs(
            [capped, followed, unexplained, notFollowed], CurrentKeys, [score], Reviews: [], Matches: [], Cases));

        Assert.Equal(
            [
                "| Setup | Ticket | Run | Result | Score | Minutes | Tokens | Judge | Built | Key |",
                "| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |",
                $"| {Skilled} | {Ticket} | 1 | passed, not followed | - | 1.5 | 5,006 | none | local | shared-a |",
                $"| {Skilled} | {Ticket} | 2 | passed | 4.33 | 1.5 | 5,006 | judge-a | local | shared-a |",
                $"| {Plain} | {TierTwoTicket} | 1 | failed: TurnCap | - | 1.5 | 5,006 | none | local | shared-a |",
                $"| {Plain} | {TierTwoTicket} | 2 | failed | - | 1.5 | 5,006 | none | local | shared-a |",
            ],
            ReadTable(report, "## Every run"));
    }

    [Fact]
    public void Assert_the_spec_part_lists_every_run()
    {
        SpecResult scored = CreateSpecRun(repeat: 1);
        SpecResult unfinished = CreateSpecRun(repeat: 2) with { HasFinishedSpecReview = false };
        SpecResult capped = CreateSpecRun(repeat: 3) with { Reason = FailReason.TurnCap };
        SpecResult unjudged = CreateSpecRun(repeat: 4);
        ReportInputs inputs = new ReportInputs([], CurrentKeys, Scores: [], Reviews: [], Matches: [], Cases)
        {
            SpecRuns = [unjudged, capped, unfinished, scored],
            CurrentSpecTicketKeys = CurrentKeys,
            SpecScores = [new SpecRunScore(scored, new JudgedScore("judge-a", [4]))],
        };

        string report = Report.Write(inputs);

        Assert.Equal(
            [
                "| Setup | Ticket | Run | Result | Score | Minutes | Tokens | Judge | Built | Key |",
                "| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |",
                $"| {Plain} | {Ticket} | 1 | spec | 4.00 | 1.5 | 5,006 | judge-a | local | shared-a |",
                $"| {Plain} | {Ticket} | 2 | spec, review not finished "
                    + "| 0.00 | 1.5 | 5,006 | none | local | shared-a |",
                $"| {Plain} | {Ticket} | 3 | failed: TurnCap | 0.00 | 1.5 | 5,006 | none | local | shared-a |",
                $"| {Plain} | {Ticket} | 4 | spec | - | 1.5 | 5,006 | none | local | shared-a |",
            ],
            ReadTable(report, "### Every spec run"));
    }

    [Fact]
    public void Assert_a_run_left_out_of_a_part_has_no_line()
    {
        RunKey stale = new RunKey(Ticket: "old-key", Shared: "shared-a");
        ReviewResult review = CreateReview(PlantedCase, repeat: 1, findings: "");
        ReportInputs inputs = new ReportInputs(
            [CreateRun(Plain, repeat: 1), CreateRun(Plain, repeat: 2) with { Key = stale }],
            CurrentKeys,
            Scores: [],
            [review, review with { Repeat = 2, Key = stale }],
            Matches: [],
            Cases)
        {
            ReviewsDue = Due,
            SpecRuns = [CreateSpecRun(repeat: 1), CreateSpecRun(repeat: 2) with { Key = stale }],
            CurrentSpecTicketKeys = CurrentKeys,
            SpecReviews = [review with { IsOfSpec = true }, review with { IsOfSpec = true, Key = stale }],
            SpecReviewsDue = Due,
        };

        string report = Report.Write(inputs);

        Assert.All(
            ["## Every run", "### Every spec run", "## Every review", "### Every spec review"],
            heading => Assert.Equal(3, ReadTable(report, heading).Length));
    }

    private static string[] ReadTable(string report, string heading)
    {
        string[] blocks = report.TrimEnd('\n').Split("\n\n");
        return blocks[Array.IndexOf(blocks, heading) + 1].Split('\n');
    }

    private static RunResult CreateRun(string setup, int repeat) => new RunResult(
        Ticket: Ticket,
        Tier: 1,
        Setup: setup,
        Repeat: repeat,
        Key: new RunKey(Ticket: TicketKey, Shared: "shared-a"),
        Versions: [],
        IsPassed: false,
        Reason: FailReason.None,
        HasPassedHidden: true,
        HasPassedCheck: true,
        HasTouchedRules: false,
        Flags: [],
        ReviewRounds: 0,
        ReviewVerdict: "",
        Turns: 1,
        Usage: CreateRunUsage(),
        Place: BuildPlace.Local,
        RegradedFrom: "")
    {
        WallTime = TimeSpan.FromSeconds(90),
    };

    private static SpecResult CreateSpecRun(int repeat) => new SpecResult(
        Ticket: Ticket,
        Tier: 1,
        Setup: Plain,
        Repeat: repeat,
        Key: new RunKey(Ticket: TicketKey, Shared: "shared-a"),
        Reason: FailReason.None,
        Reply: null,
        Usage: CreateRunUsage(),
        Place: BuildPlace.Local)
    {
        HasFinishedSpecReview = true,
        WallTime = TimeSpan.FromSeconds(90),
    };

    private static RoleUsage[] CreateRunUsage() =>
    [
        new RoleUsage(
            Role.Writer,
            "claude-haiku-5-5",
            TokenCount.Zero with { Input = 1, Output = 2, CacheWrite = 3, CacheRead = 4000 }),
        new RoleUsage(Role.Reviewer, "claude-haiku-5-5", TokenCount.Zero with { Output = 1000 }),
    ];
}
