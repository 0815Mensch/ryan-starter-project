using System.Text.RegularExpressions;

namespace Tools;

internal static partial class JiraInline
{
    private const string SentenceMarks = ".,;:!?'";

    private static readonly Dictionary<char, char> OpeningBrackets =
        new Dictionary<char, char> { [')'] = '(', [']'] = '[', ['}'] = '{' };

    public static AdfNode Text(string text, IReadOnlyList<AdfMark>? marks = null) =>
        new AdfNode(NodeType.Text, Text: text, Marks: marks);

    public static AdfNode Link(string text, string address) => Text(text, [LinkTo(address)]);

    public static List<AdfNode> SplitAddresses(string line)
    {
        List<AdfNode> parts = [];
        int partStart = 0;
        foreach (Match match in Address().Matches(line))
        {
            string address = CutEnd(match.Value);
            if (Uri.TryCreate(address, UriKind.Absolute, out _))
            {
                parts.Add(Text(line[partStart..match.Index]));
                parts.Add(Link(address, address));
                partStart = match.Index + address.Length;
            }
        }

        parts.Add(Text(line[partStart..]));
        return parts.Where(part => part.Text is not "").ToList();
    }

    public static List<AdfNode> SplitMarkup(string line)
    {
        List<AdfNode> parts = [];
        int partStart = 0;
        foreach (Match match in Markup().Matches(line))
        {
            parts.AddRange(SplitAddresses(line[partStart..match.Index]));
            parts.Add(ReadMarkup(match));
            partStart = match.Index + match.Length;
        }

        parts.AddRange(SplitAddresses(line[partStart..]));
        return parts;
    }

    public static List<AdfNode> MergeRuns(IEnumerable<AdfNode> nodes)
    {
        List<AdfNode> runs = [];
        foreach (AdfNode run in nodes.Select(KeepCodeAndLink).Where(run => run.Text is not ""))
        {
            if (runs is [.., AdfNode last] && CanJoin(last, run))
            {
                runs[^1] = last with { Text = last.Text + run.Text };
            }
            else
            {
                runs.Add(run);
            }
        }

        return runs;
    }

    private static AdfNode ReadMarkup(Match match)
    {
        if (match.Groups["code"] is { Success: true } code)
        {
            return Text(code.Value, [new AdfMark(MarkType.Code)]);
        }

        string label = match.Groups["label"].Value;
        AdfMark link = LinkTo(match.Groups["target"].Value);
        return CodeAlone().Match(label) is { Success: true } wrapped
            ? Text(wrapped.Groups["code"].Value, [new AdfMark(MarkType.Code), link])
            : Text(label, [link]);
    }

    private static AdfMark LinkTo(string address) => new AdfMark(MarkType.Link, new AdfAttributes(Href: address));

    private static AdfNode KeepCodeAndLink(AdfNode node)
    {
        List<AdfMark> kept = (node.Marks ?? [])
            .Where(mark => mark.Type is MarkType.Code or MarkType.Link)
            .OrderBy(mark => mark.Type, StringComparer.Ordinal)
            .ToList();
        return node with { Marks = kept.Count > 0 ? kept : null };
    }

    private static bool CanJoin(AdfNode first, AdfNode second) =>
        first.Type == NodeType.Text
        && second.Type == NodeType.Text
        && (first.Marks ?? []).SequenceEqual(second.Marks ?? []);

    private static string CutEnd(string address)
    {
        int length = address.Length;
        while (EndsOutsideAddress(address.AsSpan(0, length)))
        {
            length--;
        }

        return address[..length];
    }

    private static bool EndsOutsideAddress(ReadOnlySpan<char> text)
    {
        char end = text[^1];
        return OpeningBrackets.TryGetValue(end, out char opening)
            ? text.Count(opening) < text.Count(end)
            : SentenceMarks.Contains(end);
    }

    [GeneratedRegex("""https?://[^\s<>"]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    [GeneratedRegex(
        """
        `(?<code>[^`]+)`
        |\[(?<label>(?:[^\[\]]|\[[^\[\]]*\])+)\]
         \((?<target>(?:https?://|mailto:)(?:[^\s()]|\([^\s()]*\))+)\)
        """,
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Markup();

    [GeneratedRegex(@"^`(?<code>[^`]+)`\z")]
    private static partial Regex CodeAlone();
}
