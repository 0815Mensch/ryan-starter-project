using System.Text.RegularExpressions;

namespace ModelBench.Running;

public static partial class ReviewVerdicts
{
    public static ReviewVerdict Read(string text)
    {
        string lastLine = text.Split('\n').LastOrDefault(line => !EmptyOrFencePattern().IsMatch(line), "");
        Match match = VerdictPattern().Match(lastLine);
        return match switch
        {
            { Success: false } => ReviewVerdict.Unreadable,
            _ when match.Groups["not"].Success => ReviewVerdict.NotClean,
            _ => ReviewVerdict.Clean,
        };
    }

    public static ReviewVerdict FindLast(string text) =>
        text.Split('\n')
            .Reverse()
            .Select(Read)
            .FirstOrDefault(verdict => verdict != ReviewVerdict.Unreadable, ReviewVerdict.Unreadable);

    [GeneratedRegex(
        @"\A[\s#*_`-]*verdict[*_`]*:[\s*_`]*(?<not>not[\s*_`]+)?clean(?![a-z0-9])(?![\s*_`,;:./|—–-]*or\b)"
        + @"(?(not)|(?=[\s*_`]*([.,;:!(—–]|\z)|[*_`]*\s[\s*_`]*-))",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex VerdictPattern();

    [GeneratedRegex(@"\A\s*(```+|~~~+)?\s*\z", RegexOptions.ExplicitCapture)]
    private static partial Regex EmptyOrFencePattern();
}

public sealed record ReviewPass(string Kind, ReviewVerdict Verdict);

public enum ReviewVerdict
{
    None,
    Clean,
    NotClean,
    Unreadable,
}
