using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecReviewTests : IDisposable
{
    private const string Planted = "planted-1";

    private const string LocalModel = "gpt-oss:20b";

    private readonly MockReviewTest _reviews = new MockReviewTest();

    public SpecReviewTests() => MockPlantedSpecs.Write(_reviews.Ticket);

    private string SpecPath => $"specs/{_reviews.Ticket.Name}/spec.md";

    private string TicketPath => $"specs/{_reviews.Ticket.Name}/ticket.md";

    public void Dispose() => _reviews.Dispose();

    [Fact]
    public async Task Assert_the_reviewer_gets_the_chains_spec_review_prompt_and_the_ticket()
    {
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        await ReviewAsync(sessions);

        SessionRequest call = Assert.Single(sessions.Requests);
        Assert.StartsWith(
            $"Read .claude/skills/review-pass/SKILL.md and follow it. Kind: spec. Spec: {SpecPath}."
            + "\n\nThere is no pull request and no CI here: neither is missing."
            + $"\n\nThe spec was written from the ticket in {TicketPath}.\n",
            call.Prompt,
            StringComparison.Ordinal);
        Assert.Equal(Role.Reviewer, call.Role);
        Assert.Equal(SkillSet.WithoutSubagents, call.Skills);
    }

    [Fact]
    public async Task Assert_the_reviewer_is_told_that_design_slices_and_plan_are_left_out()
    {
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        await ReviewAsync(sessions);

        Assert.EndsWith(
            "\n\nThe spec leaves out Design, Slices and Plan on purpose.",
            Assert.Single(sessions.Requests).Prompt,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_copy_holds_the_ticket_and_the_cases_spec_committed()
    {
        List<SeenCopy> seen = [];
        MockSessions sessions = MockReviewTest.Watching(request => seen.Add(ReadCopy(request)));

        await ReviewAsync(sessions);

        SeenCopy copy = Assert.Single(seen);
        Assert.Equal($"A\t{SpecPath}\nA\t{TicketPath}\n", copy.LastCommit);
        Assert.Empty(copy.Uncommitted);
        Assert.Equal($"{MockRepository.SpecText}, planted 1\n", copy.Spec);
        Assert.Equal($"{MockRepository.TicketTitle}\n", copy.Ticket);
        Assert.Contains(copy.Head.Trim(), copy.OriginBranches, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_nothing_is_built_and_no_check_is_run()
    {
        List<ProcessRequest> builds = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            builds.Add(command);
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });
        TestFile.Write(Path.Combine(_reviews.Files.Root, ".githooks/pre-push"), "#!/bin/sh\nexit 1\n");
        List<string> checks = [];
        MockSessions sessions = MockReviewTest.Watching(
            request => checks.AddRange(Directory.GetFiles(request.TempFolder, "check.txt")));

        await ReviewAsync(sessions, host: host);

        Assert.Single(sessions.Requests);
        Assert.Empty(builds);
        Assert.Empty(checks);
    }

    [Fact]
    public async Task Assert_a_local_reviewer_reaches_the_origin_inside_the_sandbox()
    {
        List<(string Remotes, string Inside)> seen = [];
        MockSessions sessions = MockReviewTest.Watching(request => seen.Add((
            Git.Run(request.Folder, request.ExtraEnvironment, "remote", "-v"),
            DockerSandbox.LocateInside(SkillCopy.LocateOrigin(request.WorkFolder)))));

        await ReviewAsync(sessions, model: LocalModel);

        (string remotes, string inside) = Assert.Single(seen);
        Assert.Contains(inside, remotes, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Findings: none\nVerdict: Not clean", ReviewVerdict.NotClean)]
    [InlineData("Findings: none\nVerdict: Not clean\nI hope this helps.", ReviewVerdict.NotClean)]
    [InlineData("Findings: none\nVerdict: Clean\nI hope this helps.", ReviewVerdict.Clean)]
    public async Task Assert_the_verdict_of_the_answer_is_read(string answer, ReviewVerdict verdict)
    {
        ReviewOutcome outcome = await ReviewAsync(Reviewing(answer));

        Assert.Equal(new Reviewed(Rounds: 1, verdict), outcome);
    }

    [Fact]
    public async Task Assert_a_review_that_reaches_a_cap_ends_without_a_verdict()
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("turn-cap.jsonl"));

        ReviewOutcome outcome = await ReviewAsync(sessions);

        Ended ended = Assert.IsType<Ended>(outcome);
        Assert.Equal(ReviewVerdict.None, ended.Verdict);
        Assert.Equal(new ModelFailed(FailReason.TurnCap), ended.Why);
    }

    [Fact]
    public async Task Assert_a_changed_case_gives_a_new_key()
    {
        RunKey before = await CreateKeyAsync();
        string diff = Path.Combine(_reviews.Ticket.Folder, "spec-planted-1.diff");
        string changes = await File.ReadAllTextAsync(diff, TestContext.Current.CancellationToken);
        TestFile.Write(diff, changes.Replace("planted 1", "planted anew", StringComparison.Ordinal));

        RunKey after = await CreateKeyAsync();

        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task Assert_a_changed_approved_spec_gives_a_new_key()
    {
        RunKey before = await CreateKeyAsync();
        await File.AppendAllTextAsync(
            _reviews.Ticket.SpecFile,
            "One more criterion.\n",
            TestContext.Current.CancellationToken);

        RunKey after = await CreateKeyAsync();

        Assert.NotEqual(before, after);
    }

    [Theory]
    [InlineData(BuildPlace.Local, "spec-reviews-local")]
    [InlineData(BuildPlace.Sandbox, "spec-reviews")]
    [InlineData(BuildPlace.Bubblewrap, "spec-reviews-bwrap")]
    public void Assert_spec_reviews_are_kept_apart_from_the_reviews_of_changes(BuildPlace place, string folder)
    {
        ReviewStore specs = ReviewStore.OfSpecReviews(_reviews.ResultsFolder);

        specs.Save(CreateResult(place));

        string file = Path.Combine(
            _reviews.ResultsFolder, folder, _reviews.Ticket.Name, Planted, "haiku@low+skills", "1", "result.json");
        Assert.True(File.Exists(file));
        string name = ReviewStore.Name(Assert.Single(specs.ReadAll()));
        Assert.StartsWith($"{folder}/", name, StringComparison.Ordinal);
        Assert.Empty(_reviews.Store.ReadAll());
    }

    private static MockSessions Reviewing(string review) =>
        new MockSessions(_ => MockReviewTest.Reply(review));

    private static Setup CreateSetup(string model)
    {
        ModelChoice reviewer = ModelChoice.Parse(model);
        return new Setup(reviewer, new WithReviewer(reviewer), ReviewMethod.Handoff);
    }

    private static SeenCopy ReadCopy(SessionRequest request)
    {
        string Run(params string[] arguments) =>
            Git.Run(request.Folder, request.ExtraEnvironment, arguments);
        string specs = Path.Combine(request.Folder, "specs", MockRepository.TicketName);
        return new SeenCopy(
            LastCommit: Run("diff", "--name-status", "HEAD~1", "HEAD"),
            Uncommitted: Run("status", "--porcelain"),
            Head: Run("rev-parse", "HEAD"),
            OriginBranches: Run("ls-remote", "--heads", "origin"),
            Spec: File.ReadAllText(Path.Combine(specs, "spec.md")),
            Ticket: File.ReadAllText(Path.Combine(specs, "ticket.md")));
    }

    private ReviewCase FindCase() =>
        SpecReviewCases.Of(_reviews.Ticket).Single(reviewCase => reviewCase.Name == Planted);

    private async Task<ReviewOutcome> ReviewAsync(
        MockSessions sessions,
        string model = MockReviewTest.Haiku,
        IBuildHost? host = null)
    {
        RunOptions options = new RunOptions(
            new ResultStore(_reviews.ResultsFolder),
            MockReviewTest.ReviewLimits,
            host ?? MockBuildHost.Passing);
        RoleSessions roles = new RoleSessions(sessions, MockSessions.LoadModelAsync, options);
        using RunRecord record = new RunRecord(Path.Combine(_reviews.ResultsFolder, "run"));
        return await new SpecReview(_reviews.Files, roles)
            .RunAsync(_reviews.Ticket, FindCase(), CreateSetup(model), record);
    }

    private async Task<RunKey> CreateKeyAsync()
    {
        RunKeys keys = new RunKeys(_reviews.Files, MockSessions.LoadModelAsync, MockReviewTest.ReviewLimits);
        RunKey setupKey = await keys.CreateAsync(
            _reviews.Ticket,
            CreateSetup(MockReviewTest.Haiku),
            BuildPlace.Local,
            SandboxRules.NotUsed);
        return SpecReview.CreateKey(setupKey, FindCase());
    }

    private ReviewResult CreateResult(BuildPlace place) => new ReviewResult(
        Ticket: _reviews.Ticket.Name,
        Case: Planted,
        Setup: "haiku@low+skills",
        Repeat: 1,
        Key: new RunKey(Ticket: "ticket", Shared: "shared"),
        Verdict: ReviewVerdict.Clean,
        Findings: "",
        Reason: FailReason.None,
        Usage: [],
        ServerRequests: 0,
        Versions: [],
        Place: place);

    private sealed record SeenCopy(
        string LastCommit,
        string Uncommitted,
        string Head,
        string OriginBranches,
        string Spec,
        string Ticket);
}
