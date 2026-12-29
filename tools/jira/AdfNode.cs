using System.Text.Json.Serialization;

namespace Tools;

[method: JsonConstructor]
internal readonly record struct AdfNode(
    string Type,
    string? Text = null,
    IReadOnlyList<AdfNode>? Content = null,
    IReadOnlyList<AdfMark>? Marks = null,
    AdfAttributes? Attrs = null,
    int? Version = null)
{
    private const int FormatVersion = 1;

    public static AdfNode Document(IReadOnlyList<AdfNode> blocks) =>
        new AdfNode(NodeType.Doc, Content: blocks, Version: FormatVersion);
}

[method: JsonConstructor]
internal readonly record struct AdfMark(string Type, AdfAttributes? Attrs = null);

internal sealed record AdfAttributes(
    int? Level = null,
    int? Order = null,
    string? Language = null,
    string? LocalId = null,
    string? State = null,
    string? Url = null,
    string? Text = null,
    string? ShortName = null,
    string? Timestamp = null,
    string? Href = null);

internal static class NodeType
{
    public const string Doc = "doc";
    public const string Paragraph = "paragraph";
    public const string Heading = "heading";
    public const string CodeBlock = "codeBlock";
    public const string BulletList = "bulletList";
    public const string OrderedList = "orderedList";
    public const string ListItem = "listItem";
    public const string TaskList = "taskList";
    public const string TaskItem = "taskItem";
    public const string BlockCard = "blockCard";
    public const string Text = "text";
    public const string HardBreak = "hardBreak";
    public const string InlineCard = "inlineCard";
    public const string Mention = "mention";
    public const string Emoji = "emoji";
    public const string Status = "status";
    public const string Date = "date";
    public const string Placeholder = "placeholder";
    public const string MediaInline = "mediaInline";
    public const string InlineExtension = "inlineExtension";
}

internal static class MarkType
{
    public const string Code = "code";
    public const string Link = "link";
}

internal static class TaskState
{
    public const string Todo = "TODO";
    public const string Done = "DONE";
}
