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

        <check result="{(check.HasPassed ? "passed" : "failed")}">
        {check.Log.TrimEnd()}
        </check>

        <change>
        {diff.TrimEnd('\n')}
        </change>
        """;

    public static string WriteFix(string findings) =>
        $"""
        Someone reviewed your work. The review:

        <review>
        {findings.TrimEnd()}
        </review>

        Fix the Critical and Important findings. How to work and how to end is still as the first message says.
        """;
}
