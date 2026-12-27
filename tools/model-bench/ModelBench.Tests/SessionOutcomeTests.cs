using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SessionOutcomeTests
{
    private const long ResetSeconds = 1_800_000_000;

    [Fact]
    public void Assert_a_success_is_completed()
    {
        Completed completed = Assert.IsType<Completed>(ClassifyFixture("session.jsonl"));

        Assert.StartsWith("I wrote \"3 shelves\"", completed.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("turn-cap.jsonl", FailReason.TurnCap)]
    [InlineData("prompt-too-long.jsonl", FailReason.ContextLimit)]
    [InlineData("context-full.jsonl", FailReason.ContextLimit)]
    public void Assert_a_limit_the_model_reached_is_a_failed_run(string fixture, FailReason reason) =>
        Assert.Equal(new ModelFailed(reason), ClassifyFixture(fixture));

    [Fact]
    public void Assert_the_time_cap_is_a_failed_run()
    {
        TimedOut stopped = new TimedOut(Output: """{"type":"assis""", Errors: "");

        Assert.Equal(new ModelFailed(FailReason.TimeCap), Classify(stopped));
    }

    [Fact]
    public void Assert_a_usage_limit_waits()
    {
        string rejected = $$"""{"status":"rejected","resetsAt":{{ResetSeconds}}}""";

        SessionOutcome outcome = Classify(FinishWithTooManyRequests(rejected));

        Assert.Equal(new UsageLimited(DateTimeOffset.FromUnixTimeSeconds(ResetSeconds)), outcome);
    }

    [Fact]
    public void Assert_a_usage_limit_without_a_reset_time_is_still_one() =>
        Assert.Equal(
            new UsageLimited(UsageLimited.UnknownReset),
            Classify(FinishWithTooManyRequests("""{"status":"rejected"}""")));

    [Fact]
    public void Assert_too_many_requests_within_the_usage_limit_stop() =>
        Assert.IsType<Broken>(Classify(FinishWithTooManyRequests("""{"status":"allowed"}""")));

    [Theory]
    [InlineData("not-logged-in.jsonl", "Not logged in")]
    [InlineData("too-many-requests.jsonl", "429")]
    [InlineData("connection-dropped.jsonl", "API Error")]
    public void Assert_a_failed_login_or_connection_stops_with_the_reason(string fixture, string reason) =>
        Assert.Contains(reason, ReadStopReason(ClassifyFixture(fixture)), StringComparison.Ordinal);

    [Fact]
    public void Assert_an_unknown_error_stops_with_its_errors()
    {
        const string result =
            """{"type":"result","subtype":"error_during_execution","is_error":true,"errors":["No disk","No memory"]}""";

        string reason = ReadStopReason(Classify(MockSessions.Finish(result, errors: "shelf fell\n")));

        Assert.Contains("No disk No memory shelf fell", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_completed_session_with_an_error_stops() =>
        Assert.IsType<Broken>(
            Classify(MockSessions.Finish("""{"type":"result","terminal_reason":"completed","is_error":true}""")));

    [Theory]
    [InlineData("")]
    [InlineData("""{"type":"result","terminal_reason":"compl""")]
    public void Assert_no_result_line_stops(string output) =>
        Assert.Contains(
            "out of paper",
            ReadStopReason(Classify(MockSessions.Finish(output, errors: "out of paper"))),
            StringComparison.Ordinal);

    [Fact]
    public void Assert_a_half_line_before_the_result_stops()
    {
        string output = """{"type":"assis""" + "\n" + MockSessions.ReadFixture("session.jsonl").Output;

        Assert.IsType<Broken>(Classify(MockSessions.Finish(output)));
    }

    [Fact]
    public void Assert_a_session_that_did_not_start_stops() =>
        Assert.Contains(
            "no such program",
            ReadStopReason(Classify(new NotStarted("no such program"))),
            StringComparison.Ordinal);

    private static Finished FinishWithTooManyRequests(string rateLimit)
    {
        string limitEvent = $$"""{"type":"rate_limit_event","rate_limit_info":{{rateLimit}}}""";
        return MockSessions.Finish(limitEvent + "\n" + MockSessions.ReadFixture("too-many-requests.jsonl").Output);
    }

    private static SessionOutcome ClassifyFixture(string name) => Classify(MockSessions.ReadFixture(name));

    private static SessionOutcome Classify(ProcessOutcome outcome) =>
        SessionOutcome.Of(MockSessions.CreateRun(outcome));

    private static string ReadStopReason(SessionOutcome outcome) => Assert.IsType<Broken>(outcome).Reason;
}
