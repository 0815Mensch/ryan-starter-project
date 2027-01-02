using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class HandoffPrompts
{
    public const string NoFindingsBefore = "none, no review came before this one";

    public static string WriteReview(ReviewAsked asked, ReviewerExtras extras)
    {
        string[] parts =
        [
            "Read .claude/skills/review-pass/SKILL.md and follow it.",
            $"Kind: {ReplyLine.NameOf(asked.Kind)}.",
            $"Spec: {asked.Spec}.",
            .. asked.Kind == ReviewKind.Spec ? Array.Empty<string>() : [$"Range: {asked.Range}."],
            .. extras.PushOutput.Length == 0 ? Array.Empty<string>() : [$"Push output: {extras.PushOutput}."],
        ];
        string[] blocks =
        [
            string.Join(' ', parts),
            .. extras.TicketLine.Length == 0 ? Array.Empty<string>() : [extras.TicketLine],
            .. asked.Kind == ReviewKind.Fix ? [$"Findings: {extras.Findings}"] : Array.Empty<string>(),
            .. extras.Approval.Length == 0 ? Array.Empty<string>() : [extras.Approval],
            WriterBrief.NothingMissing,
        ];
        return string.Join("\n\n", blocks);
    }

    public static string WriteCheckResult(CheckGrade check) =>
        $"""
        There was no push. The full check, `sh .githooks/check`, ran on the files under review instead.
        Result: {(check.HasPassed ? "passed" : "failed")}

        {ReviewPrompts.MakePathsRelative(check.Log).TrimEnd()}

        {WriteExitLine(check)}

        """;

    private static string WriteExitLine(CheckGrade check) => $"exit {(check.HasPassed ? 0 : 1)}";

    public static string WriteNext(string brief, ReviewKind kind, string findings) =>
        $"""
        {brief.TrimEnd()}

        A session before you did a part of this work and stopped for a `{ReplyLine.NameOf(kind)}` review. The findings:

        <review>
        {findings}
        </review>

        Handle them as `reviewing-work` says, and go on with the work.
        `../tmp/next.md`, the git log and the files say where it stands.
        """;

    public static string WriteDroppedReview(ReviewKind kind) =>
        $"\nThe `{ReplyLine.NameOf(kind)}` review that session asked for has not run: ask for it again.\n";
}

public sealed record ReviewerExtras(string PushOutput, string Findings)
{
    public string TicketLine { get; init; } = "";

    public string Approval { get; init; } = "";
}
