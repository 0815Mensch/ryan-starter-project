using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Tools;

internal sealed class JiraMarkup
{
    private const int OutsideAnyItem = -1;
    private const int MostListLevels = 10;

    private readonly IReadOnlyList<string> _lines;
    private int _next;
    private int _lists;
    private int _tasks;
    private bool _isFenceOpen;
    private int _depth;
    private bool _isTooDeep;

    private JiraMarkup(IReadOnlyList<string> lines) => _lines = lines;

    public static bool TryParse(
        IReadOnlyList<string> lines,
        [NotNullWhen(true)] out AdfNode? document,
        [NotNullWhen(false)] out string? problem)
    {
        JiraMarkup markup = new JiraMarkup(lines);
        List<AdfNode> blocks = markup.ReadBlocks(outerIndent: OutsideAnyItem);
        problem = markup.FindProblem();
        document = problem is null ? AdfNode.Document(blocks) : null;
        return document is not null;
    }

    private string? FindProblem()
    {
        if (_isTooDeep)
        {
            return $"nests lists more than {MostListLevels} deep.";
        }

        return _isFenceOpen ? "has a code block without its closing ```." : null;
    }

    private List<AdfNode> ReadBlocks(int outerIndent)
    {
        List<AdfNode> blocks = [];
        while (Peek(outerIndent) is MarkupLine line)
        {
            blocks.Add(ReadBlock(line, outerIndent));
        }

        return blocks;
    }

    private AdfNode ReadBlock(MarkupLine line, int outerIndent) => line switch
    {
        ItemLine first => ReadAnyList(first, outerIndent),
        FenceLine fence => ReadCodeBlock(fence),
        HeadingLine heading => ReadHeading(heading),
        TextLine text => ReadParagraph(text),
        _ => throw new UnreachableException(),
    };

    private AdfNode ReadAnyList(ItemLine first, int outerIndent)
    {
        if (_depth == MostListLevels)
        {
            _isTooDeep = true;
            _next = _lines.Count;
            return new AdfNode(NodeType.Paragraph);
        }

        _depth++;
        AdfNode list = first.Kind == ListKind.Checkbox ? ReadTaskList(outerIndent) : ReadList(first, outerIndent);
        _depth--;
        return list;
    }

    private MarkupLine? Peek(int outerIndent)
    {
        while (_next < _lines.Count && string.IsNullOrWhiteSpace(_lines[_next]))
        {
            _next++;
        }

        if (_next >= _lines.Count)
        {
            return null;
        }

        MarkupLine line = MarkupLine.Read(_lines[_next]);
        bool endsItem = outerIndent != OutsideAnyItem && line is HeadingLine;
        return line.Indent > outerIndent && !endsItem ? line : null;
    }

    private AdfNode ReadTaskList(int outerIndent)
    {
        _lists++;
        string localId = $"list-{_lists}";
        List<AdfNode> content = [];
        while (Peek(outerIndent) is ItemLine { Kind: ListKind.Checkbox } item)
        {
            content.Add(ReadTask(item));
            if (Peek(item.Indent) is ItemLine { Kind: ListKind.Checkbox } nested)
            {
                content.Add(ReadAnyList(nested, item.Indent));
            }
        }

        return new AdfNode(NodeType.TaskList, Content: content, Attrs: new AdfAttributes(LocalId: localId));
    }

    private AdfNode ReadTask(ItemLine item)
    {
        _next++;
        string state = item.IsTicked ? TaskState.Done : TaskState.Todo;
        _tasks++;
        AdfAttributes attributes = new AdfAttributes(LocalId: $"task-{_tasks}", State: state);
        return new AdfNode(NodeType.TaskItem, Content: ReadRuns(item.Text), Attrs: attributes);
    }

    private AdfNode ReadList(ItemLine first, int outerIndent)
    {
        List<AdfNode> items = [];
        while (Peek(outerIndent) is ItemLine item && item.Kind == first.Kind)
        {
            items.Add(ReadItem(item));
        }

        if (first.Kind == ListKind.Bullet)
        {
            return new AdfNode(NodeType.BulletList, Content: items);
        }

        AdfAttributes? attributes = first.Number == 1 ? null : new AdfAttributes(Order: first.Number);
        return new AdfNode(NodeType.OrderedList, Content: items, Attrs: attributes);
    }

    private AdfNode ReadItem(ItemLine item)
    {
        _next++;
        List<AdfNode> text = item.Text.Length > 0
            ? [new AdfNode(NodeType.Paragraph, Content: ReadRuns(item.Text))]
            : [];
        List<AdfNode> content = [.. text, .. ReadBlocks(outerIndent: item.Indent)];
        List<AdfNode> empty = [new AdfNode(NodeType.Paragraph)];
        return new AdfNode(NodeType.ListItem, Content: content.Count > 0 ? content : empty);
    }

    private AdfNode ReadCodeBlock(FenceLine fence)
    {
        _next++;
        List<string> code = [];
        while (_next < _lines.Count && !ClosesFence(_lines[_next], fence.Ticks))
        {
            code.Add(RemoveIndent(_lines[_next], fence.Indent));
            _next++;
        }

        _isFenceOpen |= _next == _lines.Count;
        _next++;
        string text = string.Join('\n', code);
        return new AdfNode(
            NodeType.CodeBlock,
            Content: text.Length == 0 ? null : [JiraInline.Text(text)],
            Attrs: fence.Language.Length == 0 ? null : new AdfAttributes(Language: fence.Language));
    }

    private AdfNode ReadHeading(HeadingLine heading)
    {
        _next++;
        AdfAttributes attributes = new AdfAttributes(Level: heading.Level);
        return new AdfNode(NodeType.Heading, Content: ReadRuns(heading.Text), Attrs: attributes);
    }

    private AdfNode ReadParagraph(TextLine line)
    {
        _next++;
        return new AdfNode(NodeType.Paragraph, Content: ReadRuns(line.Text));
    }

    private static List<AdfNode>? ReadRuns(string text) =>
        text.Length == 0 ? null : JiraInline.SplitMarkup(text);

    private static bool ClosesFence(string line, int ticks)
    {
        string end = line.Trim();
        return end.Length >= ticks && end.All(character => character == '`');
    }

    private static string RemoveIndent(string line, int indent) =>
        line[Math.Min(indent, line.Length - line.TrimStart().Length)..];
}
