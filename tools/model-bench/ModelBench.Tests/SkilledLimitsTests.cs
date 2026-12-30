using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledLimitsTests : IDisposable
{
    private const string Skilled = "haiku@low+skills-continuous";

    private const int OwnRequests = 3;

    private const string Result =
        """{"type":"result","terminal_reason":"completed","is_error":false,"num_turns":3}""";

    private static readonly string Compaction =
        FormatSynthetic("This session is being continued from a previous conversation that ran out of context.");

    private static readonly Limits OneTurn = MockReviewedRun.UsualLimits with { Turns = 1 };

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-limits");

    public void Dispose() => _work.Dispose();

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_the_turn_cap_with_skills_counts_the_subagents_and_is_6_times_the_sessions()
    {
        SessionRequest request = await AskAsync(OneTurn);

        SessionRun atCap = await RunMockClaudeAsync(request, AnswerWithSubagents(3), pauseSeconds: 0);
        SessionRun pastCap = await RunMockClaudeAsync(request, AnswerWithSubagents(4), pauseSeconds: 60);

        Assert.Equal(6, request.TurnsLeft);
        Assert.IsType<Completed>(atCap.Outcome);
        Assert.Equal(6, atCap.Turns);
        Assert.Equal(new ModelFailed(FailReason.TurnCap), pastCap.Outcome);
        Assert.Null(pastCap.Transcript.ResultEvent);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_compaction_counts_as_a_request_and_a_loaded_skill_does_not()
    {
        SessionRequest request = await AskAsync(OneTurn);
        string[] lines = [.. AnswerWithSubagents(2), FormatSynthetic("Base directory for this skill"), Compaction];

        SessionRun atCap = await RunMockClaudeAsync(request, lines, pauseSeconds: 0);
        SessionRun pastCap = await RunMockClaudeAsync(request, [.. lines, Compaction], pauseSeconds: 60);

        Assert.IsType<Completed>(atCap.Outcome);
        Assert.Equal(6, atCap.Turns);
        Assert.Equal(new ModelFailed(FailReason.TurnCap), pastCap.Outcome);
    }

    [Fact]
    public async Task Assert_the_time_cap_with_skills_is_4_times_the_sessions()
    {
        SessionRequest request = await AskAsync(MockReviewedRun.UsualLimits);

        Assert.Equal(TimeSpan.FromMinutes(4 * MockReviewedRun.UsualLimits.SessionMinutes), request.TimeLeft);
    }

    [Fact]
    public async Task Assert_the_caps_with_skills_hold_for_all_sessions_of_a_run_together()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault, MockReviewedRun.FindsNothing)
        {
            Setup = Skilled,
            ReviewerAfterSkills = new WithReviewer(ModelChoice.Parse("sonnet")),
            Limits = MockReviewedRun.UsualLimits with { Turns = 2 },
        };

        await run.RunToResultAsync();

        Assert.Equal([12, 9, 6, 3], run.Sessions.Requests.Select(call => call.TurnsLeft));
        Assert.Equal(4, run.Sessions.Requests.Select(call => call.TimeLeft).Distinct().Count());
    }

    private static async Task<SessionRequest> AskAsync(Limits limits)
    {
        using MockReviewedRun run = new MockReviewedRun { Setup = Skilled, Limits = limits };
        await run.RunToResultAsync();
        return Assert.Single(run.Sessions.Requests);
    }

    [UnsupportedOSPlatform("windows")]
    private Task<SessionRun> RunMockClaudeAsync(SessionRequest request, string[] lines, int pauseSeconds)
    {
        string output = Path.Combine(_work.Path, "output.jsonl");
        string init = MockLaunch.FormatInit(MockLaunch.Expect(LaunchMode.Continuous));
        File.WriteAllLines(output, [init, .. lines]);
        Dictionary<string, string> environment =
            MockClaude.Write(_work.Path, $"cat '{output}'; sleep {pauseSeconds}; echo '{Result}'");
        return new ClaudeSessions(environment).RunAsync(request with { Folder = _work.Path });
    }

    private static string[] AnswerWithSubagents(int requests) =>
    [
        .. Enumerable.Range(1, OwnRequests).Select(number => FormatAnswer($"own-{number}", startedBy: "null")),
        .. Enumerable.Range(1, requests)
            .Select(number => FormatAnswer($"subagent-{number}", startedBy: "\"call\"")),
    ];

    private static string FormatSynthetic(string text) =>
        $$$"""
        {"type":"user","isSynthetic":true,"message":{"content":[{"type":"text","text":"{{{text}}}"}]}}
        """;

    private static string FormatAnswer(string id, string startedBy) =>
        $$$"""
        {"type":"assistant","parent_tool_use_id":{{{startedBy}}},"message":{"id":"{{{id}}}","model":"claude-haiku-5-5"}}
        """;
}
