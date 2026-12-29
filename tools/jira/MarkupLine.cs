using System.Globalization;
using System.Text.RegularExpressions;

namespace Tools;

internal abstract partial record MarkupLine(int Indent)
{
    public static MarkupLine Read(string line)
    {
        string content = line.Trim();
        int indent = line.Length - line.TrimStart().Length;
        if (Fence().Match(content) is { Success: true } fence)
        {
            return new FenceLine(indent, fence.Groups["fence"].Length, fence.Groups["language"].Value);
        }

        if (Heading().Match(content) is { Success: true } heading)
        {
            return new HeadingLine(indent, heading.Groups["level"].Length, heading.Groups["text"].Value);
        }

        return Item().Match(content) is { Success: true } item
            ? ReadItem(indent, item)
            : new TextLine(indent, content);
    }

    private static ItemLine ReadItem(int indent, Match item)
    {
        string text = item.Groups["text"].Value;
        Group number = item.Groups["number"];
        Group tick = item.Groups["tick"];
        if (number.Success)
        {
            int first = int.Parse(number.Value, CultureInfo.InvariantCulture);
            return new ItemLine(indent, ListKind.Numbered, first, IsTicked: false, text);
        }

        ListKind kind = tick.Success ? ListKind.Checkbox : ListKind.Bullet;
        return new ItemLine(indent, kind, Number: 0, IsTicked: tick.Value is "x" or "X", text);
    }

    [GeneratedRegex(@"^(?<fence>`{3,})\s*(?<language>[^`]*)\z")]
    private static partial Regex Fence();

    [GeneratedRegex(@"^(?<level>#{1,6})(?:\s+(?<text>.*))?\z")]
    private static partial Regex Heading();

    [GeneratedRegex(
        @"^(?:(?<bullet>[-*])(?:\s+\[(?<tick>[ xX])\](?=\s|\z))?|(?<number>[0-9]{1,9})[.)])(?:\s+|\z)(?<text>.*)\z")]
    private static partial Regex Item();
}

internal sealed record FenceLine(int Indent, int Ticks, string Language) : MarkupLine(Indent);

internal sealed record HeadingLine(int Indent, int Level, string Text) : MarkupLine(Indent);

internal sealed record ItemLine(int Indent, ListKind Kind, int Number, bool IsTicked, string Text)
    : MarkupLine(Indent);

internal sealed record TextLine(int Indent, string Text) : MarkupLine(Indent);

internal enum ListKind
{
    Bullet,
    Numbered,
    Checkbox,
}
