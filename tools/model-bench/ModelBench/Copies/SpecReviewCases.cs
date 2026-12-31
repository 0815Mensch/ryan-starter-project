using System.Globalization;

namespace ModelBench.Copies;

public static class SpecReviewCases
{
    private const string CleanName = "clean";

    private static readonly int[] PlantedNumbers = [1, 2];

    public static IReadOnlyList<ReviewCase> Of(Ticket ticket) =>
        HasPlanted(ticket)
            ?
            [
                new ReviewCase(CleanName, [], new Planted.None()),
                .. PlantedNumbers.Select(number => ReadPlanted(ticket, number)),
            ]
            : [];

    public static bool HasPlanted(Ticket ticket) => Array.Exists(
        PlantedNumbers,
        number => File.Exists(LocateDiff(ticket, number)) || File.Exists(LocateLineFile(ticket, number)));

    public static bool IsComplete(Ticket ticket) => Array.TrueForAll(
        PlantedNumbers,
        number => File.Exists(LocateDiff(ticket, number)) && ReadLines(ticket, number).Length == 1);

    private static ReviewCase ReadPlanted(Ticket ticket, int number) => new ReviewCase(
        NameOf(number),
        [LocateDiff(ticket, number)],
        new Planted.Defect(ReadLines(ticket, number).Single()));

    private static string NameOf(int number) => $"planted-{number.ToString(CultureInfo.InvariantCulture)}";

    private static string LocateDiff(Ticket ticket, int number) =>
        Path.Combine(ticket.Folder, $"spec-{NameOf(number)}.diff");

    private static string LocateLineFile(Ticket ticket, int number) =>
        Path.Combine(ticket.Folder, $"spec-{NameOf(number)}.md");

    private static string[] ReadLines(Ticket ticket, int number)
    {
        string file = LocateLineFile(ticket, number);
        return File.Exists(file)
            ? [.. File.ReadLines(file).Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim())]
            : [];
    }
}
