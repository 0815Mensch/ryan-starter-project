using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledLimitsTests : IDisposable
{
    private const string Skilled = "haiku@low+skills";

    private const int OwnRequests = 3;

    private const string Result =
        """{"type":"result","terminal_reason":"completed","is_error":false,"num_turns":3}""";

    private static readonly Limits OneTurn = MockReviewedRun.UsualLimits with { Turns = 1 };

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-limits");

    public void Dispose() => _work.Dispose();

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_the_turn_cap_with_skills_counts_the_subagents_and_is_6_times_the_sessions()
    {
        SessionRequest request = await AskAsync(OneTurn);

        SessionRun atCap = await RunMockClaudeAsync(request, subagentRequests: 3);
        SessionRun pastCap = await RunMockClaudeAsync(request, subagentRequests: 4);

        Assert.Equal(6, request.TurnsLeft);
        Assert.IsType<Completed>(atCap.Outcome);
        Assert.Equal(6, atCap.Turns);
        Assert.Equal(new ModelFailed(FailReason.TurnCap), pastCap.Outcome);
        Assert.Null(pastCap.Transcript.ResultEvent);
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
    private Task<SessionRun> RunMockClaudeAsync(SessionRequest request, int subagentRequests)
    {
        string[] answers =
        [
            .. Enumerable.Range(1, OwnRequests).Select(number => FormatAnswer($"own-{number}", startedBy: "null")),
            .. Enumerable.Range(1, subagentRequests)
                .Select(number => FormatAnswer($"subagent-{number}", startedBy: "\"call\"")),
        ];
        string output = Path.Combine(_work.Path, "output.jsonl");
        File.WriteAllLines(output, answers);
        Dictionary<string, string> environment =
            MockClaude.Write(_work.Path, $"cat '{output}'; sleep 1; echo '{Result}'");
        return new ClaudeSessions(environment).RunAsync(request with { Folder = _work.Path });
    }

    private static string FormatAnswer(string id, string startedBy) =>
        $$$"""
        {"type":"assistant","parent_tool_use_id":{{{startedBy}}},"message":{"id":"{{{id}}}","model":"claude-haiku-5-5"}}
        """;
}
