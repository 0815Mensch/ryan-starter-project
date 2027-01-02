using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed record SpecScore(
    string Ticket,
    string TicketHash,
    string SpecHash,
    string ApprovedSpecHash,
    string RubricHash,
    string FrameHash,
    string JudgeModel,
    string JudgeEffort,
    string JudgeSession,
    int Points)
{
    public string Reason { get; init; } = "";

    public LaunchSurface? LaunchSurface { get; init; }
}

public sealed record SpecScoringBasis(string Ticket, string TicketHash, ShownSpec Approved, string Rubric)
{
    public static string FrameHash { get; } = CodeChange.HashText(
        WritePrompt(
            PromptFrame.Rubric,
            PromptFrame.Ticket,
            PromptFrame.Marker,
            PromptFrame.GroupOf(PromptFrame.Scored)));

    public static SpecScoringBasis Read(RepositoryFiles files, Ticket ticket, string ticketHash) =>
        new SpecScoringBasis(
            Ticket: ticket.Name,
            TicketHash: ticketHash,
            Approved: ShownSpec.Of(ticket.SpecText),
            Rubric: files.ReadPrompt(SpecJudge.RubricFile));

    public string RubricHash => CodeChange.HashText(Rubric.ReplaceLineEndings("\n"));

    public string WritePrompt<T>(string ticketText, string marker, ScoringGroup<T> group)
        where T : IScoredText =>
        WritePrompt(Rubric, ticketText, marker, group);

    public bool Covers(SpecScore score, ShownSpec spec) =>
        IsOnThisBasis(score) && score.Ticket == Ticket && score.SpecHash == spec.Hash;

    private bool IsOnThisBasis(SpecScore score) =>
        score.TicketHash == TicketHash
        && score.ApprovedSpecHash == Approved.Hash
        && IsByThisJudgeSetup(score);

    private bool IsByThisJudgeSetup(SpecScore score) =>
        score.RubricHash == RubricHash
        && score.FrameHash == FrameHash
        && score.JudgeEffort == JudgeSession.Effort;

    private static string WritePrompt<T>(string rubric, string ticketText, string marker, ScoringGroup<T> group)
        where T : IScoredText =>
        group.WritePrompt(
            opening:
            [
                rubric,
                "# The ticket",
                ticketText,
                PromptFrame.NameStart(work: "spec", marker),
            ],
            writeHeading: letter => PromptFrame.WriteHeading(work: "Spec", letter, marker),
            end: PromptFrame.WriteEnd(marker));
}
