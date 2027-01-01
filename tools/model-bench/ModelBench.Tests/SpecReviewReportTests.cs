using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecReviewReportTests : IDisposable
{
    private const string Heading = "## Spec review test";

    private const string Named = "- Important: spec.md:1: the fee is missing";

    private const string Low = "- Minor: spec.md:1: the fee could be named";

    private const string Extra = "- Critical: spec.md:9: the due day is charged";

    private const string Valid = "- Important: spec.md:3: no criterion says when";

    private const string ModelId = "claude-haiku-5-5";

    private const int Repeats = 3;

    private static readonly string[] PlantedCases = ["planted-1", "planted-2"];

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly Ticket _ticket;

    public SpecReviewReportTests()
    {
        _ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockPlantedSpecs.Write(_ticket);
    }

    public void Dispose() => _repository.Dispose();

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    [Fact]
    public void Assert_the_spec_review_leaderboard_shows_found_extra_findings_clean_failures_and_tokens()
    {
        Fill("haiku@low+skills", new Tally { Found = 2, TooLow = 1, ExtraFindings = 1, Failed = 1, Tokens = 1200 });
        SaveClean("haiku@low+skills", repeat: 1, Extra, FindingValidity.Invented);
        SaveClean("haiku@low+skills", repeat: 2, Valid, FindingValidity.Valid);

        string part = WritePart();

        Assert.Equal(["1"], ReportColumns.Read(part, "Rank"));
        Assert.Equal(["haiku@low+skills"], ReportColumns.Read(part, "Setup"));
        Assert.Equal(["sandbox"], ReportColumns.Read(part, "Built"));
        Assert.Equal(["1.5"], ReportColumns.Read(part, "Score"));
        Assert.Equal(["2/6"], ReportColumns.Read(part, "Found"));
        Assert.Equal(["1/6"], ReportColumns.Read(part, "Found, rated too low"));
        Assert.Equal(["3"], ReportColumns.Read(part, "Unmatched"));
        Assert.Equal(["1/3"], ReportColumns.Read(part, "False alarms"));
        Assert.Equal(["1/3"], ReportColumns.Read(part, "Not clean, valid finding"));
        Assert.Equal(["1"], ReportColumns.Read(part, "Invented"));
        Assert.Equal(["1"], ReportColumns.Read(part, "Failed"));
        Assert.Equal(["TurnCap 1"], ReportColumns.Read(part, "Failures"));
        Assert.Equal(["9 of 9"], ReportColumns.Read(part, "Reviews"));
        Assert.Equal(["1,200"], ReportColumns.Read(part, "Tokens per review"));
        Assert.Contains($"| {_ticket.Name} planted-1 | 2/3 |", part, StringComparison.Ordinal);
        Assert.Contains($"| {_ticket.Name} planted-2 | 0/3 |", part, StringComparison.Ordinal);
        Assert.Contains($"| reviewer | {ModelId} |", part, StringComparison.Ordinal);
        Assert.DoesNotContain("No results to show.", WriteReport(), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_rows_are_ordered_by_score_rejected_failed_extra_findings_and_tokens()
    {
        Fill("a-rejected", new Tally { Found = 3, Rejected = 1 });
        Fill("b-failed", new Tally { Found = 2, Failed = 1 });
        Fill("c-extra", new Tally { Found = 2, ExtraFindings = 1 });
        Fill("d-dearer", new Tally { Found = 2, Tokens = 200 });
        Fill("e-cheaper", new Tally { Found = 2, Tokens = 100 });
        Fill("f-best", new Tally { Found = 3, Tokens = 900 });

        string part = WritePart();

        Assert.Equal(
            ["f-best", "e-cheaper", "d-dearer", "c-extra", "b-failed", "a-rejected"],
            ReportColumns.Read(part, "Setup"));
        Assert.Equal(["1", "2", "3", "4", "5", "6"], ReportColumns.Read(part, "Rank"));
        Assert.Equal(["3.0", "2.0", "2.0", "2.0", "2.0", "2.0"], ReportColumns.Read(part, "Score"));
    }

    [Fact]
    public void Assert_a_defect_rated_too_low_counts_half_a_point()
    {
        Fill("a-found", new Tally { Found = 1 });
        Fill("b-rated-too-low", new Tally { TooLow = 3 });

        string part = WritePart();

        Assert.Equal(["b-rated-too-low", "a-found"], ReportColumns.Read(part, "Setup"));
        Assert.Equal(["1.5", "1.0"], ReportColumns.Read(part, "Score"));
        Assert.Equal(["0/6", "1/6"], ReportColumns.Read(part, "Found"));
    }

    [Fact]
    public void Assert_a_false_alarm_costs_as_much_as_a_found_defect_gains()
    {
        Fill("a-alarmed", new Tally { Found = 1, Rejected = 1 });
        Fill("b-silent", new Tally());

        string part = WritePart();

        Assert.Equal(["b-silent", "a-alarmed"], ReportColumns.Read(part, "Setup"));
        Assert.Equal(["0.0", "0.0"], ReportColumns.Read(part, "Score"));
    }

    [Fact]
    public void Assert_a_row_with_a_review_missing_or_unjudged_gets_no_rank()
    {
        Fill("a-missing", new Tally { Found = 6 });
        File.Delete(Path.Combine(
            ReviewStore.OfSpecReviews(ResultsFolder).Folder(
                new ReviewSlot(_ticket.Name, Case: "planted-2", Setup: "a-missing", Repeat: 3),
                BuildPlace.Sandbox),
            "result.json"));
        Fill("b-unjudged", new Tally { Found = 6 });
        Save(Create("b-unjudged", "planted-1", "- Important: spec.md:5: never judged") with { Repeat = 1 });
        Fill("c-complete", new Tally());

        string part = WritePart();

        Assert.Equal(["c-complete", "a-missing", "b-unjudged"], ReportColumns.Read(part, "Setup"));
        Assert.Equal(["1", "-", "-"], ReportColumns.Read(part, "Rank"));
        Assert.Equal(["0.0", "-", "-"], ReportColumns.Read(part, "Score"));
        Assert.Equal(["9 of 9", "8 of 9", "9 of 9"], ReportColumns.Read(part, "Reviews"));
        Assert.Equal(["0", "0", "1"], ReportColumns.Read(part, "Unjudged"));
    }

    [Fact]
    public void Assert_spec_reviews_change_no_figure_of_the_review_test()
    {
        new ReviewStore(ResultsFolder).Save(
            MockReviewResults.Create(_repository.Files, _ticket, "planted-1", Extra));
        string alone = WriteReport();
        Fill("haiku@low", new Tally { Found = 6, Tokens = 500 });

        string report = WriteReport();

        Assert.DoesNotContain(Heading, alone, StringComparison.Ordinal);
        Assert.Equal(alone.TrimEnd(), report[..report.IndexOf(Heading, StringComparison.Ordinal)].TrimEnd());
    }

    [Fact]
    public void Assert_a_spec_review_of_a_changed_case_is_left_out_and_named()
    {
        ReviewResult review = Create("haiku@low+skills", "clean", findings: "");
        Save(review with { Key = review.Key with { Ticket = "older case" } });

        string part = WritePart();

        Assert.Contains(
            $"Left out of the spec review test, as the case has changed or is gone: {_ticket.Name} clean (reviews: 1)",
            part,
            StringComparison.Ordinal);
        Assert.DoesNotContain("| Rank |", part, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_report_names_the_refused_calls_of_a_spec_review()
    {
        Save(Create("haiku@low+skills", "clean", findings: "") with { Flags = ["cat /etc/passwd"] });

        string report = WriteReport();

        Assert.Contains(
            $"- spec-reviews/{_ticket.Name}/clean/haiku@low+skills/1: cat /etc/passwd",
            report,
            StringComparison.Ordinal);
    }

    private void Fill(string setup, Tally tally)
    {
        (string Case, int Repeat)[] planted =
        [
            .. PlantedCases.SelectMany(name => Enumerable.Range(1, Repeats).Select(repeat => (name, repeat))),
        ];
        foreach (((string Case, int Repeat) slot, int index) in planted.Select((slot, index) => (slot, index)))
        {
            bool isFailed = index >= planted.Length - tally.Failed;
            string[] findings =
            [
                .. index < tally.Found ? [Named] : Array.Empty<string>(),
                .. index >= tally.Found && index < tally.Found + tally.TooLow ? [Low] : Array.Empty<string>(),
                .. index < tally.ExtraFindings ? [Extra] : Array.Empty<string>(),
            ];
            ReviewResult review = Create(setup, slot.Case, string.Join('\n', findings)) with { Repeat = slot.Repeat };
            Save(Use(isFailed ? review with { Reason = FailReason.TurnCap, Findings = "" } : review, tally.Tokens));
        }

        foreach (int repeat in Enumerable.Range(1, Repeats))
        {
            string findings = repeat <= tally.Rejected ? Extra : "";
            ReviewResult review = Create(setup, "clean", findings) with { Repeat = repeat };
            Save(Use(review, tally.Tokens));
            Check(review, FindingValidity.Invented);
        }
    }

    private void SaveClean(string setup, int repeat, string findings, FindingValidity validity)
    {
        ReviewResult review = Use(Create(setup, "clean", findings) with { Repeat = repeat }, tokens: 1200);
        Save(review);
        Check(review, validity);
    }

    private static ReviewResult Use(ReviewResult review, long tokens) => review with
    {
        Usage = [new RoleUsage(Role.Reviewer, ModelId, TokenCount.Zero with { CacheRead = tokens })],
    };

    private ReviewResult Create(string setup, string caseName, string findings) =>
        MockReviewResults.CreateOfSpec(_repository.Files, _ticket, caseName, findings) with
        {
            Setup = setup,
            Verdict = findings.Length == 0 ? ReviewVerdict.Clean : ReviewVerdict.NotClean,
        };

    private void Save(ReviewResult review) => ReviewStore.OfSpecReviews(ResultsFolder).Save(review);

    private void Check(ReviewResult review, FindingValidity validity)
    {
        foreach (string finding in JudgedReview.ListFindings(review))
        {
            new CheckStore(ResultsFolder).Save(new FindingCheck(
                Finding: finding,
                CaseKey: review.Key.Ticket,
                RulesHash: CodeChange.HashText(review.JudgedBy),
                JudgeModel: "judge",
                JudgeSession: "session",
                Validity: validity));
        }
    }

    private void SaveMatches()
    {
        (string Reply, bool IsMatch)[] judged = [(Named, true), (Low, true), (Extra, false)];
        foreach ((string reply, bool isMatch) in judged)
        {
            ReviewResult review = Create("any", "planted-1", reply);
            string finding = JudgedReview.ListFindings(review)
                .Concat(JudgedReview.ListMinorFindings(review))
                .Single();
            new MatchStore(ResultsFolder).Save(new FindingMatch(
                Finding: finding,
                DefectLine: MockPlantedSpecs.Defect,
                JudgeModel: "judge",
                JudgeSession: "session",
                IsMatch: isMatch));
        }
    }

    private string WriteReport()
    {
        SaveMatches();
        return Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));
    }

    private string WritePart()
    {
        string report = WriteReport();
        return report[report.IndexOf(Heading, StringComparison.Ordinal)..];
    }

    private sealed record Tally
    {
        public int Found { get; init; }

        public int TooLow { get; init; }

        public int ExtraFindings { get; init; }

        public int Rejected { get; init; }

        public int Failed { get; init; }

        public long Tokens { get; init; }
    }
}
