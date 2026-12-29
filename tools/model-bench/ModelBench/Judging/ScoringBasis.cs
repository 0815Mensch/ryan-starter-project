using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Judging;

public sealed record ScoringBasis(string Ticket, string TicketHash, CodeChange Reference, string Rubric)
{
    public const string RubricFile = "judge.md";

    public string RubricHash => CodeChange.HashText(Rubric.ReplaceLineEndings("\n"));

    public static ScoringBasis Read(RepositoryFiles files, Ticket ticket) =>
        new ScoringBasis(
            Ticket: ticket.Name,
            TicketHash: RunKey.HashTicket(files, ticket),
            Reference: CodeChange.Of(File.ReadAllText(ticket.ReferenceDiff)),
            Rubric: files.ReadPrompt(RubricFile));

    public bool Covers(Score score, CodeChange change) =>
        IsOnThisBasis(score) && score.Ticket == Ticket && score.DiffHash == change.Hash;

    private bool IsOnThisBasis(Score score) =>
        score.TicketHash == TicketHash && score.ReferenceHash == Reference.Hash && score.RubricHash == RubricHash;
}
