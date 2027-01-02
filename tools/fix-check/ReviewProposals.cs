using System.Text.RegularExpressions;

namespace Tools;

// Reads the reply form of the review-pass skill; whatever does not fit it refuses the whole review.
internal static partial class ReviewProposals
{
    private const string DiffInfo = "diff";
    private const string PathMark = "--- ";
    private const string MinorSeverity = "Minor";

    public static IEnumerable<Proposal> Read(string review)
    {
        List<ReviewPart> parts = SplitAtFences(review.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'));
        int heading = FindHeading(parts);
        ReviewPart[] afterHeading = parts.Skip(heading + 1).ToArray();
        if (!Array.Exists(afterHeading, part => part is ReviewPart.Text text && VerdictLine().IsMatch(text.Line)))
        {
            throw new FormatException("a review has no verdict");
        }

        List<Finding> findings = ReadFindings(afterHeading.TakeWhile(part => !IsAfterFindings(part)));
        return findings.Exists(finding => finding.NeedsBlock && finding.Proposals.Count == 0)
            ? throw new FormatException("a Critical or Important finding has no diff block")
            : findings.SelectMany(finding => finding.Proposals);
    }

    private static bool IsAfterFindings(ReviewPart part) =>
        part is ReviewPart.Text text && LineAfterFindings().IsMatch(text.Line);

    private static int FindHeading(List<ReviewPart> parts)
    {
        int[] headings = Enumerable.Range(0, parts.Count)
            .Where(index => parts[index] is ReviewPart.Text text && FindingsHeading().IsMatch(text.Line))
            .ToArray();
        return headings is [int only]
            ? only
            : throw new FormatException("a review does not have its findings under one heading");
    }

    private static List<Finding> ReadFindings(IEnumerable<ReviewPart> section)
    {
        List<Finding> findings = [];
        foreach (ReviewPart part in section)
        {
            switch (part)
            {
                case ReviewPart.Text text when !NoFindingLine().IsMatch(text.Line):
                    findings.Add(ReadFinding(text.Line));
                    break;
                case ReviewPart.Block { Info: DiffInfo } block:
                    Finding owner = findings.Count > 0
                        ? findings[^1]
                        : throw new FormatException("a diff block stands before any finding");
                    owner.Proposals.Add(ReadProposal(block.Lines));
                    break;
                default:
                    break;
            }
        }

        return findings;
    }

    private static Finding ReadFinding(string line)
    {
        Match match = FindingLine().Match(line);
        return match.Success
            ? new Finding(!match.Groups["severity"].Value.Equals(MinorSeverity, StringComparison.OrdinalIgnoreCase))
            : throw new FormatException($"a line of the findings is no finding: {line.Trim()}");
    }

    private static Proposal ReadProposal(string[] lines)
    {
        string path = lines is [string first, ..] && first.StartsWith(PathMark, StringComparison.Ordinal)
            ? first[PathMark.Length..].Trim()
            : "";
        string[] body = lines.Skip(1).ToArray();
        string[] oldLines = Unmark(body, dropped: '+');
        string[] newLines = Unmark(body, dropped: '-');
        bool isMarked = Array.TrueForAll(body, line => line is "" or [' ' or '-' or '+', ..]);
        bool isReplacement = oldLines.Length > 0 && !oldLines.SequenceEqual(newLines, StringComparer.Ordinal);
        return path.Length > 0 && isMarked && isReplacement
            ? new Proposal(path, OldLines: oldLines, NewLines: newLines)
            : throw new FormatException($"a diff block is malformed: {path}");
    }

    private static string[] Unmark(string[] body, char dropped) =>
        body.Where(line => !line.StartsWith(dropped))
            .Select(line => line.Length > 0 ? line[1..] : "")
            .ToArray();

    private static List<ReviewPart> SplitAtFences(string[] lines)
    {
        List<ReviewPart> parts = [];
        int next = 0;
        while (next < lines.Length)
        {
            Match opening = OpeningFence().Match(lines[next]);
            if (!opening.Success)
            {
                parts.Add(new ReviewPart.Text(lines[next]));
                next++;
                continue;
            }

            string indent = opening.Groups["indent"].Value;
            int end = FindClosing(lines, next, indent + opening.Groups["fence"].Value);
            string[] content = lines[(next + 1)..end].Select(line => Unindent(line, indent)).ToArray();
            parts.Add(new ReviewPart.Block(opening.Groups["info"].Value.Trim(), content));
            next = end + 1;
        }

        return parts;
    }

    // A closing fence has the indentation of its opening one, so an indented context line does not close a block.
    private static int FindClosing(string[] lines, int opening, string fence)
    {
        int end = Array.FindIndex(
            lines,
            opening + 1,
            line => line.StartsWith(fence, StringComparison.Ordinal)
                && line[fence.Length..].TrimEnd().All(character => character == fence[^1]));
        return end >= 0 ? end : throw new FormatException("a code block is not closed");
    }

    private static string Unindent(string line, string indent)
    {
        if (line.Length == 0)
        {
            return "";
        }

        return line.StartsWith(indent, StringComparison.Ordinal)
            ? line[indent.Length..]
            : throw new FormatException("a line of a code block stands left of its fence");
    }

    [GeneratedRegex(@"^(?<indent>[ \t]*)(?<fence>`{3,}|~{3,})(?<info>[^`]*)$")]
    private static partial Regex OpeningFence();

    [GeneratedRegex(@"^[\s#*_]*Findings[*_]*(:[*_]*(\s*none[*_.]*)?)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex FindingsHeading();

    [GeneratedRegex(@"^[\s#*_]*(Branches and loops|Set aside|Not checked|Verdict)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LineAfterFindings();

    [GeneratedRegex(@"^[\s#*_]*Verdict\b", RegexOptions.IgnoreCase)]
    private static partial Regex VerdictLine();

    [GeneratedRegex(@"^\s*([-*]\s+)?([*_]*none[*_.]*)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex NoFindingLine();

    [GeneratedRegex(
        @"^\s*(([-*+]|\d+[.)])\s+)?[*_`\[]*(?<severity>Critical|Important|Minor)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex FindingLine();

    private sealed record Finding(bool NeedsBlock)
    {
        public List<Proposal> Proposals { get; } = [];
    }

    private abstract record ReviewPart
    {
        public sealed record Text(string Line) : ReviewPart;

        public sealed record Block(string Info, string[] Lines) : ReviewPart;
    }
}

internal sealed record Proposal(string Path, string[] OldLines, string[] NewLines);
