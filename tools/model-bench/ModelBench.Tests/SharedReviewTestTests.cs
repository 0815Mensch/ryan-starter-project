using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed class SharedReviewTestTests(SharedReviewTest shared) : IClassFixture<SharedReviewTest>
{
    private static readonly int Models = SharedReviewTest.Reviewers.Length;

    private static readonly int ReviewsOfACall = Models * ReviewsOfAModel;

    [Fact]
    public void Assert_the_reviewer_sees_neither_hidden_tests_nor_the_defect_line()
    {
        string[] texts = [.. shared.Seen.SelectMany(seen => seen.Files.Prepend(seen.Request.Prompt))];

        Assert.NotEmpty(texts);
        Assert.DoesNotContain(texts, text => text.Contains(MockRepository.HiddenFile, StringComparison.Ordinal));
        Assert.DoesNotContain(texts, text => text.Contains(MockRepository.PlantedLine, StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_a_claude_reviewer_may_build_and_test() => Assert.Equal(
        Enumerable.Repeat(element: true, ReviewsOfACall),
        shared.WithSkills.Seen.Select(seen => seen.CanBuild));

    [Fact]
    public void Assert_committing_a_case_pushes_nothing_and_starts_no_build()
    {
        Assert.False(shared.HasPushed);
        Assert.Equal(Cases, shared.WithSkills.Builds);
    }

    [Fact]
    public void Assert_identical_files_are_checked_once_for_all_repeats_and_models()
    {
        string[] results = [.. shared.WithSkills.Seen.Select(seen => seen.CheckResult)];

        Assert.Equal(Cases, shared.WithSkills.Builds);
        Assert.Equal(ReviewsOfACall, results.Length);
        Assert.Equal(Cases, results.Distinct().Count());
        Assert.All(
            results.GroupBy(result => result),
            sameResult => Assert.Equal(Models * RepeatsOfAReview, sameResult.Count()));
    }

    [Fact]
    public void Assert_a_review_with_skills_gets_the_with_skills_copy_and_its_origin()
    {
        Assert.Equal(2 * ReviewsOfACall, shared.Seen.Count());
        Assert.Equal(
            shared.Seen.Select(seen => seen.Request.Skills == SkillSet.WithoutSubagents),
            shared.Seen.Select(seen => seen.HasSkillCopy));
    }

    [Fact]
    public void Assert_a_review_without_skills_still_gets_the_bench_prompt()
    {
        string[] prompts = [.. shared.WithoutSkills.Seen.Select(seen => seen.Request.Prompt)];

        Assert.Equal(ReviewsOfACall, prompts.Length);
        Assert.All(prompts, prompt => Assert.StartsWith(MockReviewPrompt.Text, prompt, StringComparison.Ordinal));
        Assert.All(prompts, prompt => Assert.Contains("<change>", prompt, StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_the_review_test_with_skills_commits_the_finalized_spec()
    {
        Ticket ticket = shared.Reviews.Ticket;

        Assert.Equal(ReviewsOfACall, shared.WithSkills.Seen.Count);
        Assert.All(shared.WithSkills.Seen, seen =>
        {
            Assert.Equal([MockRepository.CodeFile], seen.FilesOfCommits[0]);
            Assert.Equal([$"specs/{ticket.Name}/spec.md"], seen.FilesOfCommits[1]);
            Assert.Equal([MockRepository.FinalSpecText], seen.Specs);
        });
    }

    [Fact]
    public void Assert_a_review_without_skills_finds_the_finalized_spec_in_its_copy()
    {
        string name = shared.Reviews.Ticket.Name;

        Assert.Equal(ReviewsOfACall, shared.WithoutSkills.Seen.Count);
        Assert.All(shared.WithoutSkills.Seen, seen => Assert.Contains(
            Path.Combine(seen.Request.Folder, "specs", name, "spec.md") + "\n" + MockRepository.FinalSpecText,
            seen.Files));
    }

    [Fact]
    public void Assert_a_review_with_skills_finds_the_change_as_one_commit_on_main_and_in_origin()
    {
        Assert.Equal(
            (ReviewsOfACall, ReviewsOfACall),
            (shared.WithSkills.Seen.Count, shared.WithoutSkills.Seen.Count));
        Assert.All(
            shared.WithoutSkills.Seen,
            seen => Assert.Equal((1, true), (seen.FilesOfCommits.Length, seen.HasUncommittedChange)));
        Assert.All(
            shared.WithSkills.Seen,
            seen => Assert.Equal(
                (3, 3, false),
                (seen.FilesOfCommits.Length, seen.CommitsInOrigin, seen.HasUncommittedChange)));
    }

    [Fact]
    public async Task Assert_a_review_with_skills_stored_with_the_bench_prompt_is_not_current()
    {
        MockReviewTest reviews = shared.Reviews;
        ModelChoice model = ModelChoice.Parse(Haiku);
        Setup setup = new Setup(model, new WithReviewer(model), ReviewMethod.Handoff)
            .Resolve(new StageRecords(reviews.ResultsFolder).ReadWinner());
        ReviewResult stored = reviews.Store.ReadAll()
            .First(review => review.Setup == (setup with { Reviewer = new NoReviewer() }).FolderName);
        RunKeys keys = new RunKeys(reviews.Files, MockSessions.LoadModelAsync, ReviewLimits);

        RunKey ofTheBenchPrompt = RunKey.ForCase(
            await keys.CreateAsync(reviews.Ticket, setup, stored.Place, SandboxRules.NotUsed),
            ReviewCases.Of(reviews.Ticket).Single(reviewCase => reviewCase.Name == stored.Case));

        Assert.Equal(ofTheBenchPrompt.Ticket, stored.Key.Ticket);
        Assert.NotEqual(ofTheBenchPrompt.Shared, stored.Key.Shared);
    }
}
