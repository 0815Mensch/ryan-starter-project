namespace ModelBench.Copies;

public static class SpecReviewCases
{
    private static readonly PlantedFiles Specs = new PlantedFiles(FilePrefix: "spec-");

    public static IReadOnlyList<ReviewCase> Of(Ticket ticket) =>
        HasPlanted(ticket) ? Specs.ReadCases(ticket, cleanDiffs: []) : [];

    public static bool HasPlanted(Ticket ticket) => Specs.HasAnyFile(ticket);

    public static bool IsComplete(Ticket ticket) => Specs.IsComplete(ticket);
}
