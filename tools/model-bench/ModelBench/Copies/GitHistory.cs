namespace ModelBench.Copies;

internal static class GitHistory
{
    // Settings and hooks start programs, and the others name places outside the copy.
    private static readonly HashSet<string> NeverCopied = new HashSet<string>(
        ["config", "config.worktree", "hooks", "commondir", "worktrees"],
        StringComparer.OrdinalIgnoreCase);

    public static void Replace(string repository, string with)
    {
        DirectoryInfo source = new DirectoryInfo(with);
        if (!source.Exists || FileSystemEntries.IsLink(source.Attributes))
        {
            return;
        }

        foreach (string file in ListFiles(repository))
        {
            string old = Path.Combine(repository, file);
            File.SetAttributes(old, FileAttributes.Normal); // git writes its objects read-only
            File.Delete(old);
        }

        FileSystemEntries.CopyFiles(ListFiles(with), from: with, to: repository);
    }

    private static string[] ListFiles(string repository) =>
    [
        .. FileSystemEntries
            .ListRelativePlainFiles(repository)
            .Where(file => !NeverCopied.Contains(file.Split(Path.DirectorySeparatorChar)[0])),
    ];
}
