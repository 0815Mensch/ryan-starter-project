using System.Globalization;

namespace ModelBench.Copies;

public sealed record Ticket(string Name, int Tier, string Folder)
{
    private const string FinalSpecName = "final-spec.md";

    public string Text => File.ReadAllText(Path.Combine(Folder, "ticket.md"));

    public string SpecName { get; private init; } = "spec.md";

    public string SpecFile => Path.Combine(Folder, SpecName);

    public string SpecText => File.ReadAllText(SpecFile).ReplaceLineEndings("\n");

    public string FinalSpecFile => Path.Combine(Folder, FinalSpecName);

    public string StartDiff => Path.Combine(Folder, "start.diff");

    public IEnumerable<string> ExistingStartDiffs => new[] { StartDiff }.Where(File.Exists);

    public string HiddenFolder => Path.Combine(Folder, "hidden");

    public string ReferenceDiff => Path.Combine(Folder, "reference.diff");

    public static string LocateSpecInCopy(string ticketName) => $"specs/{ticketName}/spec.md";

    public Ticket ShowingFinalSpec() => this with { SpecName = FinalSpecName };

    public static void ThrowIfSpecMissing(IEnumerable<Ticket> tickets) =>
        ThrowIfMissing(tickets, ticket => ticket.SpecFile, "approved spec (spec.md)");

    public static void ThrowIfFinalSpecMissing(IEnumerable<Ticket> tickets) =>
        ThrowIfMissing(tickets, ticket => ticket.FinalSpecFile, $"finalized spec ({FinalSpecName})");

    public static IReadOnlyList<Ticket> ReadAll(string benchFolder)
    {
        IEnumerable<string> folders = Directory.EnumerateDirectories(Path.Combine(benchFolder, "tickets"));
        return [.. folders.Order(StringComparer.Ordinal).Select(ReadFolder)];
    }

    public static Ticket[] Find(IReadOnlyList<string> names, string benchFolder)
    {
        IReadOnlyList<Ticket> tickets = ReadAll(benchFolder);
        return
        [
            .. names.Select(name => tickets.FirstOrDefault(ticket => ticket.Name == name)
                ?? throw new FormatException(
                    $"--ticket needs one of: {string.Join(", ", tickets.Select(ticket => ticket.Name))}")),
        ];
    }

    private static void ThrowIfMissing(IEnumerable<Ticket> tickets, Func<Ticket, string> file, string what)
    {
        string[] missing = [.. tickets.Where(ticket => !File.Exists(file(ticket))).Select(ticket => ticket.Name)];
        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"There is no {what} for: {string.Join(", ", missing)}");
        }
    }

    private static Ticket ReadFolder(string folder)
    {
        string name = Path.GetFileName(folder);
        bool startsWithTier = int.TryParse(name.Split('-')[0], CultureInfo.InvariantCulture, out int tier);
        return startsWithTier
            ? new Ticket(name, tier, folder)
            : throw new InvalidOperationException($"A ticket folder starts with its tier: {folder}");
    }
}
