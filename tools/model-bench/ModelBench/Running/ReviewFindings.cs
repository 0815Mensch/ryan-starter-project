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

    public static bool HasMinor(string text) =>
        Read(text).Any(found => found.Severity == Severity.Minor && !NoFindingPattern().IsMatch(found.Text));

    [GeneratedRegex(@"^\W*(findings\W*)?none\W*$", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex NoFindingPattern();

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
