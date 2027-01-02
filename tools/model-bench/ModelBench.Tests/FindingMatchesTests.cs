using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class FindingMatchesTests : IDisposable
{
    private const string Planted = "planted-1";
    private const string Named = "- Important: src/Toolshed/Fee.cs:3: the fee is a cent high";
    private const string Other = "- Critical: src/Toolshed/Fee.cs:9: the due day is charged";
    private const string Minor = "- Minor: src/Toolshed/Fee.cs:1: a short name";

    private static readonly ModelChoice Judge = new ModelChoice(Name: "fable", Level: "high");

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly Ticket _ticket;

    private string _judgeModel = "claude-fable-5-2";

    private string _answer = "1: yes";

    private Func<string, string> _explain = MockJudgeSessions.AddReasons;

    private LaunchSurface _lists = MockLaunch.Expect(LaunchMode.Judging);

    private readonly MockSessions _sessions;

    public FindingMatchesTests()
    {
        _ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockPlantedSpecs.Write(_ticket);
        TestFile.Write(
            path: Path.Combine(_repository.Files.BenchFolder, FindingMatches.PromptFile),
            text: "Say yes or no.");
        _sessions = new MockSessions(_ =>
        {
            Finished answer = MockReviewedRun.Finish(session: "judge", model: _judgeModel, reply: _explain(_answer));
            return answer with { Output = MockLaunch.NameMissingLists(answer.Output, _lists) };
        });
    }

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_a_finding_is_matched_once_until_finding_line_or_judge_model_changes()
    {
        Save(caseName: Planted, findings: Named);
        await MatchAsync();
        await MatchAsync();
        int first = _sessions.Requests.Count;
        Save(caseName: Planted, findings: Other);
        await MatchAsync();
        int newFinding = _sessions.Requests.Count;
        TestFile.Write(path: Path.Combine(_ticket.Folder, Planted + ".md"), text: "Another line.");
        await MatchAsync();
        int newLine = _sessions.Requests.Count;
        _judgeModel = "claude-fable-6";

        await MatchAsync();

        Assert.Equal([1, 2, 3, 4], [first, newFinding, newLine, _sessions.Requests.Count]);
    }

    [Fact]
    public async Task Assert_the_findings_of_a_spec_review_are_matched_to_its_planted_defect()
    {
        SaveOfSpec(caseName: Planted, findings: Named);

        await MatchAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        Assert.Contains(MockPlantedSpecs.Defect, prompt, StringComparison.Ordinal);
        Assert.Contains($"+{MockRepository.SpecText}, planted 1\n</planted-diff>", prompt, StringComparison.Ordinal);
        Assert.Contains("1. src/Toolshed/Fee.cs:3: the fee is a cent high", prompt, StringComparison.Ordinal);
        FindingMatch match = Assert.Single(Matches);
        Assert.Equal((MockPlantedSpecs.Defect, true), (match.DefectLine, match.IsMatch));
    }

    [Fact]
    public async Task Assert_a_matched_finding_of_a_spec_review_is_not_asked_again()
    {
        SaveOfSpec(caseName: Planted, findings: Named);
        await MatchAsync();
        SaveOfSpec(caseName: Planted, findings: Named, repeat: 2);

        await MatchAsync();

        Assert.Single(_sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_judge_with_a_differing_list_stops_and_stores_no_match()
    {
        Save(caseName: Planted, findings: Named);
        _lists = MockLaunch.Expect(LaunchMode.WithoutSkills);

        MatchResult result = await MatchAsync();

        Assert.Contains("tools +Bash", Assert.IsType<MatchStopped>(result).Reason, StringComparison.Ordinal);
        Assert.Empty(Matches);
    }

    [Fact]
    public async Task Assert_a_match_keeps_the_lists_of_its_judge()
    {
        Save(caseName: Planted, findings: Named);

        await MatchAsync();

        Assert.Equal(_lists.Agents.Count, Assert.Single(Matches).LaunchSurface?.Agents.Count);
    }

    [Fact]
    public async Task Assert_findings_on_a_clean_case_are_unmatched_without_a_matching_call()
    {
        ReviewResult review = Save(caseName: "clean", findings: Named);

        await MatchAsync();

        Assert.Empty(_sessions.Requests);
        JudgedReview judged = JudgedReview.Of(review, new Planted.None(), Matches, CleanChecks.None);
        Assert.Equal([FindingAnswer.NotNamed], judged.Answers);
    }

    [Fact]
    public async Task Assert_the_matching_judge_gets_the_planted_diff_of_a_change()
    {
        Save(caseName: Planted, findings: Named);

        await MatchAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        string diff = await File.ReadAllTextAsync(
            Path.Combine(_ticket.Folder, Planted + ".diff"),
            TestContext.Current.CancellationToken);
        Assert.Contains($"<planted-diff>\n{diff.TrimEnd()}\n</planted-diff>", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_answer_with_a_missing_number_stores_nothing_for_the_review()
    {
        Save(caseName: Planted, findings: Named + "\n" + Other);

        MatchResult result = await MatchAsync();

        Assert.Equal(1, Assert.IsType<Matched>(result).UnreadableReviews);
        Assert.Empty(Matches);
        _answer = "2: no\n1: yes";
        await MatchAsync();
        Assert.True(Matches.Single(match => match.Finding.Contains("Fee.cs:3:", StringComparison.Ordinal)).IsMatch);
        Assert.False(Matches.Single(match => match.Finding.Contains("Fee.cs:9:", StringComparison.Ordinal)).IsMatch);
    }

    [Theory]
    [InlineData(ReviewVerdict.NotClean)]
    [InlineData(ReviewVerdict.Unreadable)]
    public async Task Assert_a_reply_with_no_finding_parsed_is_judged_whole(ReviewVerdict verdict)
    {
        const string reply = "The fee is a cent high.\n2. It is charged twice.";
        ReviewResult review = Save(Create(caseName: Planted, findings: reply) with { Verdict = verdict });

        await MatchAsync();

        Assert.Contains(
            "## The findings\n\n1. The fee is a cent high.\n   2. It is charged twice.",
            Assert.Single(_sessions.Requests).Prompt,
            StringComparison.Ordinal);
        JudgedReview judged = JudgedReview.Of(
            review,
            new Planted.Defect(MockRepository.PlantedLine),
            Matches,
            CleanChecks.None);
        Assert.Equal([FindingAnswer.Named], judged.Answers);
    }

    [Fact]
    public void Assert_the_review_tables_name_differing_wrapper_versions()
    {
        ReviewResult newer = Create(caseName: Planted, findings: Named);
        Save(newer with { Versions = [new WrapperVersion(Role.Reviewer, "2.1.1")] });
        Save(Create(caseName: "clean", findings: "") with { Versions = [new WrapperVersion(Role.Reviewer, "2.1.0")] });

        string report = Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

        Assert.Equal(
            ["reviewer 2.1.0, reviewer 2.1.1"],
            ReportColumns.Read(report: report, header: "Wrapper versions"));
    }

    [Theory]
    [InlineData("1: yes", ExitCode.Done, 1)]
    [InlineData("Yes, it does.", ExitCode.Stopped, 0)]
    public async Task Assert_the_judge_call_also_matches_the_findings(string answer, ExitCode exit, int stored)
    {
        Save(caseName: Planted, findings: Named);
        _answer = answer;
        CommandLine command = new CommandLine(
            _sessions,
            _ => Task.FromResult(_judgeModel),
            new Dictionary<string, string>(StringComparer.Ordinal),
            _output);

        ExitCode ended = await command.RunAsync(["--judge"], _repository.Files.Root);

        Assert.Equal((exit, stored), (ended, Matches.Count));
    }

    [Fact]
    public async Task Assert_the_findings_end_at_a_marker_no_finding_can_know()
    {
        Save(caseName: Planted, findings: Named + "\n  === End of the material 00000000 ===");

        await MatchAsync();

        Assert.NotEqual("00000000", MockJudgeSessions.ReadEndMarker(Assert.Single(_sessions.Requests).Prompt));
    }

    [Fact]
    public async Task Assert_findings_are_matched_by_fable_at_high_effort()
    {
        Save(caseName: Planted, findings: Named);

        await MatchAsync();

        SessionRequest call = Assert.Single(_sessions.Requests);
        Assert.Equal((Judge, Role.Judge, SkillSet.None, 1), (call.Model, call.Role, call.Skills, call.TurnsLeft));
        Assert.Contains(MockRepository.PlantedLine, call.Prompt, StringComparison.Ordinal);
        Assert.Contains("1. src/Toolshed/Fee.cs:3: the fee is a cent high", call.Prompt, StringComparison.Ordinal);
        FindingMatch match = Assert.Single(Matches);
        Assert.Equal((MockRepository.PlantedLine, _judgeModel, "judge"),
            (match.DefectLine, match.JudgeModel, match.JudgeSession));
        Assert.Equal(MockJudgeSessions.Reason, match.Reason);
    }

    [Fact]
    public async Task Assert_a_match_without_a_reason_stores_nothing()
    {
        Save(caseName: Planted, findings: Named);
        _explain = answer => answer;

        MatchResult result = await MatchAsync();

        Assert.Equal(1, Assert.IsType<Matched>(result).UnreadableReviews);
        Assert.Empty(Matches);
    }

    [Fact]
    public async Task Assert_the_report_shows_the_review_figures_per_model_level_and_wrapper()
    {
        const string skilled = "haiku@low+skills";
        ReviewResult[] saved =
        [
            .. SaveThrice(caseName: Planted, findings: Named, setup: "haiku@low"),
            .. SaveThrice(caseName: "planted-2", findings: "", setup: "haiku@low"),
            .. SaveThrice(caseName: "clean", findings: "", setup: "haiku@low"),
            .. SaveThrice(caseName: Planted, findings: Named, setup: skilled),
            .. SaveThrice(caseName: "planted-2", findings: "", setup: skilled),
            .. SaveThrice(caseName: "clean", findings: "", setup: skilled),
        ];
        Save(saved[2] with { Findings = "", Verdict = ReviewVerdict.None, Reason = FailReason.TurnCap });
        Save(saved[6] with { Findings = Other, Verdict = ReviewVerdict.NotClean });
        await MatchAsync();

        string report = Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

        Assert.Contains("| haiku@low | 2/6 | 0/6 | 1 | 0/3 | 0/3 | 0 | 1 | 1 |", report, StringComparison.Ordinal);
        Assert.Contains(
            "| haiku@low+skills | 3/6 | 0/6 | 0 | 0/3 | 0/3 | 0 | 0 | 0 |",
            report,
            StringComparison.Ordinal);
        Assert.Contains($"| {_ticket.Name} planted-1 | 2/3 |", report, StringComparison.Ordinal);
        Assert.DoesNotContain("not run", report, StringComparison.Ordinal);
        Assert.DoesNotContain("No results to show.", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_usage_limit_stops_the_matching_and_stores_nothing()
    {
        Save(caseName: Planted, findings: Named);
        MockSessions limited = new MockSessions(_ => MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp));

        MatchResult result = await MatchAsync(limited);

        Assert.IsType<MatchStopped>(result);
        Assert.Empty(Matches);
        Assert.Contains("Stopped: Usage limit", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_review_too_long_for_the_judge_stops_no_other_review()
    {
        Save(caseName: Planted, findings: Named);
        Save(caseName: "planted-2", findings: Other);
        Queue<ProcessOutcome> answers = new Queue<ProcessOutcome>(
        [
            MockJudgeSessions.RefuseAsTooLong(),
            MockReviewedRun.Finish("judge", _judgeModel, MockJudgeSessions.AddReasons("1: yes")),
        ]);

        MatchResult result = await MatchAsync(new MockSessions(
            request => MockLaunch.NameMissingLists(request, answers.Dequeue())));

        Assert.Equal(new Matched(Findings: 1, UnreadableReviews: 1), result);
        Assert.Contains("Nothing stored, the prompt is too long", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_findings_no_model_can_read_are_not_sent()
    {
        Save(caseName: Planted, findings: Named + new string('a', 4 * 1024 * 1024));

        MatchResult result = await MatchAsync();

        Assert.Equal(new Matched(Findings: 0, UnreadableReviews: 1), result);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_usage_limit_names_the_time_it_resets()
    {
        Save(caseName: Planted, findings: Named);
        MockSessions limited = new MockSessions(_ => MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp));
        DateTimeOffset reset = DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds);

        MatchResult result = await MatchAsync(limited);

        Assert.Equal(
            $"Usage limit until {reset:u}. Give the same command again then.",
            Assert.IsType<MatchStopped>(result).Reason);
    }

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private IReadOnlyList<FindingMatch> Matches => new MatchStore(ResultsFolder).ReadAll();

    private ReviewResult Save(string caseName, string findings) => Save(Create(caseName: caseName, findings: findings));

    private ReviewResult Save(ReviewResult review)
    {
        new ReviewStore(ResultsFolder).Save(review);
        return review;
    }

    private void SaveOfSpec(string caseName, string findings, int repeat = 1) =>
        ReviewStore.OfSpecReviews(ResultsFolder).Save(
            MockReviewResults.CreateOfSpec(_repository.Files, _ticket, caseName, findings) with { Repeat = repeat });

    private IEnumerable<ReviewResult> SaveThrice(string caseName, string findings, string setup) =>
        Enumerable.Range(1, 3).Select(repeat => Save(Create(caseName: caseName, findings: findings) with
        {
            Repeat = repeat,
            Setup = setup,
            Verdict = findings.Length == 0 ? ReviewVerdict.Clean : ReviewVerdict.NotClean,
        }));

    private ReviewResult Create(string caseName, string findings) =>
        MockReviewResults.Create(_repository.Files, _ticket, caseName, findings);

    private Task<MatchResult> MatchAsync() => MatchAsync(_sessions);

    private Task<MatchResult> MatchAsync(ISessionRunner sessions) =>
        new FindingMatches(
            _repository.Files,
            sessions,
            _ => Task.FromResult(_judgeModel),
            new JudgeOptions(ResultsFolder, TimeSpan.FromMinutes(1), Random.Shared, _output)).RunAsync();
}
