using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public static partial class SpecCriteria
{
    public static bool AreKept(string approved, string? written) =>
        written is not null && Read(approved).IsSubsetOf(Read(written));

    private static HashSet<string> Read(string spec) =>
        new HashSet<string>(
            Criterion()
                .Matches(PlanSection().Replace(spec, ""))
                .Select(match => Spaces().Replace(match.Groups["words"].Value, " ").Trim()),
            StringComparer.Ordinal);

    [GeneratedRegex("""^## Plan[ \t\r]*$.*?(?=^##? |\z)""", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex PlanSection();

    // A criterion goes on over blank lines and over lines indented deeper than its box.
    [GeneratedRegex(
        """^(?<indent>[ \t]*)[-*] \[[ xX]\] (?<words>\d+\..*(\n(\k<indent>[ \t]+.*|[ \t\r]*$))*)""",
        RegexOptions.Multiline)]
    private static partial Regex Criterion();

    [GeneratedRegex("""\s+""")]
    private static partial Regex Spaces();
}
