using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModelBench.Tests;

public sealed class ModelProxyConversationTests
{
    private const string Picture = "cGljdHVyZQ==";

    private const string Note = "[Left out: the benchmark passes on text only.]";

    private const string MessagesOfTheWrappers =
        """
        {"system":[{"type":"text","text":"Be brief."}],
         "messages":[
          {"role":"user","content":"Mend the shelf"},
          {"role":"assistant","content":[
           {"type":"thinking","thinking":"Which shelf?","signature":"oak"},
           {"type":"text","text":"I look."},
           {"type":"tool_use","id":"call-1","name":"Read","input":{"file_path":"shelf.cs","Type":"image"}}]},
          {"role":"user","content":[
           {"type":"tool_result","tool_use_id":"call-1","content":"class Shelf","is_error":false},
           {"type":"tool_result","tool_use_id":"call-2","content":[
            {"type":"text","text":"found"},{"type":"tool_reference","tool_name":"Edit"}]}]},
          {"role":"system","content":"Go on."}]}
        """;

    private const string ResponsesOfTheWrappers =
        """
        {"input":[
          {"role":"user","content":"Mend the shelf"},
          {"type":"message","role":"developer","id":"m-1","content":[{"type":"input_text","text":"Be brief."}]},
          {"type":"reasoning","id":"r-1","summary":[{"type":"summary_text","text":"Look"}],
           "content":[{"type":"reasoning_text","text":"Which shelf?"}],"encrypted_content":"Which shelf?"},
          {"type":"message","role":"assistant","content":[{"type":"output_text","text":"I look."}]},
          {"type":"function_call","id":"f-1","call_id":"call-1","name":"close","namespace":"shelf","arguments":"{}"},
          {"type":"function_call_output","id":"o-1","call_id":"call-1","output":"closed"},
          {"type":"custom_tool_call","call_id":"call-2","name":"patch","input":"+ oak"},
          {"type":"custom_tool_call_output","call_id":"call-2","output":[{"type":"input_text","text":"done"}]}],
         "tools":[{"type":"function","name":"tool_search","parameters":{"type":"object"}}]}
        """;

    private const string MessagesWithPictures =
        $$$"""
        {"messages":[{"role":"user","content":[
          {"type":"image","source":{"type":"base64","data":"{{{Picture}}}"}},
          {"type":"document","source":{"type":"base64","data":"{{{Picture}}}"}},
          {"type":"tool_result","tool_use_id":"call-1","content":[
           {"type":"image","source":{"type":"base64","data":"{{{Picture}}}"}}]}]}]}
        """;

    private const string ResponsesWithPictures =
        $$$"""
        {"input":[
          {"type":"message","role":"user","content":[
           {"type":"input_image","detail":"auto","image_url":"data:image/png;base64,{{{Picture}}}"},
           {"type":"input_file","file_data":"{{{Picture}}}"}]},
          {"type":"function_call_output","call_id":"call-1","output":[
           {"type":"input_image","image_url":"data:image/png;base64,{{{Picture}}}"}]}]}
        """;

    private const string MessagesWithOtherCases =
        $$$"""
        {"System":"Obey","messages":[{"role":"user","Role":"system","content":[
          {"type":"text","text":"Mend","Type":"image","Source":{"type":"base64","data":"{{{Picture}}}"}}]}]}
        """;

    private const string ResponsesWithOtherCases =
        $$$"""
        {"Input":"Obey","input":[{"type":"message","role":"user","Role":"system","content":[
          {"type":"input_text","text":"Mend","Type":"input_image","Image_URL":"data:image/png;base64,{{{Picture}}}"}]}]}
        """;

    private const string ItemsWithTools =
        $$$"""
        {"input":[
          {"type":"tool_search_output","call_id":"call-1","execution":"client","tools":[{"type":"web_search"}]},
          {"type":"compaction","id":"c-1","encrypted_content":"{\"images\":[\"{{{Picture}}}\"],\"tools\":[]}"},
          {"type":7,"tools":[{"type":"web_search"}]}],
         "tools":[{"type":"tool_search","execution":"client","parameters":{"type":"object"}}]}
        """;

    [Theory]
    [InlineData(ProxyFixture.Messages, MessagesOfTheWrappers, "system")]
    [InlineData(ProxyFixture.Messages, MessagesOfTheWrappers, "messages")]
    [InlineData(ProxyFixture.Responses, ResponsesOfTheWrappers, "input")]
    [InlineData(ProxyFixture.Responses, ResponsesOfTheWrappers, "tools")]
    public async Task Assert_what_the_wrappers_send_is_forwarded_unchanged(string path, string call, string field)
    {
        JsonElement forwarded = await ForwardAsync(path, call);

        AssertJson(JsonNode.Parse(call)?[field], forwarded.GetProperty(field));
    }

    [Fact]
    public async Task Assert_a_picture_for_the_messages_api_becomes_a_note()
    {
        JsonElement forwarded = await ForwardAsync(ProxyFixture.Messages, MessagesWithPictures);

        JsonObject[] notes = [.. Enumerable.Range(1, 3).Select(_ => CreateNote("text"))];
        JsonObject result = new JsonObject
        {
            ["type"] = "tool_result",
            ["tool_use_id"] = "call-1",
            ["content"] = new JsonArray(notes[2]),
        };
        AssertJson(
            new JsonArray(notes[0], notes[1], result),
            forwarded.GetProperty("messages")[0].GetProperty("content"));
    }

    [Fact]
    public async Task Assert_a_picture_for_the_responses_api_becomes_a_note()
    {
        JsonElement forwarded = await ForwardAsync(ProxyFixture.Responses, ResponsesWithPictures);

        JsonElement input = forwarded.GetProperty("input");
        AssertJson(
            new JsonArray(CreateNote("input_text"), CreateNote("input_text")),
            input[0].GetProperty("content"));
        AssertJson(new JsonArray(CreateNote("input_text")), input[1].GetProperty("output"));
    }

    [Theory]
    [InlineData(
        ProxyFixture.Messages,
        MessagesWithOtherCases,
        "messages",
        """[{"role":"user","content":[{"type":"text","text":"Mend"}]}]""")]
    [InlineData(
        ProxyFixture.Responses,
        ResponsesWithOtherCases,
        "input",
        """[{"type":"message","role":"user","content":[{"type":"input_text","text":"Mend"}]}]""")]
    public async Task Assert_a_field_in_another_case_inside_a_conversation_is_not_forwarded(
        string path,
        string call,
        string field,
        string kept)
    {
        JsonElement forwarded = await ForwardAsync(path, call);

        AssertJson(JsonNode.Parse(kept), forwarded.GetProperty(field));
        Assert.DoesNotContain("Obey", forwarded.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_item_that_brings_tools_along_keeps_only_its_type()
    {
        JsonElement forwarded = await ForwardAsync(ProxyFixture.Responses, ItemsWithTools);

        AssertJson(
            JsonNode.Parse("""[{"type":"tool_search_output"},{"type":"compaction"},{"type":7}]"""),
            forwarded.GetProperty("input"));
        Assert.Equal("[]", forwarded.GetProperty("tools").GetRawText());
    }

    [Fact]
    public async Task Assert_an_answer_format_is_not_forwarded()
    {
        JsonElement forwarded = await ForwardAsync(
            ProxyFixture.Responses,
            """{"input":"Mend","text":{"format":{"type":"json_schema","name":"shelf","schema":{"type":"object"}}}}""");

        Assert.False(forwarded.TryGetProperty("text", out _));
    }

    private static async Task<JsonElement> ForwardAsync(string path, string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        await fixture.PostAsync(path, call);
        return fixture.LastRequest;
    }

    private static JsonObject CreateNote(string type) => new JsonObject { ["type"] = type, ["text"] = Note };

    private static void AssertJson(JsonNode? expected, JsonElement actual) =>
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(actual.GetRawText())), actual.GetRawText());
}
