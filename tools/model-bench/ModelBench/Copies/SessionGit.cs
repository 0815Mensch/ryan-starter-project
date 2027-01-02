namespace ModelBench.Copies;

// The .git a session of a copy with skills writes: git renames over its settings there, and nothing outside reads them.
public static class SessionGit
{
    public const string Marker = "of-the-session";

    private const string FolderName = "session.git";

    public static string Create(Workspace workspace)
    {
        string folder = Locate(workspace);
        if (!Directory.Exists(folder))
        {
            CopyWhole(source: LocateOutside(workspace), target: folder);
        }

        File.WriteAllText(Path.Combine(folder, Marker), "");
        return folder;
    }

    public static void HandIn(Workspace workspace)
    {
        if (Directory.Exists(Locate(workspace)))
        {
            GitHistory.Replace(Locate(workspace), with: LocateOutside(workspace));
        }
    }

    public static void HandBack(Workspace workspace) =>
        GitHistory.Replace(LocateOutside(workspace), with: Locate(workspace));

    private static string Locate(Workspace workspace) => Path.Combine(workspace.WorkFolder, FolderName);

    private static string LocateOutside(Workspace workspace) => Path.Combine(workspace.Root, ".git");

    private static void CopyWhole(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string folder in Directory.EnumerateDirectories(source, "*", FileSystemEntries.EveryPlainFile))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, folder)));
        }

        foreach (string file in Directory.EnumerateFiles(source, "*", FileSystemEntries.EveryPlainFile))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
        }
    }
}
