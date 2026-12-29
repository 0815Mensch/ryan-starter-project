using System.Globalization;
using System.Text;

namespace Tools;

internal static class JiraText
{
    private const int FewestTicks = 3;
    private const int ZeroWidthJoiner = 0x200D;
    private const string NestedTaskPadding = "  ";

    private static readonly long EarliestMillisecond = DateTimeOffset.MinValue.ToUnixTimeMilliseconds();
    private static readonly long LatestMillisecond = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

    private static readonly HashSet<string> InlineTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        NodeType.Text,
        NodeType.HardBreak,
        NodeType.InlineCard,
        NodeType.Mention,
        NodeType.Emoji,
        NodeType.Status,
        NodeType.Date,
        NodeType.Placeholder,
        NodeType.MediaInline,
        NodeType.InlineExtension,
    };

    public static IReadOnlyList<string> Render(IEnumerable<AdfNode> blocks) => blocks.SelectMany(RenderBlock).ToList();

    public static string RemoveUnprintable(string line) => string.Concat(line.EnumerateRunes().Where(IsPrintable));

    private static bool IsPrintable(Rune character) =>
        character.Value is '\t' or ZeroWidthJoiner
        || Rune.GetUnicodeCategory(character) is not
            (UnicodeCategory.Control
            or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator);

    private static IEnumerable<string> RenderBlock(AdfNode block) => block.Type switch
    {
        NodeType.Paragraph => SplitLines(RenderRuns(block)),
        NodeType.Heading => [$"{new string('#', block.Attrs?.Level ?? 1)} {JoinLines(RenderRuns(block))}"],
        NodeType.CodeBlock => RenderCode(block),
        NodeType.BulletList => Children(block).SelectMany(item => RenderItem("-", item)),
        NodeType.OrderedList => RenderNumbered(block),
        NodeType.TaskList => RenderTasks(block),
        NodeType.BlockCard when block.Attrs?.Url is string address => [address],
        _ => RenderOther(block),
    };

    private static IEnumerable<string> RenderCode(AdfNode block)
    {
        string code = string.Concat(Children(block).Select(child => child.Text));
        string[] lines = code.Length == 0 ? [] : SplitLines(code);
        int longestTicks = lines
            .Select(line => line.Trim())
            .Where(line => line.All(character => character == '`'))
            .Select(line => line.Length)
            .DefaultIfEmpty(0)
            .Max();
        string fence = new string('`', Math.Max(FewestTicks, longestTicks + 1));
        return [fence + block.Attrs?.Language, .. lines, fence];
    }

    private static IEnumerable<string> RenderNumbered(AdfNode list)
    {
        int first = list.Attrs?.Order ?? 1;
        return Children(list).SelectMany((item, index) => RenderItem($"{first + index}.", item));
    }

    private static List<string> RenderItem(string marker, AdfNode item)
    {
        IReadOnlyList<AdfNode> children = Children(item);
        IReadOnlyList<string> lines = Render(children);
        bool startsWithText = children is [{ Type: NodeType.Paragraph }, ..];
        string first = startsWithText ? $"{marker} {lines[0]}" : marker;
        string padding = new string(' ', marker.Length + 1);
        return [first, .. lines.Skip(startsWithText ? 1 : 0).Select(line => padding + line)];
    }

    private static IEnumerable<string> RenderTasks(AdfNode list) => Children(list).SelectMany(RenderTask);

    private static IEnumerable<string> RenderTask(AdfNode task) => task.Type switch
    {
        NodeType.TaskList => RenderTasks(task).Select(line => NestedTaskPadding + line),
        NodeType.TaskItem => [RenderCheckbox(task)],
        _ => RenderBlock(task),
    };

    private static string RenderCheckbox(AdfNode task)
    {
        string tick = task.Attrs?.State == TaskState.Done ? "x" : " ";
        return $"- [{tick}] {JoinLines(RenderRuns(task))}";
    }

    private static IEnumerable<string> RenderOther(AdfNode block)
    {
        IReadOnlyList<AdfNode> children = Children(block);
        IEnumerable<string> text = children.Any(child => InlineTypes.Contains(child.Type))
            ? SplitLines(RenderRuns(block))
            : Render(children);
        return [$"[{block.Type}]", .. text];
    }

    private static string RenderRuns(AdfNode block) => string.Concat(Children(block).Select(RenderRun));

    private static string RenderRun(AdfNode run) => run.Type switch
    {
        NodeType.Text => RenderText(run),
        NodeType.HardBreak => "\n",
        NodeType.Date => RenderDate(run),
        _ => run.Attrs?.Text ?? run.Attrs?.ShortName ?? run.Attrs?.Url ?? $"[{run.Type}]",
    };

    private static string RenderText(AdfNode run)
    {
        string text = run.Text ?? "";
        IReadOnlyList<AdfMark> marks = run.Marks ?? [];
        bool isCode = marks.Any(mark => mark.Type == MarkType.Code);
        string shown = isCode ? $"`{text}`" : text;
        string? address = marks.FirstOrDefault(mark => mark.Type == MarkType.Link).Attrs?.Href;
        bool isPlain = address is null || (!isCode && address == text);
        return isPlain ? shown : $"[{shown}]({address})";
    }

    private static string RenderDate(AdfNode date)
    {
        bool isNumber = long.TryParse(date.Attrs?.Timestamp, CultureInfo.InvariantCulture, out long milliseconds);
        return isNumber && milliseconds >= EarliestMillisecond && milliseconds <= LatestMillisecond
            ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : $"[{date.Type}]";
    }

    private static IReadOnlyList<AdfNode> Children(AdfNode node) => node.Content ?? [];

    private static string[] SplitLines(string text) => text.ReplaceLineEndings("\n").Split('\n');

    private static string JoinLines(string text) => text.ReplaceLineEndings(" ");
}
