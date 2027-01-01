using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed record SpecScore(
    string Ticket,
    string TicketHash,
    string SpecHash,
    string ApprovedSpecHash,
    string RubricHash,
    string JudgeModel,
    string JudgeSession,
    int Points)
{
    public LaunchSurface? LaunchSurface { get; init; }
}

public sealed record SpecScoringBasis(string Ticket, string TicketHash, ShownSpec Approved, string Rubric)
{
    public static SpecScoringBasis Read(RepositoryFiles files, Ticket ticket) =>
        new SpecScoringBasis(
            Ticket: ticket.Name,
            TicketHash: RunKey.HashSpecTestTicket(files, ticket),
            Approved: ShownSpec.Of(ticket.SpecText),
            Rubric: files.ReadPrompt(SpecJudge.RubricFile));

    public string RubricHash => CodeChange.HashText(Rubric.ReplaceLineEndings("\n"));

    public bool Covers(SpecScore score, ShownSpec spec) =>
        IsOnThisBasis(score) && score.Ticket == Ticket && score.SpecHash == spec.Hash;

    private bool IsOnThisBasis(SpecScore score) =>
        score.TicketHash == TicketHash
        && score.ApprovedSpecHash == Approved.Hash
        && score.RubricHash == RubricHash;
}
