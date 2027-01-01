using ModelBench.Copies;

namespace ModelBench.Judging;

public sealed record ScoringBasis(string Ticket, string TicketHash, string Spec, CodeChange Reference, string Rubric)
{
    public const string RubricFile = "judge.md";

    public static string FrameHash { get; } = CodeChange.HashText(
        WritePrompt(
            PromptFrame.Rubric,
            PromptFrame.Ticket,
            PromptFrame.Spec,
            PromptFrame.GroupOf(ShownChange.Frame)));

    public string SpecHash => CodeChange.HashText(Spec);

    public string RubricHash => CodeChange.HashText(Rubric.ReplaceLineEndings("\n"));

    public static ScoringBasis Read(RepositoryFiles files, Ticket ticket, string ticketHash) =>
        new ScoringBasis(
            Ticket: ticket.Name,
            TicketHash: ticketHash,
            Spec: File.Exists(ticket.SpecFile) ? ticket.SpecText : "",
            Reference: CodeChange.Of(File.ReadAllText(ticket.ReferenceDiff)),
            Rubric: files.ReadPrompt(RubricFile));

    public string WritePrompt<T>(string ticketText, ScoringGroup<T> group)
        where T : IScoredText =>
        WritePrompt(Rubric, ticketText, Spec, group);

    public bool Covers(Score score, CodeChange change) =>
        IsOnThisBasis(score) && score.Ticket == Ticket && score.DiffHash == change.Hash;

    private bool IsOnThisBasis(Score score) =>
        score.TicketHash == TicketHash
        && score.SpecHash == SpecHash
        && score.ReferenceHash == Reference.Hash
        && IsByThisJudgeSetup(score);

    private bool IsByThisJudgeSetup(Score score) =>
        score.RubricHash == RubricHash
        && score.FrameHash == FrameHash
        && score.JudgeEffort == JudgeSession.Effort;

    private static string WritePrompt<T>(string rubric, string ticketText, string spec, ScoringGroup<T> group)
        where T : IScoredText =>
        group.WritePrompt(
            opening: [rubric, "# The ticket", ticketText, "# The approved spec", spec],
            writeHeading: letter => $"## Change {letter}");
}
