using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModelBench.Tests;

public sealed class ModelProxyToolLimitTests
{
    private const int MostTools = 64;

    private const int MostSchemaCharacters = 16_384;

    private const int MostSchemaLevels = 16;

    private static readonly int EmptySchemaCharacters = new JsonObject { ["description"] = "" }.ToJsonString().Length;

    [Theory]
    [InlineData(ProxyFixture.Messages)]
    [InlineData(ProxyFixture.Responses)]
    public async Task Assert_only_a_tool_with_a_larger_schema_is_left_out(string path)
    {
        int longest = MostSchemaCharacters - EmptySchemaCharacters;
        JsonObject largest = new JsonObject { ["description"] = new string('x', longest) };
        JsonObject tooLarge = new JsonObject { ["description"] = new string('x', longest + 1) };

        IReadOnlyList<string> names = await ForwardAsync(
            path,
            CreateTool(path, name: "largest", largest),
            CreateTool(path, name: "too-large", tooLarge),
            CreateTool(path, name: "after", new JsonObject()));

        Assert.Equal(["largest", "after"], names);
    }

    [Theory]
    [InlineData(ProxyFixture.Messages)]
    [InlineData(ProxyFixture.Responses)]
    public async Task Assert_only_a_tool_with_a_deeper_schema_is_left_out(string path)
    {
        IReadOnlyList<string> names = await ForwardAsync(
            path,
            CreateTool(path, name: "deepest", Nest(MostSchemaLevels)),
            CreateTool(path, name: "too-deep", Nest(MostSchemaLevels + 1)),
            CreateTool(path, name: "after", new JsonObject()));

        Assert.Equal(["deepest", "after"], names);
    }

    [Theory]
    [InlineData(ProxyFixture.Messages)]
    [InlineData(ProxyFixture.Responses)]
    public async Task Assert_no_tool_past_the_last_allowed_one_is_forwarded(string path)
    {
        IReadOnlyList<string> names = await ForwardAsync(path, CreateTools(path, MostTools + 1));

        Assert.Equal(MostTools, names.Count);
        Assert.Equal($"tool-{MostTools}", names[^1]);
    }

    [Fact]
    public async Task Assert_a_group_and_its_members_count_as_tools()
    {
        IReadOnlyList<string> names = await ForwardAsync(
            ProxyFixture.Responses,
            CreateGroup("first", CreateTools(ProxyFixture.Responses, number: 60)),
            CreateGroup("second", CreateTools(ProxyFixture.Responses, number: 60)),
            CreateGroup("third"));

        Assert.Equal(MostTools, names.Count);
        Assert.Equal(["second", "second.tool-1", "second.tool-2"], names.TakeLast(3));
    }

    [Fact]
    public async Task Assert_a_group_inside_a_group_is_not_forwarded()
    {
        IReadOnlyList<string> names = await ForwardAsync(
            ProxyFixture.Responses,
            CreateGroup(
                "outer",
                CreateGroup("inner", CreateTools(ProxyFixture.Responses, number: 1)),
                CreateTool(ProxyFixture.Responses, name: "mend", new JsonObject())));

        Assert.Equal(["outer", "outer.mend"], names);
    }

    private static JsonObject[] CreateTools(string path, int number) =>
        [.. Enumerable.Range(1, number).Select(index => CreateTool(path, name: $"tool-{index}", new JsonObject()))];

    private static JsonObject CreateTool(string path, string name, JsonObject schema) =>
        path == ProxyFixture.Messages
            ? new JsonObject { ["name"] = name, ["input_schema"] = schema }
            : new JsonObject { ["type"] = "function", ["name"] = name, ["parameters"] = schema };

    private static JsonObject CreateGroup(string name, params JsonObject[] members) =>
        new JsonObject { ["type"] = "namespace", ["name"] = name, ["tools"] = new JsonArray([.. members]) };

    private static JsonObject Nest(int levels) =>
        Enumerable.Range(2, levels - 1).Aggregate(
            new JsonObject(),
            (inner, _) => new JsonObject { ["items"] = inner });

    private static async Task<IReadOnlyList<string>> ForwardAsync(string path, params JsonObject[] tools)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();
        JsonObject call = new JsonObject
        {
            ["messages"] = new JsonArray(),
            ["input"] = "Mend",
            ["tools"] = new JsonArray([.. tools]),
        };
        await fixture.PostAsync(path, call.ToJsonString());
        return [.. ListNames(fixture.LastRequest.GetProperty("tools"), prefix: "")];
    }

    private static IEnumerable<string> ListNames(JsonElement tools, string prefix) =>
        tools.EnumerateArray().SelectMany(tool =>
        {
            string name = prefix + tool.GetProperty("name").GetString();
            return tool.TryGetProperty("tools", out JsonElement members)
                ? [name, .. ListNames(members, $"{name}.")]
                : new[] { name };
        });
}
