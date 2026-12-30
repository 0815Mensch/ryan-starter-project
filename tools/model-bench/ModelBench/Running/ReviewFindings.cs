using System.Text.RegularExpressions;

namespace ModelBench.Running;

public static partial class ReviewFindings
{
    public static IReadOnlyList<Finding> Read(string text) =>
    [
        .. FindingPattern().Matches(text).Select(match => new Finding(
            Enum.Parse<Severity>(match.Groups["severity"].Value, ignoreCase: true),
            match.Groups["text"].Value.Trim())),
    ];

    [GeneratedRegex(
        @"^[ \t*_-]*(findings[*_]*:[*_]*[ \t]*)?(\d+[.)][ \t*_]*)?"
        + @"(?<severity>critical|important|minor)\b[*_]*:?[*_]*[ \t]*(?<text>[^\s*].*)$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex FindingPattern();
}

public sealed record Finding(Severity Severity, string Text);

public enum Severity
{
    Critical,
    Important,
    Minor,
}
