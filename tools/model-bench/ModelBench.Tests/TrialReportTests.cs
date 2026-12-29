using ModelBench.Tests.Mocks;
using Tools;

namespace ModelBench.Tests;

public sealed class TrialReportTests
{
    private const string BothResults =
        """
        {"tools":[{"name":"Write"}],"input":[
        {"type":"function_call_output","call_id":"call_1","output":"done"},
        {"type":"function_call_output","call_id":"call_2","output":"ran-42"}]}
        """;

    [Fact]
    public void Assert_a_wrapper_that_did_everything_passes() =>
        Assert.Equal("", TrialReport.DescribeFailure(CreateGoodTrial()));

    [Fact]
    public void Assert_results_sent_as_the_messages_api_does_count_too()
    {
        TrialRecord trial = CreateGoodTrial() with
        {
            Requests = CreateRequests("""[{"tool_use_id":"call_1"},{"tool_use_id":"call_2","content":"ran-42"}]"""),
        };

        Assert.Equal("", TrialReport.DescribeFailure(trial));
    }

    [Fact]
    public void Assert_each_missing_step_is_named()
    {
        TrialRecord good = CreateGoodTrial();

        AssertFails("its time limit", good with { Exit = "124" });
        AssertFails("never reached", good with { Requests = [] });
        AssertFails("the file was not written", good with { Written = "" });
        AssertFails("the command was not run", good with { CommandOutput = "" });
        AssertFails(
            "result of the file write",
            good with { Requests = CreateRequests(BothResults.Replace("call_1", "x")) });
        AssertFails(
            "result of the command",
            good with { Requests = CreateRequests(BothResults.Replace("ran-42", "x")) });
        AssertFails("exit code 3", good with { Exit = "3" });
        AssertFails("the last answer", good with { Output = "" });
        AssertFails("no sandbox", good with { Problem = "no sandbox" });
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"tools":null}""")]
    [InlineData("""{"tools":["shelf"]}""")]
    public void Assert_a_strange_request_does_not_stop_the_report(string body) =>
        Assert.Contains("FAIL", TrialReport.Describe(CreateGoodTrial() with { Requests = CreateRequests(body) }));

    [Fact]
    public void Assert_a_loaded_file_from_outside_is_named()
    {
        TrialRecord trial = CreateGoodTrial() with
        {
            Requests = CreateRequests($$"""{"system":"{{WrapperTrial.Mark}}/home/agent/AGENTS.md\\n"}"""),
        };

        Assert.Contains("it loaded: /home/agent/AGENTS.md", TrialReport.Describe(trial));
    }

    private static void AssertFails(string reason, TrialRecord trial) =>
        Assert.Contains(reason, TrialReport.DescribeFailure(trial));

    private static TrialRecord CreateGoodTrial() => new TrialRecord("codex")
    {
        Duration = TimeSpan.FromSeconds(1),
        Exit = "0",
        Written = WrapperLaunch.WrittenText,
        CommandOutput = WrapperLaunch.CommandResult,
        Output = MockModelServer.LastText,
        Requests = CreateRequests(BothResults),
    };

    private static TimedRequest[] CreateRequests(string body) =>
        [new TimedRequest(TimeSpan.Zero, new ReceivedRequest("/v1/responses", body))];
}
