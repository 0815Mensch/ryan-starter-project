using ModelBench.Copies;

namespace ModelBench.Judging;

public sealed record ScoringBasis(string Ticket, string TicketHash, string Spec, CodeChange Reference, string Rubric)
{
    public const string RubricFile = "judge.md";

    public string SpecHash => CodeChange.HashText(Spec);

    public string RubricHash => CodeChange.HashText(Rubric.ReplaceLineEndings("\n"));

    public static ScoringBasis Read(RepositoryFiles files, Ticket ticket, string ticketHash) =>
        new ScoringBasis(
            Ticket: ticket.Name,
            TicketHash: ticketHash,
            // The report also reads the basis of a ticket whose spec is not written yet.
            Spec: File.Exists(ticket.SpecFile) ? ticket.SpecText : "",
            Reference: CodeChange.Of(File.ReadAllText(ticket.ReferenceDiff)),
            Rubric: files.ReadPrompt(RubricFile));

    public bool Covers(Score score, CodeChange change) =>
        IsOnThisBasis(score) && score.Ticket == Ticket && score.DiffHash == change.Hash;

    private bool IsOnThisBasis(Score score) =>
        score.TicketHash == TicketHash
        && score.SpecHash == SpecHash
        && score.ReferenceHash == Reference.Hash
        && score.RubricHash == RubricHash;
}
