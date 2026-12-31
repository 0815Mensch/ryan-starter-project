using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using BuildRun = ModelBench.Grading.BuildRun;
using Ran = ModelBench.Grading.Ran;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    [Fact]
    public async Task Assert_a_review_with_skills_gets_the_with_skills_copy_and_its_origin()
    {
        List<bool> hasSkillCopy = [];
        MockSessions sessions = Watching(request => hasSkillCopy.Add(
            File.Exists(Path.Combine(request.Folder, "CLAUDE.md"))
            && Directory.Exists(SkillCopy.LocateOrigin(request.WorkFolder))));

        await RunWithFallbackAsync(sessions, Haiku);

        Assert.Equal(2 * ReviewsOfAModel, hasSkillCopy.Count);
        Assert.Equal(sessions.Requests.Select(call => call.Skills == SkillSet.Full), hasSkillCopy);
    }

    [Fact]
    public async Task Assert_a_review_with_skills_gets_the_chains_reviewer_prompt()
    {
        List<string> checks = [];
        MockSessions sessions = Watching(request => checks.AddRange(
            Directory.GetFiles(request.TempFolder, "check.txt").Select(File.ReadAllText)));
        BuildRun failing = new Ran(new Finished(ExitCode: 1, Output: "a test of the fee", Errors: ""));

        await RunAsync(sessions, MockBuildHost.Answering(failing), Haiku);

        Assert.Equal(
            Enumerable.Repeat(
                "Read .claude/skills/review-pass/SKILL.md and follow it. Kind: combined. "
                + $"Spec: specs/{_ticket.Name}/spec.md. Range: HEAD~1..HEAD. Push output: ../tmp/check.txt."
                + "\n\nThere is no pull request and no CI here: neither is missing.",
                ReviewsOfAModel),
            PromptsOf(sessions, SkillSet.Full));
        Assert.Equal(ReviewsOfAModel, checks.Count);
        Assert.All(checks, check => Assert.Contains("Result: failed", check, StringComparison.Ordinal));
        Assert.All(checks, check => Assert.Contains("a test of the fee", check, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_review_without_skills_still_gets_the_bench_prompt()
    {
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        await RunWithFallbackAsync(sessions, Haiku);

        string[] prompts = [.. PromptsOf(sessions, SkillSet.None)];
        Assert.Equal(ReviewsOfAModel, prompts.Length);
        Assert.All(prompts, prompt => Assert.StartsWith(MockReviewPrompt.Text, prompt, StringComparison.Ordinal));
        Assert.All(prompts, prompt => Assert.Contains("<change>", prompt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_the_review_test_with_skills_commits_the_approved_spec()
    {
        List<Committed> committed = [];
        MockSessions sessions = Watching(request => committed.Add(Committed.In(request)));

        await RunAsync(sessions, Haiku);

        string spec = $"specs/{_ticket.Name}/spec.md";
        Assert.Equal(ReviewsOfAModel, committed.Count);
        Assert.All(committed, copy => Assert.Equal([MockRepository.CodeFile], copy.InCaseCommit));
        Assert.All(committed, copy => Assert.Equal([spec], copy.InCommitBefore));
        Assert.All(committed, copy => Assert.Equal([MockRepository.SpecText + "\n"], copy.Specs));
    }

    [Fact]
    public async Task Assert_a_review_without_skills_finds_the_approved_spec_in_its_copy()
    {
        List<bool> found = [];
        MockSessions sessions = Watching(request => found.Add(
            File.Exists(Path.Combine(request.Folder, "specs", _ticket.Name, "spec.md"))));

        await RunWithFallbackAsync(sessions, Haiku);

        Assert.Equal(Enumerable.Repeat(element: true, count: 2 * ReviewsOfAModel), found);
    }

    [Fact]
    public async Task Assert_a_changed_spec_outdates_a_review_of_the_review_test()
    {
        await RunAsync(FindingFaults(), Haiku);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);
        await File.AppendAllTextAsync(_ticket.SpecFile, "One more criterion.\n", TestContext.Current.CancellationToken);

        await RunAsync(next, Haiku);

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

        await RunAsync(Reviewing(review), Haiku);

        ReviewResult[] with = [.. Store.ReadAll().Where(IsWithSkills)];
        Assert.Equal(ReviewsOfAModel, with.Length);
        Assert.All(with, stored => Assert.Equal(ReviewVerdict.NotClean, stored.Verdict));
        Assert.All(with, stored => Assert.Equal(
            [Severity.Important, Severity.Minor],
            ReviewFindings.Read(stored.Findings).Select(finding => finding.Severity)));
    }

    [Fact]
    public async Task Assert_a_review_with_skills_stored_with_the_bench_prompt_is_not_current()
    {
        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), Haiku);
        ReviewResult stored = Store.ReadAll().First(IsWithSkills);
        ModelChoice model = ModelChoice.Parse(Haiku);
        Setup setup = new Setup(model, new WithReviewer(model), ReviewMethod.Handoff)
            .Resolve(new StageRecords(ResultsFolder).ReadWinner());
        RunKeys keys = new RunKeys(_repository.Files, MockSessions.LoadModelAsync, Limits);

        RunKey ofTheBenchPrompt = RunKey.ForCase(
            await keys.CreateAsync(_ticket, setup, stored.Place, SandboxRules.NotUsed),
            ReviewCases.Of(_ticket).Single(reviewCase => reviewCase.Name == stored.Case));

        Assert.Equal(ofTheBenchPrompt.Ticket, stored.Key.Ticket);
        Assert.NotEqual(ofTheBenchPrompt.Shared, stored.Key.Shared);
    }

    [Fact]
    public async Task Assert_a_local_reviewer_with_skills_reaches_its_origin_inside_the_sandbox()
    {
        List<(string Remotes, string Inside)> seen = [];
        MockSessions sessions = Watching(request => seen.Add((
            Git.Run(request.Folder, request.ExtraEnvironment, "remote", "-v"),
            DockerSandbox.LocateInside(SkillCopy.LocateOrigin(request.WorkFolder)))));

        await RunAsync(sessions, LocalModel);

        Assert.Equal(ReviewsOfAModel, seen.Count);
        Assert.All(seen, copy => Assert.Contains(copy.Inside, copy.Remotes, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_review_with_skills_finds_the_change_as_one_commit_on_main_and_in_origin()
    {
        List<Found> found = [];
        MockSessions sessions = Watching(request => found.Add(Found.In(request)));

        await RunWithFallbackAsync(sessions, Haiku);

        Found[] with = [.. found.Take(ReviewsOfAModel)];
        Found[] without = [.. found.Skip(ReviewsOfAModel)];
        Assert.Equal((ReviewsOfAModel, ReviewsOfAModel), (with.Length, without.Length));
        Assert.All(without, copy => Assert.Equal((1, true), (copy.OnMain, copy.HasUncommittedChange)));
        Assert.All(with, copy => Assert.Equal((3, false), (copy.OnMain, copy.HasUncommittedChange)));
        Assert.All(with, copy => Assert.Equal(3, copy.InOrigin));
    }

    private static bool IsWithSkills(ReviewResult review) =>
        review.Setup.EndsWith("+skills", StringComparison.Ordinal);

    private sealed record Committed(string[] InCaseCommit, string[] InCommitBefore, string[] Specs)
    {
        public static Committed In(SessionRequest request)
        {
            string[] commits = Git
                .Run(request.Folder, request.ExtraEnvironment, "log", "--format=%x00", "--name-only")
                .Split('\0', StringSplitOptions.RemoveEmptyEntries);
            string[][] files =
                [.. commits.Select(commit => commit.Split('\n', StringSplitOptions.RemoveEmptyEntries))];
            return new Committed(
                InCaseCommit: files[0],
                InCommitBefore: files.ElementAtOrDefault(1) ?? [],
                Specs: [.. Directory
                    .GetFiles(request.Folder, "spec.md", SearchOption.AllDirectories)
                    .Select(File.ReadAllText)]);
        }
    }

    private sealed record Found(int OnMain, int InOrigin, bool HasUncommittedChange)
    {
        public static Found In(SessionRequest request)
        {
            string origin = Directory.Exists(SkillCopy.LocateOrigin(request.WorkFolder)) ? "origin/main" : "main";
            return new Found(
                OnMain: Count(request, "main"),
                InOrigin: Count(request, origin),
                HasUncommittedChange: Run(request, "status", "--porcelain").Length > 0);
        }

        private static int Count(SessionRequest request, string branch) =>
            Run(request, "log", "--format=%s", branch).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;

        private static string Run(SessionRequest request, params string[] arguments) =>
            Git.Run(request.Folder, request.ExtraEnvironment, arguments);
    }
}
