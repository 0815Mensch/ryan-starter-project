using System.Text.Json.Nodes;

namespace Starter.Tests;

internal static class JiraJson
{
    public static JsonObject Doc(params JsonNode[] blocks) =>
        new JsonObject { ["type"] = "doc", ["version"] = 1, ["content"] = new JsonArray(blocks) };

    public static JsonObject Node(string type, params JsonNode[] content)
    {
        JsonObject node = new JsonObject { ["type"] = type };
        return content.Length == 0 ? node : node.WithProperty("content", new JsonArray(content));
    }

    public static JsonObject Paragraph(params JsonNode[] content) => Node("paragraph", content);

    public static JsonObject Item(params JsonNode[] content) => Node("listItem", content);

    public static JsonObject Task(string state, params JsonNode[] content) =>
        Node("taskItem", content).WithAttribute("state", state);

    public static JsonObject Heading(int level, params JsonNode[] content) =>
        Node("heading", content).WithAttribute("level", level);

    public static JsonObject Code(string language, string code) =>
        Node("codeBlock", Text(code)).WithAttribute("language", language);

    public static JsonObject Text(string text, params JsonNode[] marks)
    {
        JsonObject node = new JsonObject { ["type"] = "text", ["text"] = text };
        return marks.Length == 0 ? node : node.WithProperty("marks", new JsonArray(marks));
    }

    public static JsonObject CodeMark() => Node("code");

    public static JsonObject LinkMark(string address) => Node("link").WithAttribute("href", address);

    public static JsonObject Link(string address) => Text(address, LinkMark(address));

    public static JsonObject WithAttribute(this JsonObject node, string name, JsonNode value)
    {
        if (node["attrs"] is not JsonObject attributes)
        {
            attributes = new JsonObject();
            node["attrs"] = attributes;
        }

        attributes[name] = value;
        return node;
    }

    public static void AssertSameJson(JsonNode? expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), actual?.ToJsonString());

    public static JsonNode? RemoveLocalIds(JsonNode? node)
    {
        foreach (JsonNode? child in Children(node))
        {
            RemoveLocalIds(child);
        }

        if (node is JsonObject properties)
        {
            RemoveLocalId(properties);
        }

        return node;
    }

    private static void RemoveLocalId(JsonObject node)
    {
        node.Remove("localId");
        if (node["attrs"] is JsonObject { Count: 0 })
        {
            node.Remove("attrs");
        }
    }

    private static IEnumerable<JsonNode?> Children(JsonNode? node) => node switch
    {
        JsonObject properties => properties.Select(property => property.Value).ToList(),
        JsonArray items => items,
        _ => [],
    };

    private static JsonObject WithProperty(this JsonObject node, string name, JsonNode value)
    {
        node[name] = value;
        return node;
    }
}
