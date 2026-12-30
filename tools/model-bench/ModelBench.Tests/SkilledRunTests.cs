using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledRunTests
{
    private const string Alone = "haiku@low+skills";

    private const string FeeQuestion = "BLOCKED which fee?";

    private static readonly ReviewerChoice Sonnet = new WithReviewer(ModelChoice.Parse("sonnet@high"));

    [Fact]
    public async Task Assert_a_skilled_run_gives_the_brief_the_skills_and_a_passing_grade()
    {
        ShellScope? scope = null;
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Setup = Alone,
            ReviewerAfterSkills = Sonnet,
            FirstReply = "READY",
            Write = request => scope = GuardScope.Read(request),
        };

        RunResult result = await run.RunToResultAsync();

        Assert.True(result.IsPassed);
        Assert.False(result.HasTouchedRules);
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(SkillSet.Full, scope?.Skills);
        Assert.All(run.Sessions.Requests, request => Assert.Equal(SkillSet.Full, request.Skills));
        Assert.Contains(MockSkills.Criteria, run.WriterCalls.Single().Prompt, StringComparison.Ordinal);
        Assert.StartsWith(MockReviewPrompt.Text, run.ReviewerCalls.Single().Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_blocked_reply_is_stored_not_answered_and_graded_by_hidden_tests()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Setup = Alone,
            ReviewerAfterSkills = Sonnet,
            FirstReply = FeeQuestion,
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Single(run.Sessions.Requests);
        Assert.Equal(new Blocked("which fee?"), result.Reply);
        Assert.True(result.IsPassed);
        Assert.Equal(0, result.ReviewRounds);
        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? stored));
        Assert.Equal(result.Reply, stored.Reply);
    }

    [Fact]
    public async Task Assert_a_skilled_fix_round_ends_with_the_reply_line()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing)
        {
            Setup = Alone,
            ReviewerAfterSkills = Sonnet,
            FirstReply = "Done.",
            Fix = FinishFix("READY"),
        };

        RunResult result = await run.RunToResultAsync();

        SessionRequest fix = run.WriterCalls.Last();
        Assert.Equal(run.WriterCalls.First().Prompt.Split('\n')[^1], fix.Prompt.Split('\n')[^1]);
        Assert.StartsWith("Your last message is", fix.Prompt.Split('\n')[^1], StringComparison.Ordinal);
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(2, result.ReviewRounds);
    }

    [Fact]
    public async Task Assert_a_blocked_fix_ends_the_rounds()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing)
        {
            Setup = Alone,
            ReviewerAfterSkills = Sonnet,
            FirstReply = "READY",
            Fix = FinishFix(FeeQuestion),
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Single(run.ReviewerCalls);
        Assert.Equal(new Blocked("which fee?"), result.Reply);
        Assert.Equal(nameof(ReviewVerdict.NotClean), result.ReviewVerdict);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_skilled_writer_at_a_limit_has_no_readable_reply()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Setup = Alone,
            ReviewerAfterSkills = Sonnet,
            FirstReply = "READY",
            Limits = MockReviewedRun.UsualLimits with { Turns = 1 },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.Equal(new Unreadable(), result.Reply);
    }

    [Fact]
    public async Task Assert_no_bench_review_follows_a_writer_with_skills()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Setup = "haiku@low/sonnet@high+skills",
            FirstReply = "READY",
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(Role.Writer, Assert.Single(run.Sessions.Requests).Role);
        Assert.Equal(0, result.ReviewRounds);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task Assert_a_run_without_skills_stores_no_reply()
    {
        using MockReviewedRun run = new MockReviewedRun { Setup = "haiku@low", FirstReply = FeeQuestion };

        RunResult result = await run.RunToResultAsync();

        Assert.Null(result.Reply);
        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? stored));
        Assert.Null(stored.Reply);
    }

    [Fact]
    public async Task Assert_an_outside_path_of_a_subagent_is_flagged()
    {
        using MockReviewedRun run = new MockReviewedRun
        {
            Setup = Alone,
            FirstReply = "READY",
            Write = LogSubagentCall,
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(["Read: /etc/x"], result.Flags);
        Assert.Equal(FailReason.OutsidePath, result.Reason);
        Assert.DoesNotContain("/etc/x", run.ReadRunFile("transcript-1.jsonl"), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_subagent_tokens_count_to_the_role_that_started_them()
    {
        const string session = """
            {"type":"system","subtype":"init","session_id":"s","model":"claude-haiku"}
            {"type":"result","num_turns":2,"modelUsage":{"claude-haiku":{},"claude-sonnet":{"outputTokens":9}}}
            """;
        SessionTotals totals = new SessionTotals();

        totals.Add(Role.Reviewer, Transcript.Read(session));

        Assert.All(totals.Usage, usage => Assert.Equal(Role.Reviewer, usage.Role));
        Assert.Equal(9, totals.Usage.Single(usage => usage.Model == "claude-sonnet").Tokens.Output);
        Assert.Equal(2, totals.Turns);
    }

    private static Func<string, ProcessOutcome> FinishFix(string reply) =>
        model => MockReviewedRun.Finish(session: MockReviewedRun.WriterSession, model: model, reply: reply);

    private static void LogSubagentCall(SessionRequest request)
    {
        ToolCall call = Assert.Single(
            Transcript.Read(GuardedCalls.FormatFileCall("toolu_subagent", "Read", "/etc/x")).ToolCalls);
        GuardLog.AppendCall(
            Path.Combine(request.SettingsFile, "..", GuardHook.LogFileName),
            new GuardedCall(call, SessionOutputFolder: "", OutsidePaths: ["Read: /etc/x"]));
    }
}
