using System.Text.Json;

namespace ModelBench.Sandbox;

public abstract record AllowRules
{
    private const string ResourcesProperty = "resources";
    private const string ProvenanceProperty = "provenance";
    private const string CreatedViaProperty = "created_via";

    private static readonly HashSet<string> Containers =
        new HashSet<string>(["policies", "rules"], StringComparer.OrdinalIgnoreCase);

    // Docker does not document these names. None of them can name a target that the rule opens.
    private static readonly HashSet<string> Descriptions = new HashSet<string>(
        [
            "id",
            "name",
            "description",
            "policy",
            "policy_id",
            "rule",
            "rule_id",
            "type",
            "decision",
            "source",
            "origin",
            "status",
            "actions",
            "protocols",
            "applies_to",
            "created_at",
            "updated_at",
        ],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> SingleValueDescriptions = new HashSet<string>(
        ["scope", "sandbox_id", "resource_type", "layer", "editable"],
        StringComparer.OrdinalIgnoreCase);

    public static AllowRules Read(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            IPart[] parts = [.. ListParts(document.RootElement)];
            return parts.OfType<UnknownPart>().FirstOrDefault() is UnknownPart unknown
                ? new UnknownRules(unknown.Text)
                : new KnownRules([.. parts.OfType<Resource>().Select(resource => resource.Name)]);
        }
        catch (JsonException)
        {
            return new UnreadableRules();
        }
    }

    private static IEnumerable<IPart> ListParts(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null => [],
        JsonValueKind.Array => element.EnumerateArray().SelectMany(ListParts),
        JsonValueKind.Object when IsContainerOrRule(element) =>
            element.EnumerateObject().SelectMany(ListPartsOfProperty),
        _ => [new UnknownPart(element.GetRawText())],
    };

    private static bool IsContainerOrRule(JsonElement item)
    {
        bool isContainer = item.EnumerateObject().Any(property => Containers.Contains(property.Name));
        bool isRule = item.EnumerateObject().Any(IsResources);
        return isContainer != isRule;
    }

    private static IEnumerable<IPart> ListPartsOfProperty(JsonProperty property) => property switch
    {
        _ when Containers.Contains(property.Name) => ListParts(property.Value),
        _ when IsResources(property) => ListResources(property.Value),
        _ when Descriptions.Contains(property.Name) && IsPlainOrPlainList(property.Value) => [],
        _ when SingleValueDescriptions.Contains(property.Name) && IsPlain(property.Value) => [],
        _ when IsProvenance(property) => [],
        _ => [new UnknownPart(property.ToString())],
    };

    private static bool IsProvenance(JsonProperty property) =>
        property.Name.Equals(ProvenanceProperty, StringComparison.OrdinalIgnoreCase)
        && property.Value.ValueKind == JsonValueKind.Object
        && property.Value.EnumerateObject().All(IsCreatedVia);

    private static bool IsCreatedVia(JsonProperty property) =>
        property.Name.Equals(CreatedViaProperty, StringComparison.OrdinalIgnoreCase)
        && property.Value.ValueKind == JsonValueKind.String;

    private static bool IsPlainOrPlainList(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().All(IsPlain) : IsPlain(value);

    private static bool IsPlain(JsonElement value) =>
        value.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object);

    private static bool IsResources(JsonProperty property) =>
        property.Name.Equals(ResourcesProperty, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<IPart> ListResources(JsonElement resources) =>
        resources.ValueKind == JsonValueKind.Array && resources.GetArrayLength() > 0
            ? resources.EnumerateArray().Select(ReadResource)
            : [new UnknownPart($"{ResourcesProperty}: {resources.GetRawText()}")];

    private static IPart ReadResource(JsonElement resource) =>
        resource.ValueKind == JsonValueKind.String
            ? new Resource(resource.ToString())
            : new UnknownPart(resource.GetRawText());

    private interface IPart;

    private sealed record Resource(string Name) : IPart;

    private sealed record UnknownPart(string Text) : IPart;
}

public sealed record KnownRules(IReadOnlyList<string> Resources) : AllowRules;

public sealed record UnknownRules(string Part) : AllowRules;

public sealed record UnreadableRules : AllowRules;
