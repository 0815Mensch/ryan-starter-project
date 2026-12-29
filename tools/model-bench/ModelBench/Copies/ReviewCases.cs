using System.Globalization;

namespace ModelBench.Copies;

/// <summary>The fixed changes a reviewer gets: the reference, and the reference with one planted defect.</summary>
public static class ReviewCases
{
    private const string CleanName = "clean";

    private static readonly int[] PlantedNumbers = [1, 2];

    public static IReadOnlyList<ReviewCase> Of(Ticket ticket) =>
        HasPlanted(ticket)
            ?
            [
                new ReviewCase(CleanName, [ticket.ReferenceDiff], new Planted.None()),
                .. PlantedNumbers.Select(number => ReadPlanted(ticket, number)),
            ]
            : [];

    public static bool HasPlanted(Ticket ticket) => File.Exists(LocateDiff(ticket, PlantedNumbers[0]));

    /// <summary>True if both planted changes are there, each with its one line.</summary>
    public static bool IsComplete(Ticket ticket) => Array.TrueForAll(
        PlantedNumbers,
        number => File.Exists(LocateDiff(ticket, number)) && ReadLines(ticket, number).Length == 1);

    private static ReviewCase ReadPlanted(Ticket ticket, int number) => new ReviewCase(
        NameOf(number),
        [ticket.ReferenceDiff, LocateDiff(ticket, number)],
        new Planted.Defect(ReadLines(ticket, number).Single()));

    private static string NameOf(int number) => $"planted-{number.ToString(CultureInfo.InvariantCulture)}";

    private static string LocateDiff(Ticket ticket, int number) =>
        Path.Combine(ticket.Folder, NameOf(number) + ".diff");

    private static string[] ReadLines(Ticket ticket, int number)
    {
        string file = Path.Combine(ticket.Folder, NameOf(number) + ".md");
        return File.Exists(file)
            ? [.. File.ReadLines(file).Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim())]
            : [];
    }
}

public sealed record ReviewCase(string Name, IReadOnlyList<string> Diffs, Planted Defect);

public abstract record Planted
{
    public sealed record None : Planted;

    public sealed record Defect(string Line) : Planted;
}
