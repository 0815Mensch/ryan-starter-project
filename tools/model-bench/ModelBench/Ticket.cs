using System.Globalization;

namespace ModelBench;

public sealed record Ticket(string Name, int Tier, string Folder)
{
    private const int HighestTier = 5;

    public string? StartDiff
    {
        get
        {
            var path = Path.Combine(Folder, "start.diff");
            return File.Exists(path) ? path : null;
        }
    }

    public static Ticket Read(string folder)
    {
        var full = Path.GetFullPath(folder);
        var name = Path.GetFileName(full);
        var text = Path.Combine(full, "ticket.md");
        if (!File.Exists(text))
        {
            throw new FileNotFoundException($"The ticket {name} has no ticket.md.", text);
        }

        return new Ticket(name, ReadTier(name), full);
    }

    private static int ReadTier(string name)
    {
        var number = name.Split('-')[0];
        var isTier = int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var tier)
            && tier is >= 1 and <= HighestTier;
        return isTier ? tier : throw new FormatException($"The ticket folder {name} does not start with a tier.");
    }
}
