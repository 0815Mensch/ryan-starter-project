using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Grading;

namespace ModelBench.Running;

public static class ReviewPrompts
{
    public static string WriteReview(RepositoryFiles files, Ticket ticket, CheckGrade check, string diff) =>
        $"""
        {files.ReadPrompt("review.md")}

        <ticket>
        {ticket.Text.TrimEnd()}
        </ticket>

        <spec>
        {ticket.SpecText.TrimEnd()}
        </spec>

        <check result="{(check.HasPassed ? "passed" : "failed")}">
        {MakePathsRelative(check.Log).TrimEnd()}
        </check>

        <change>
        {diff.TrimEnd('\n')}
        </change>
        """;

    public static string WriteFix(ReviewVerdict verdict, string findings)
    {
        string asked = verdict == ReviewVerdict.Clean
            ? "Fix the Minor findings. No further review follows."
            : "Fix the Critical and Important findings.";
        return $"""
            Someone reviewed your work. The review:

            <review>
            {MakePathsRelative(findings).TrimEnd()}
            </review>

            {asked} How to work and how to end is still as the first message says.
            """;
    }

    public static string MakePathsRelative(string text) =>
        Regex.Replace(
            text,
            $@"{Regex.Escape(TemporaryFolder.RunnerTemp)}[\\/][a-z-]+-[0-9a-f]{{32}}[\\/]copy\b",
            ".",
            RegexOptions.None,
            Regex.InfiniteMatchTimeout);
}
