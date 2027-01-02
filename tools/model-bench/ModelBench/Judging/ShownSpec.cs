using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public sealed partial record ShownSpec(string Text, string Hash) : IScoredText
{
    public bool IsTooLong { get; private init; }

    public static ShownSpec Of(string spec)
    {
        if (ScoredSize.IsTooLong(spec))
        {
            return new ShownSpec(Text: "", Hash: CodeChange.HashText(spec)) { IsTooLong = true };
        }

        string text = LeaveOutDesignSlicesAndPlan(spec);
        return new ShownSpec(Text: text, Hash: CodeChange.HashText(text));
    }

    public static string LeaveOutDesignSlicesAndPlan(string spec) =>
        string.Join('\n', ListShownLines(spec.ReplaceLineEndings("\n").Split('\n'))).TrimEnd();

    private static IEnumerable<string> ListShownLines(IEnumerable<string> lines)
    {
        string openFence = "";
        bool isHidden = false;
        foreach (string line in lines)
        {
            if (openFence.Length == 0 && PartHeading().IsMatch(line))
            {
                isHidden = HiddenHeading().IsMatch(line);
            }

            openFence = FollowFence(openFence, line);
            if (!isHidden)
            {
                yield return line;
            }
        }
    }

    private static string FollowFence(string openFence, string line)
    {
        Match found = Fence().Match(line);
        string mark = found.Groups["mark"].Value;
        if (openFence.Length == 0)
        {
            return mark;
        }

        bool closes = mark.StartsWith(openFence, StringComparison.Ordinal)
            && string.IsNullOrWhiteSpace(found.Groups["rest"].Value);
        return closes ? "" : openFence;
    }

    [GeneratedRegex("""^ {0,3}#{1,2}([ \t]|$)""")]
    private static partial Regex PartHeading();

    [GeneratedRegex("""^ {0,3}##[ \t]+(Design|Slices|Plan)(?![\w-])""", RegexOptions.IgnoreCase)]
    private static partial Regex HiddenHeading();

    [GeneratedRegex("""^[ \t]*((?<mark>`{3,})(?<rest>[^`]*)|(?<mark>~{3,})(?<rest>.*))$""")]
    private static partial Regex Fence();
}
