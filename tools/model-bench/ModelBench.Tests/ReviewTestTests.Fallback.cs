using System.Globalization;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    private const int ReviewsOverFourTickets = 4 * ReviewsOfAModel;

    private const string DueLine =
        "Fails nearly everything with skills; --review-test again also reviews it without them: haiku@low";

    [Fact]
    public async Task Assert_a_model_with_4_of_24_named_is_reviewed_without_skills_by_the_next_call()
    {
        AddThreeMoreTickets();
        RecordWinner(Wrapper.Pi);
        await _reviews.RunAsync(FindingFaults(), LocalModel);
        Judge(named: 4);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult result = await _reviews.RunAsync(next, LocalModel);

        Assert.Equal(ReviewsOverFourTickets, next.Requests.Count);
        Assert.All(next.Requests, call => Assert.Equal(SkillSet.None, call.Skills));
        Assert.All(next.Requests, call => Assert.Equal(Wrapper.Pi, call.Wrapper));
        Assert.All(
            next.Requests,
            call => Assert.StartsWith(MockReviewPrompt.Text, call.Prompt, StringComparison.Ordinal));
        Assert.Equal(2 * ReviewsOverFourTickets, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
        Assert.All(
            _reviews.Store.ReadAll().Where(review => !review.Setup.Contains("+skills", StringComparison.Ordinal)),
            review => Assert.StartsWith(MockReviewPrompt.Text, review.JudgedBy, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_review_without_skills_gets_the_finalized_spec_in_its_prompt_and_copy()
    {
        AddThreeMoreTickets();
        RecordWinner(Wrapper.Pi);
        await _reviews.RunAsync(FindingFaults(), LocalModel);
        Judge(named: 4);
        List<(string Prompt, string Spec)> seen = [];
        MockSessions next = Watching(request => seen.Add((
            request.Prompt,
            string.Concat(Directory
                .EnumerateFiles(Path.Combine(request.Folder, "specs"), "spec.md", SearchOption.AllDirectories)
                .Select(File.ReadAllText)))));

        await _reviews.RunAsync(next, LocalModel);

        Assert.Equal(ReviewsOverFourTickets, seen.Count);
        Assert.All(seen, one =>
        {
            Assert.Contains(MockRepository.FinalSpecMark, one.Prompt, StringComparison.Ordinal);
            Assert.Contains(MockRepository.FinalSpecMark, one.Spec, StringComparison.Ordinal);
            Assert.DoesNotContain(MockRepository.SpecText, one.Prompt + one.Spec, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Assert_a_model_with_5_of_24_named_is_not()
    {
        AddThreeMoreTickets();
        await _reviews.RunAsync(FindingFaults(), Haiku);
        Judge(named: 5);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await _reviews.RunAsync(next, Haiku);

        Assert.Empty(next.Requests);
        Assert.DoesNotContain("Fails nearly everything", _reviews.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_model_with_a_review_not_yet_judged_is_named_as_waiting_for_the_judge()
    {
        await _reviews.RunAsync(FindingFaults(), Haiku);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await _reviews.RunAsync(next, Haiku);

        Assert.Empty(next.Requests);
        Assert.Contains(
            "Waiting for --judge, then --review-test again: haiku@low",
            _reviews.Output,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_model_that_answers_clean_everywhere_is_due_in_the_next_call()
    {
        MockSessions first = Reviewing(MockReviewedRun.FindsNothing);
        await _reviews.RunAsync(first, Haiku);
        string afterFirst = _reviews.Output;
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await _reviews.RunAsync(next, Haiku);

        Assert.Equal(ReviewsOfAModel, first.Requests.Count);
        Assert.Contains(DueLine, afterFirst, StringComparison.Ordinal);
        Assert.Equal(ReviewsOfAModel, next.Requests.Count);
        Assert.All(next.Requests, call => Assert.Equal(SkillSet.None, call.Skills));
    }

    [Fact]
    public async Task Assert_a_third_call_makes_no_review_twice()
    {
        await RunWithFallbackAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);
        MockSessions third = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult result = await _reviews.RunAsync(third, Haiku);

        Assert.Empty(third.Requests);
        Assert.Equal(2 * ReviewsOfAModel, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
    }

    [Fact]
    public async Task Assert_a_report_with_no_fallback_names_no_reviews_without_skills_as_not_run()
    {
        await _reviews.RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);

        string report = Report.Write(ReportInputs.Read(_reviews.Files, _reviews.ResultsFolder));

        Assert.DoesNotContain("skills not run", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_call_with_1_repeat_reviews_a_failing_model_without_skills_once_a_case()
    {
        MockSessions next = await CallAfterAFailingModelAsync("1");

        Assert.Equal(4 * Cases, next.Requests.Count);
        Assert.All(next.Requests, call => Assert.Equal(SkillSet.None, call.Skills));
    }

    [Fact]
    public async Task Assert_further_reviews_do_not_hold_back_the_fallback()
    {
        MockSessions next = await CallAfterAFailingModelAsync("4");

        Assert.Equal(4 * 4 * Cases, next.Requests.Count(call => call.Skills == SkillSet.None));
    }

    private async Task<MockSessions> CallAfterAFailingModelAsync(string repeats)
    {
        AddThreeMoreTickets();
        string[] call = ["--review-test", Haiku, "--builds", "local"];
        await _reviews.CallAsync(FindingFaults(), call);
        Judge(named: 4);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await _reviews.CallAsync(next, [.. call, "--repeats", repeats]);

        return next;
    }

    private static MockSessions FindingFaults()
    {
        int calls = 0;
        return new MockSessions(_ => Reply(string.Create(
            CultureInfo.InvariantCulture,
            $"Findings: Important, src/Toolshed/Fee.cs:4, fault {++calls}: it is wrong.\nVerdict: Not clean")));
    }

    private void AddThreeMoreTickets()
    {
        foreach (string name in new[] { "1-2-second", "1-3-third", "1-4-fourth" })
        {
            AddTicketWithPlantedChanges(name);
        }
    }

    private void AddTicketWithPlantedChanges(string name)
    {
        _reviews.Repository.AddTicket(name);
        _reviews.Repository.AddPlantedChanges(name);
    }

    private void Judge(int named)
    {
        MatchStore matches = new MatchStore(_reviews.ResultsFolder);
        IEnumerable<string> findings = _reviews.Store.ReadAll()
            .Where(review => review.Case != "clean")
            .SelectMany(JudgedReview.ListFindings);
        foreach ((string finding, int index) in findings.Select((finding, index) => (finding, index)))
        {
            matches.Save(new FindingMatch(
                Finding: finding,
                DefectLine: MockRepository.PlantedLine,
                JudgeModel: "judge",
                JudgeSession: "judge-session",
                IsMatch: index < named));
        }

        CheckCleanFindings();
    }

    private void CheckCleanFindings()
    {
        CheckStore checks = new CheckStore(_reviews.ResultsFolder);
        foreach (ReviewResult review in _reviews.Store.ReadAll().Where(review => review.Case == "clean"))
        {
            foreach (string finding in JudgedReview.ListFindings(review))
            {
                checks.Save(new FindingCheck(
                    Finding: finding,
                    CaseKey: review.Key.Ticket,
                    RulesHash: CodeChange.HashText(review.JudgedBy),
                    JudgeModel: "judge",
                    JudgeSession: "judge-session",
                    Validity: FindingValidity.Invented));
            }
        }
    }

    private async Task<ReviewTestResult> RunWithFallbackAsync(MockSessions sessions, string reviewer)
    {
        await _reviews.RunAsync(sessions, reviewer);
        return await _reviews.RunAsync(sessions, reviewer);
    }
}
