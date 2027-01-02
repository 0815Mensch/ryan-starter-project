using System.Globalization;

namespace ModelBench.Copies;

public static class ReviewCases
{
    private static readonly PlantedFiles Changes = new PlantedFiles(FilePrefix: "");

    public static IReadOnlyList<ReviewCase> Of(Ticket ticket) =>
        HasPlanted(ticket)
            ? [.. Changes.ReadCases(ticket, cleanDiffs: [ticket.ReferenceDiff])
                .Select(one => one with { FinalSpecFile = ticket.FinalSpecFile })]
            : [];

    public static bool HasPlanted(Ticket ticket) => Changes.HasFirstDiff(ticket);

    public static bool IsComplete(Ticket ticket) => Changes.IsComplete(ticket);
}

public sealed record ReviewCase(string Name, IReadOnlyList<string> Diffs, Planted Defect)
{
    public string FinalSpecFile { get; init; } = "";

    public void ApplyTo(Workspace copy)
    {
        foreach (string diff in Diffs)
        {
            copy.Apply(diff);
        }
    }
}

public abstract record Planted
{
    public sealed record None : Planted;

    public sealed record Defect(string Line) : Planted;
}

internal sealed record PlantedFiles(string FilePrefix)
{
    private const string CleanName = "clean";

    private static readonly int[] Numbers = [1, 2];

    public IReadOnlyList<ReviewCase> ReadCases(Ticket ticket, IReadOnlyList<string> cleanDiffs) =>
    [
        new ReviewCase(CleanName, cleanDiffs, new Planted.None()),
        .. Numbers.Select(number => ReadPlanted(ticket, number, cleanDiffs)),
    ];

    public bool HasFirstDiff(Ticket ticket) => File.Exists(LocateDiff(ticket, Numbers[0]));

    public bool HasAnyFile(Ticket ticket) => Array.Exists(
        Numbers,
        number => File.Exists(LocateDiff(ticket, number)) || File.Exists(LocateLineFile(ticket, number)));

    public bool IsComplete(Ticket ticket) => Array.TrueForAll(
        Numbers,
        number => File.Exists(LocateDiff(ticket, number)) && ReadLines(ticket, number).Length == 1);

    private ReviewCase ReadPlanted(Ticket ticket, int number, IReadOnlyList<string> cleanDiffs) => new ReviewCase(
        NameOf(number),
        [.. cleanDiffs, LocateDiff(ticket, number)],
        new Planted.Defect(ReadLines(ticket, number).Single()));

    private string LocateDiff(Ticket ticket, int number) =>
        Path.Combine(ticket.Folder, FilePrefix + NameOf(number) + ".diff");

    private string LocateLineFile(Ticket ticket, int number) =>
        Path.Combine(ticket.Folder, FilePrefix + NameOf(number) + ".md");

    private static string NameOf(int number) => $"planted-{number.ToString(CultureInfo.InvariantCulture)}";

    private string[] ReadLines(Ticket ticket, int number)
    {
        string file = LocateLineFile(ticket, number);
        return File.Exists(file)
            ? [.. File.ReadLines(file).Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim())]
            : [];
    }
}
