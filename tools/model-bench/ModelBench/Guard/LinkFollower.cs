namespace ModelBench.Guard;

public static class LinkFollower
{
    private const int MostLinks = 40;

    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    public static string Follow(string path)
    {
        string followed = Path.GetPathRoot(path) ?? "";
        Stack<string> partsLeft = new Stack<string>();
        PushParts(path, partsLeft);
        int linksLeft = MostLinks;
        while (partsLeft.TryPop(out string? part))
        {
            string next = Enter(followed, part);
            string target = linksLeft > 0 ? ReadLink(next) : "";
            if (target.Length == 0)
            {
                followed = next;
                continue;
            }

            if (ShellPath.IsOnServer(target))
            {
                return target;
            }

            linksLeft--;
            followed = Path.IsPathRooted(target) ? Path.GetPathRoot(target) ?? "" : followed;
            PushParts(target, partsLeft);
        }

        return followed;
    }

    private static void PushParts(string path, Stack<string> partsLeft)
    {
        string belowRoot = path[(Path.GetPathRoot(path) ?? "").Length..];
        foreach (string part in belowRoot.Split(Separators, StringSplitOptions.RemoveEmptyEntries).Reverse())
        {
            partsLeft.Push(part);
        }
    }

    private static string Enter(string folder, string part) => part switch
    {
        "." => folder,
        ".." => Path.GetDirectoryName(folder) ?? folder,
        _ => Path.Combine(folder, part),
    };

    private static string ReadLink(string path)
    {
        try
        {
            return new DirectoryInfo(path).LinkTarget ?? "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }
}
