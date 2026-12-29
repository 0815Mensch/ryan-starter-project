using System.Text.Json.Nodes;

namespace ModelBench.Local;

internal static class KnownFields
{
    public static JsonObject Keep(JsonObject found, IReadOnlyList<string> names) =>
        new JsonObject(names
            .Where(found.ContainsKey)
            .Select(name => KeyValuePair.Create(name, found[name]?.DeepClone())));
}
