namespace ModelBench.Copies;

internal static class GitHistory
{
    // Settings and hooks start programs, and the others name places outside the copy.
    private static readonly HashSet<string> NeverCopied = new HashSet<string>(
        ["config", "config.worktree", "hooks", "commondir", "worktrees", SessionGit.Marker],
        StringComparer.OrdinalIgnoreCase);

    public static void Replace(string repository, string with)
    {
        DirectoryInfo source = new DirectoryInfo(with);
        bool isLinked = new DirectoryInfo(repository).LinkTarget is not null;
        if (isLinked || !source.Exists || FileSystemEntries.IsLink(source.Attributes))
        {
            return;
        }

        foreach (string file in ListFiles(repository))
        {
            string old = Path.Combine(repository, file);
            File.SetAttributes(old, FileAttributes.Normal); // git writes its objects read-only
            File.Delete(old);
        }

        DeleteFoldersGone(repository, with);

        foreach (string file in ListFiles(with))
        {
            string target = Path.Combine(repository, file);
            Directory.CreateDirectory(Path.Combine(target, ".."));
            File.Copy(Path.Combine(with, file), target);
        }
    }

    private static void DeleteFoldersGone(string repository, string with)
    {
        IEnumerable<string> gone = Directory
            .EnumerateDirectories(repository, "*", FileSystemEntries.EveryPlainFile)
            .Select(folder => Path.GetRelativePath(repository, folder))
            .Where(folder => IsCopied(folder) && !Directory.Exists(Path.Combine(with, folder)))
            .OrderByDescending(folder => folder.Length);
        foreach (string folder in gone.Select(folder => Path.Combine(repository, folder)).ToArray())
        {
            if (!Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
    }

    private static string[] ListFiles(string repository) =>
    [
        .. Directory
            .EnumerateFiles(repository, "*", FileSystemEntries.EveryPlainFile)
            .Select(file => Path.GetRelativePath(repository, file))
            .Where(IsCopied),
    ];

    private static bool IsCopied(string path) =>
        !NeverCopied.Contains(path.Split(Path.DirectorySeparatorChar)[0]) && !WindowsNames.HasAnotherName(path);
}
