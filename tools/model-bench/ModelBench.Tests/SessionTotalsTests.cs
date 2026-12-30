using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class SessionTotalsTests
{
    private const string FirstSession = "first-session";

    private const string SecondSession = "second-session";

    private readonly SessionTotals _totals = new SessionTotals();

    [Fact]
    public void Assert_a_recorded_session_is_counted_as_claude_code_did()
    {
        _totals.Add(Role.Writer, ReadFixture("session.jsonl"));

        TokenCount tokens = new TokenCount(
            Input: 4,
            Output: 192,
            CacheWrite: 1150,
            CacheRead: 15119,
            CostUsd: 0.00047759000000000007m,
            IsCostComplete: true);
        Assert.Equal([new RoleUsage(Role.Writer, "claude-haiku-5-5", tokens)], _totals.Usage);
        Assert.Equal(3, _totals.Turns);
    }

    [Fact]
    public void Assert_a_resumed_session_counts_once()
    {
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 4));
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 6));

        Assert.Equal(CreateTokens(6), ReadOnlyTokens());
    }

    [Fact]
    public void Assert_a_zero_result_keeps_earlier_tokens()
    {
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 6));
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 0));

        Assert.Equal(CreateTokens(6), ReadOnlyTokens());
    }

    [Fact]
    public void Assert_two_sessions_of_a_role_are_added()
    {
        _totals.Add(Role.Reviewer, CreateCall(FirstSession, runningTotal: 4));
        _totals.Add(Role.Reviewer, CreateCall(SecondSession, runningTotal: 6));

        Assert.Equal(CreateTokens(10), ReadOnlyTokens());
    }

    [Fact]
    public void Assert_writer_and_reviewer_are_counted_apart()
    {
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 4));
        _totals.Add(Role.Reviewer, CreateCall(SecondSession, runningTotal: 6));

        Assert.Equal([Role.Writer, Role.Reviewer], _totals.Usage.Select(usage => usage.Role));
        Assert.Equal([CreateTokens(4), CreateTokens(6)], _totals.Usage.Select(usage => usage.Tokens));
    }

    [Fact]
    public void Assert_several_local_sessions_keep_the_first_sessions_request()
    {
        FirstRequest first = new FirstRequest(
            nameof(ModelApi.Messages),
            ["shelf.mend"],
            new Sampling("0.7", "0.9", "40"));
        FirstRequest second = new FirstRequest(
            nameof(ModelApi.Responses),
            ["tool_search"],
            new Sampling("0.2", "", ""));
        FirstRequest third = new FirstRequest(nameof(ModelApi.Messages), [], new Sampling("1", "", ""));

        AddSeenRequest(first);
        AddSeenRequest(second);
        AddSeenRequest(third);

        Assert.Equal(first, _totals.FirstRequest);
    }

    [Fact]
    public void Assert_a_cut_off_call_counts_the_messages_it_sent()
    {
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 4));
        _totals.Add(
            Role.Writer,
            Transcript.Read(
                $$$"""
                {"type":"system","subtype":"init","session_id":"{{{FirstSession}}}"}
                {{{CreateMessage(id: "msg_1", tokens: 2)}}}
                {{{CreateMessage(id: "msg_1", tokens: 2)}}}
                {{{CreateMessage(id: "msg_2", tokens: 3)}}}
                """));

        TokenCount expected = new TokenCount(
            Input: 9,
            Output: 9,
            CacheWrite: 9,
            CacheRead: 9,
            CostUsd: 4,
            IsCostComplete: false);
        Assert.Equal(expected, ReadOnlyTokens());
        Assert.Equal(3, _totals.Turns);
    }

    [Fact]
    public void Assert_messages_claude_code_wrote_itself_are_no_model()
    {
        string withoutResult = Fixture.Read("connection-dropped.jsonl").Split("\n{\"duration")[0];

        _totals.Add(Role.Writer, Transcript.Read(withoutResult));

        Assert.Empty(_totals.Usage);
        Assert.Equal(0, _totals.Turns);
    }

    [Fact]
    public void Assert_turns_are_summed_over_calls()
    {
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 1, turns: 2));
        _totals.Add(Role.Writer, CreateCall(FirstSession, runningTotal: 1, turns: 1));

        Assert.Equal(3, _totals.Turns);
    }

    [Fact]
    public void Assert_the_claude_code_version_of_each_role_is_stored()
    {
        _totals.Add(Role.Writer, ReadFixture("session.jsonl"));
        _totals.Add(Role.Writer, ReadFixture("turn-cap.jsonl"));
        _totals.Add(Role.Reviewer, ReadFixture("session.jsonl"));
        _totals.Add(Role.Reviewer, Transcript.Read(""));

        Assert.Equal(
            [new WrapperVersion(Role.Writer, "2.1.358"), new WrapperVersion(Role.Reviewer, "2.1.358")],
            _totals.Versions);
    }

    [Fact]
    public void Assert_the_servers_counts_are_the_tokens_of_a_local_role()
    {
        ProxyUsage first = ProxyUsage.None with { Requests = 2, Input = 500, Output = 40, CacheRead = 90 };
        ProxyUsage second = ProxyUsage.None with { Requests = 1, Input = 100, Output = 10 };

        _totals.AddServerUsage(Role.Writer, "gpt-oss:20b", first);
        _totals.AddServerUsage(Role.Writer, "gpt-oss:20b", second);

        TokenCount expected = new TokenCount(
            Input: 600,
            Output: 50,
            CacheWrite: 0,
            CacheRead: 90,
            CostUsd: 0,
            IsCostComplete: true);
        Assert.Equal(expected, ReadOnlyTokens());
        Assert.Equal(3, _totals.ServerRequests);
        Assert.Equal(3, _totals.Turns);
    }

    private static Transcript ReadFixture(string name) => Transcript.Read(Fixture.Read(name));

    private static Transcript CreateCall(string session, int runningTotal, int turns = 1) =>
        Transcript.Read(
            $$$"""
            {"type":"system","subtype":"init","session_id":"{{{session}}}"}
            {"type":"result","num_turns":{{{turns}}},"modelUsage":{"haiku":{{{CreateModelUsage(runningTotal)}}}}}
            """);

    private static string CreateModelUsage(int tokens) =>
        $$"""{"inputTokens":{{tokens}},"outputTokens":{{tokens}},"cacheReadInputTokens":{{tokens}},"""
        + $$""" "cacheCreationInputTokens":{{tokens}},"costUSD":{{tokens}}}""";

    private static string CreateMessage(string id, int tokens)
    {
        string usage =
            $$"""{"input_tokens":{{tokens}},"output_tokens":{{tokens}},"""
            + $$""" "cache_read_input_tokens":{{tokens}},"cache_creation_input_tokens":{{tokens}}}""";
        return $$$"""{"type":"assistant","message":{"id":"{{{id}}}","model":"haiku","usage":{{{usage}}}}}""";
    }

    private static TokenCount CreateTokens(int tokens) =>
        new TokenCount(
            Input: tokens,
            Output: tokens,
            CacheWrite: tokens,
            CacheRead: tokens,
            CostUsd: tokens,
            IsCostComplete: true);

    private TokenCount ReadOnlyTokens() => Assert.Single(_totals.Usage).Tokens;

    private void AddSeenRequest(FirstRequest request) =>
        _totals.AddSeenByProxy(new ProxyRecord(request, [], "0.9.0"));
}
