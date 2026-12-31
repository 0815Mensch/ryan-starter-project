using System.Globalization;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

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
        await RunAsync(FindingFaults(), LocalModel);
        Judge(named: 4);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        ReviewTestResult result = await RunAsync(next, LocalModel);

        Assert.Equal(ReviewsOverFourTickets, next.Requests.Count);
        Assert.All(next.Requests, call => Assert.Equal(SkillSet.None, call.Skills));
        Assert.All(next.Requests, call => Assert.Equal(Wrapper.Pi, call.Wrapper));
        Assert.All(
            next.Requests,
            call => Assert.StartsWith(MockReviewPrompt.Text, call.Prompt, StringComparison.Ordinal));
        Assert.Equal(2 * ReviewsOverFourTickets, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
    }

    [Fact]
    public async Task Assert_a_model_with_5_of_24_named_is_not()
    {
        AddThreeMoreTickets();
        await RunAsync(FindingFaults(), Haiku);
        Judge(named: 5);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await RunAsync(next, Haiku);

        Assert.Empty(next.Requests);
        Assert.DoesNotContain("Fails nearly everything", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_model_with_a_review_not_yet_judged_is_named_as_waiting_for_the_judge()
    {
        await RunAsync(FindingFaults(), Haiku);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await RunAsync(next, Haiku);

        Assert.Empty(next.Requests);
        Assert.Contains(
            "Waiting for --judge, then --review-test again: haiku@low",
            _output.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_model_that_answers_clean_everywhere_is_due_in_the_next_call()
    {
        MockSessions first = Reviewing(MockReviewedRun.FindsNothing);
        await RunAsync(first, Haiku);
        string afterFirst = _output.ToString();
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        await RunAsync(next, Haiku);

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

        ReviewTestResult result = await RunAsync(third, Haiku);

        Assert.Empty(third.Requests);
        Assert.Equal(2 * ReviewsOfAModel, Assert.IsType<ReviewTestResult.Done>(result).Results.Count);
    }

    [Fact]
    public async Task Assert_a_report_with_no_fallback_names_no_reviews_without_skills_as_not_run()
    {
        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);

        string report = Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

        Assert.DoesNotContain("skills not run", report, StringComparison.Ordinal);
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
            _repository.AddTicket(name);
            _repository.AddPlantedChanges(name);
        }
    }

    private void Judge(int named)
    {
        MatchStore matches = new MatchStore(ResultsFolder);
        IEnumerable<string> findings = Store.ReadAll()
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
    }

    private async Task<ReviewTestResult> RunWithFallbackAsync(MockSessions sessions, string reviewer)
    {
        await RunAsync(sessions, reviewer);
        return await RunAsync(sessions, reviewer);
    }
}
