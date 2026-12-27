using System.Runtime.CompilerServices;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class TranscriptTests
{
    [Fact]
    public void Assert_a_recorded_session_is_read()
    {
        Transcript transcript = Transcript.Read(ReadFixture("session.jsonl"));

        Assert.Equal("claude-haiku-5-5", transcript.InitModel);
        Assert.Equal("11111111-1111-1111-1111-111111111111", transcript.SessionId);
        Assert.Equal("2.1.358", transcript.WrapperVersion);
        Assert.Equal(["toolu_write", "toolu_read"], transcript.ToolCalls.Select(call => call.Id));
        Assert.Equal(["Write", "Read"], transcript.ToolCalls.Select(call => call.Name));
        Assert.Equal("/work/copy/shelves.txt", ReadText(transcript.ToolCalls[1].Input, "file_path"));
        Assert.Equal("success", ReadText(transcript.ResultEvent, "subtype"));
        Assert.Equal("allowed", ReadText(transcript.RateLimit, "status"));
        Assert.False(transcript.HasUnreadableLines);
    }

    [Theory]
    [InlineData("""{"type":"later_version","message":"text"}""")]
    [InlineData("""{"type":"assistant","message":"text"}""")]
    [InlineData("""{"no":"type"}""")]
    public void Assert_unknown_events_are_skipped(string line)
    {
        Transcript transcript = Transcript.Read(line + "\n");

        Assert.Empty(transcript.ToolCalls);
        Assert.False(transcript.HasUnreadableLines);
    }

    [Theory]
    [InlineData("""{"type":"result","subty""")]
    [InlineData("Segmentation fault")]
    [InlineData("7")]
    public void Assert_half_lines_are_noted(string line)
    {
        Transcript transcript = Transcript.Read("""{"type":"system","subtype":"init","model":"haiku"}""" + "\n" + line);

        Assert.Equal("haiku", transcript.InitModel);
        Assert.Null(transcript.ResultEvent);
        Assert.True(transcript.HasUnreadableLines);
    }

    [Fact]
    public void Assert_an_empty_output_has_no_session()
    {
        Transcript transcript = Transcript.Read("");

        Assert.Equal("", transcript.SessionId);
        Assert.Null(transcript.ResultEvent);
        Assert.Null(transcript.RateLimit);
    }

    [Fact]
    public void Assert_the_latest_rate_limit_counts()
    {
        Transcript transcript = Transcript.Read(
            """
            {"type":"rate_limit_event","rate_limit_info":{"status":"allowed"}}
            {"type":"rate_limit_event","rate_limit_info":{"status":"rejected"}}
            """);

        Assert.Equal("rejected", ReadText(transcript.RateLimit, "status"));
    }

    [Fact]
    public void Assert_a_message_in_several_events_is_listed_once()
    {
        Transcript transcript = Transcript.Read(ReadFixture("session.jsonl"));

        Assert.Equal(["msg_1", "msg_2"], transcript.Messages.Select(message => message.Id));
        TokenCount tokens = new TokenCount(
            Input: 2,
            Output: 16,
            CacheWrite: 865,
            CacheRead: 7127,
            CostUsd: 0,
            IsCostComplete: false);
        Assert.Equal(new MessageUsage("msg_1", "claude-haiku-5-5", tokens), transcript.Messages[0]);
    }

    internal static string ReadFixture(string name) => File.ReadAllText(LocateFixture(name));

    internal static string LocateFixture(string name, [CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Combine(testFile, "..", "Fixtures", name));

    private static string? ReadText(JsonElement? element, string name)
    {
        Assert.NotNull(element);
        return element.Value.GetProperty(name).GetString();
    }
}
