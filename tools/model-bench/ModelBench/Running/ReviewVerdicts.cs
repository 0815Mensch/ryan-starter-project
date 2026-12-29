using System.Text.RegularExpressions;

namespace ModelBench.Running;

public static partial class ReviewVerdicts
{
    public static ReviewVerdict Read(string text)
    {
        string lastLine = text.TrimEnd().Split('\n')[^1];
        Match match = VerdictPattern().Match(lastLine);
        return match switch
        {
            { Success: false } => ReviewVerdict.Unreadable,
            _ when match.Groups["not"].Success => ReviewVerdict.NotClean,
            _ => ReviewVerdict.Clean,
        };
    }

    [GeneratedRegex(
        @"\A[\s#*_`-]*verdict[*_`]*:[\s*_`]*(?<not>not[\s*_`]+)?clean[\s*_`.]*\z",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex VerdictPattern();
}

public enum ReviewVerdict
{
    None,
    Clean,
    NotClean,
    Unreadable,
}
