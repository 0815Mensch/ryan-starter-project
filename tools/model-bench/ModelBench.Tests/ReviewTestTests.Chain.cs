using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;
using BuildRun = ModelBench.Grading.BuildRun;
using Ran = ModelBench.Grading.Ran;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    [Fact]
    public async Task Assert_a_review_with_skills_gets_the_chains_reviewer_prompt()
    {
        List<string> checks = [];
        MockSessions sessions = Watching(request => checks.AddRange(
            Directory.GetFiles(request.TempFolder, "check.txt").Select(File.ReadAllText)));
        BuildRun failing = new Ran(new Finished(ExitCode: 1, Output: "a test of the fee", Errors: ""));

        await _reviews.RunAsync(sessions, MockBuildHost.Answering(failing), Haiku);

        Assert.Equal(
            Enumerable.Repeat(
                "Read .claude/skills/review-pass/SKILL.md and follow it. Kind: combined. "
                + $"Spec: specs/{_reviews.Ticket.Name}/spec.md. Range: HEAD~1..HEAD. Push output: ../tmp/check.txt."
                + "\n\nThe spec is approved."
                + "\n\nThere is no pull request and no CI here: neither is missing.",
                ReviewsOfAModel),
            PromptsOf(sessions, SkillSet.WithoutSubagents));
        Assert.Equal(ReviewsOfAModel, checks.Count);
        Assert.All(checks, check => Assert.Contains("Result: failed", check, StringComparison.Ordinal));
        Assert.All(checks, check => Assert.Contains("a test of the fee", check, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_changed_spec_outdates_a_review_of_the_review_test()
    {
        await _reviews.RunAsync(FindingFaults(), Haiku);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);
        await File.AppendAllTextAsync(
            _reviews.Ticket.SpecFile,
            "One more criterion.\n",
            TestContext.Current.CancellationToken);

        await _reviews.RunAsync(next, Haiku);

        Assert.Equal(ReviewsOfAModel, next.Requests.Count);
    }

    [Fact]
    public async Task Assert_findings_and_verdict_in_the_form_of_review_pass_are_read()
    {
        const string review =
            """
            Findings: Important, src/Toolshed/Fee.cs:4, the fee is wrong: members pay too much; use 50.
            Minor, src/Toolshed/Fee.cs:4, the name is vague: it hides the unit; call it FeeCents.
            Branches and loops: none
            Set aside: none
            Not checked: none
            Verdict: Not clean
            """;

        await _reviews.RunAsync(Reviewing(review), Haiku);

        ReviewResult[] with = [.. _reviews.Store.ReadAll().Where(IsWithSkills)];
        Assert.Equal(ReviewsOfAModel, with.Length);
        Assert.All(with, stored => Assert.Equal(ReviewVerdict.NotClean, stored.Verdict));
        Assert.All(with, stored => Assert.Equal(
            [Severity.Important, Severity.Minor],
            ReviewFindings.Read(stored.Findings).Select(finding => finding.Severity)));
    }

    [Fact]
    public async Task Assert_a_local_reviewer_with_skills_reaches_its_origin_inside_the_sandbox()
    {
        List<(string Remotes, string Inside)> seen = [];
        MockSessions sessions = Watching(request => seen.Add((
            Git.Run(request.Folder, request.ExtraEnvironment, "remote", "-v"),
            DockerSandbox.LocateInside(SkillCopy.LocateOrigin(request.WorkFolder)))));

        await _reviews.RunAsync(sessions, LocalModel);

        Assert.Equal(ReviewsOfAModel, seen.Count);
        Assert.All(seen, copy => Assert.Contains(copy.Inside, copy.Remotes, StringComparison.Ordinal));
    }
}
