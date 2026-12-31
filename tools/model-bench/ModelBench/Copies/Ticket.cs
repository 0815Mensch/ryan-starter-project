using System.Globalization;

namespace ModelBench.Copies;

public sealed record Ticket(string Name, int Tier, string Folder)
{
    public string Text => File.ReadAllText(Path.Combine(Folder, "ticket.md"));

    public string SpecFile => Path.Combine(Folder, "spec.md");

    public string SpecText => File.ReadAllText(SpecFile).ReplaceLineEndings("\n");

    public string StartDiff => Path.Combine(Folder, "start.diff");

    public IEnumerable<string> ExistingStartDiffs => new[] { StartDiff }.Where(File.Exists);

    public string HiddenFolder => Path.Combine(Folder, "hidden");

    public string ReferenceDiff => Path.Combine(Folder, "reference.diff");

    public static string LocateSpecInCopy(string ticketName) => $"specs/{ticketName}/spec.md";

    public static void ThrowIfSpecMissing(IEnumerable<Ticket> tickets)
    {
        string[] missing = [.. tickets.Where(ticket => !File.Exists(ticket.SpecFile)).Select(ticket => ticket.Name)];
        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"There is no approved spec (spec.md) for: {string.Join(", ", missing)}");
        }
    }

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

    private static Ticket ReadFolder(string folder)
    {
        string name = Path.GetFileName(folder);
        bool startsWithTier = int.TryParse(name.Split('-')[0], CultureInfo.InvariantCulture, out int tier);
        return startsWithTier
            ? new Ticket(name, tier, folder)
            : throw new InvalidOperationException($"A ticket folder starts with its tier: {folder}");
    }
}
