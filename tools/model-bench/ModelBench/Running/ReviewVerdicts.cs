using System.Text.RegularExpressions;

namespace ModelBench.Running;

public static partial class ReviewVerdicts
{
    public static ReviewVerdict FindLast(string text) =>
        text.Split('\n')
            .Reverse()
            .Select(ReadLine)
            .FirstOrDefault(verdict => verdict != ReviewVerdict.Unreadable, ReviewVerdict.Unreadable);

    private static ReviewVerdict ReadLine(string line)
    {
        Match match = VerdictPattern().Match(line);
        return match switch
        {
            { Success: false } => ReviewVerdict.Unreadable,
            _ when match.Groups["not"].Success => ReviewVerdict.NotClean,
            _ => ReviewVerdict.Clean,
        };
    }

    [GeneratedRegex(
        @"\A[\s#*_`-]*verdict[*_`]*:[\s*_`]*(?<not>not[\s*_`]+)?clean(?![a-z0-9])(?![\s*_`,;:./|—–-]*or\b)"
        + @"(?(not)|(?=[\s*_`]*([.,;:!(—–]|\z)|[*_`]*\s[\s*_`]*-))",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex VerdictPattern();
}

public sealed record ReviewPass(string Kind, ReviewVerdict Verdict)
{
    public bool IsFixConfirmed { get; init; }
}

public enum ReviewVerdict
{
    None,
    Clean,
    NotClean,
    Unreadable,
}
