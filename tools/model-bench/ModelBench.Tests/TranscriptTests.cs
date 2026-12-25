namespace ModelBench.Tests;

public class TranscriptTests
{
    private static readonly string Init =
        Json("{'type':'system','subtype':'init','session_id':'writer','model':'claude-haiku-5-5'}");

    private static readonly string Message = Json(
        "{'type':'assistant','message':{'id':'m1','usage':{'input_tokens':2,'output_tokens':7},"
        + "'content':[{'type':'tool_use','name':'Read','input':{'file_path':'src/Menu.cs'}}]}}");

    [Fact]
    public void Assert_a_finished_session_gives_its_reported_totals()
    {
        var transcript = Transcript.Read([Init, Message, Result(turns: 4, output: 10)]);

        var finished = new FinishedSession("writer", Model: "claude-haiku-5-5", Turns: 4, Answer: "done");
        Assert.Equal(finished, transcript.End);
        var reported = new Usage(Input: 1, Output: 10, CacheWrite: 3, CacheRead: 100, Cost: 0.5m);
        Assert.Equal(reported, transcript.Usage["claude-haiku-5-5"]);
        Assert.Equal("src/Menu.cs", Assert.Single(transcript.ToolCalls).Input.GetProperty("file_path").GetString());
    }

    [Fact]
    public void Assert_a_cut_off_session_counts_each_message_once()
    {
        var transcript = Transcript.Read([Init, Message, Message, """{"type":"assis"""]);

        var counted = new Usage(Input: 2, Output: 7, CacheWrite: 0, CacheRead: 0, Cost: null);
        Assert.Equal(counted, transcript.Usage["claude-haiku-5-5"]);
        Assert.IsType<FailedSession>(transcript.End);
    }

    [Fact]
    public void Assert_an_error_result_is_kept()
    {
        var error = Json("{'type':'result','subtype':'error_max_turns','num_turns':9,'errors':['too many']}");

        var failed = Assert.IsType<FailedSession>(Transcript.Read([Init, error]).End);

        Assert.Equal("error_max_turns too many", failed.Reason);
    }

    [Fact]
    public void Assert_a_cut_off_resumed_call_adds_to_what_the_session_had_used()
    {
        var totals = new RunTotals();
        totals.Add(Transcript.Read([Init, Result(turns: 4, output: 1000)]));
        totals.Add(Transcript.Read([Init, Message]));

        var usage = totals.ByModel()["claude-haiku-5-5"];
        Assert.Equal(1007, usage.Output);
        Assert.Equal(0.5m, usage.Cost);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{'claude-haiku-5-5':{'inputTokens':0,'outputTokens':0}}")]
    public void Assert_a_crash_that_reports_zero_keeps_what_was_used(string reported)
    {
        var crash = Json("{'type':'result','subtype':'error_during_execution','is_error':true,"
            + $"'modelUsage':{reported}}}");
        var totals = new RunTotals();
        totals.Add(Transcript.Read([Init, Result(turns: 4, output: 1000)]));
        totals.Add(Transcript.Read([Init, Message, crash]));

        Assert.Equal(1007, totals.ByModel()["claude-haiku-5-5"].Output);
    }

    [Fact]
    public void Assert_resumed_sessions_count_once_and_turns_add_up()
    {
        var totals = new RunTotals();
        totals.Add(Transcript.Read([Init, Result(turns: 4, output: 10)]));
        totals.Add(Transcript.Read([Init, Result(turns: 2, output: 25)]));
        var review = Init.Replace("writer", "review", StringComparison.Ordinal);
        totals.Add(Transcript.Read([review, Result(turns: 3, output: 4)]));

        Assert.Equal(9, totals.Turns);
        Assert.Equal(29, totals.ByModel()["claude-haiku-5-5"].Output);
    }

    [Fact]
    public void Assert_a_local_model_has_no_cost()
    {
        var result = Result(turns: 1, output: 1).Replace("claude-haiku-5-5", "gemma4:12b", StringComparison.Ordinal);

        Assert.Null(Transcript.Read([Init, result]).Usage["gemma4:12b"].Cost);
    }

    private static string Result(int turns, int output) => Json(
        $"{{'type':'result','subtype':'success','num_turns':{turns},'result':'done',"
        + $"'modelUsage':{{'claude-haiku-5-5':{{'inputTokens':1,'outputTokens':{output},"
        + "'cacheCreationInputTokens':3,'cacheReadInputTokens':100,'costUSD':0.5}}}");

    private static string Json(string text) => text.Replace('\'', '"');
}
