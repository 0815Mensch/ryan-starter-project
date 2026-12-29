using System.Text.Json;

namespace Tools;

internal static class JiraRoundTrip
{
    public static string? FindFirstLineLost(AdfNode description)
    {
        IReadOnlyList<AdfNode> blocks = description.Content ?? [];
        if (Survives(blocks))
        {
            return null;
        }

        int length = Enumerable.Range(1, blocks.Count).First(count => !Survives(blocks.Take(count).ToList()));
        return Print([blocks[length - 1]])[0];
    }

    private static bool Survives(IReadOnlyList<AdfNode> blocks) =>
        JiraMarkup.TryParse(Print(blocks), out AdfNode? written, out _)
        && Serialize(written.Value.Content) == Serialize(blocks);

    private static List<string> Print(IReadOnlyList<AdfNode> blocks) =>
        JiraText.Render(blocks).Select(JiraText.RemoveUnprintable).ToList();

    private static string Serialize(IReadOnlyList<AdfNode>? blocks) => JsonSerializer.Serialize(Normalize(blocks));

    private static List<AdfNode> Normalize(IReadOnlyList<AdfNode>? nodes) => (nodes ?? [])
        .Select(node => NormalizeNode(ReplaceSmartContent(node)))
        .Where(node => node is not { Type: NodeType.Paragraph, Content: [] })
        .ToList();

    private static AdfNode ReplaceSmartContent(AdfNode node) => node.Type switch
    {
        NodeType.InlineCard when node.Attrs?.Url is string url => JiraInline.Link(url, url),
        NodeType.BlockCard when node.Attrs?.Url is string url =>
            new AdfNode(NodeType.Paragraph, Content: [JiraInline.Link(url, url)]),
        NodeType.Emoji when (node.Attrs?.Text ?? node.Attrs?.ShortName) is string emoji => JiraInline.Text(emoji),
        _ => node,
    };

    private static AdfNode NormalizeNode(AdfNode node)
    {
        bool holdsRuns = node.Type is NodeType.Paragraph or NodeType.Heading or NodeType.TaskItem;
        return node with
        {
            Content = holdsRuns ? NormalizeRuns(node.Content) : Normalize(node.Content),
            Attrs = Reduce(node.Attrs),
            Marks = null,
        };
    }

    private static AdfAttributes? Reduce(AdfAttributes? attributes)
    {
        AdfAttributes reduced = new AdfAttributes(
            Level: attributes?.Level,
            Order: attributes?.Order is 1 ? null : attributes?.Order,
            Language: attributes?.Language is "" ? null : attributes?.Language,
            State: attributes?.State);
        return reduced == new AdfAttributes() ? null : reduced;
    }

    private static List<AdfNode> NormalizeRuns(IReadOnlyList<AdfNode>? content)
    {
        IEnumerable<AdfNode> replaced = (content ?? []).Select(ReplaceSmartContent);
        List<AdfNode> runs = JiraInline.MergeRuns(JiraInline.MergeRuns(replaced).SelectMany(LinkAddresses));
        if (runs is [{ Text: string start } first, ..])
        {
            runs[0] = first with { Text = start.TrimStart() };
        }

        if (runs is [.., { Text: string end } last])
        {
            runs[^1] = last with { Text = end.TrimEnd() };
        }

        return runs.Where(run => run.Text is not "").ToList();
    }

    private static List<AdfNode> LinkAddresses(AdfNode run) =>
        run is { Type: NodeType.Text, Marks: null, Text: string text } ? JiraInline.SplitAddresses(text) : [run];
}
