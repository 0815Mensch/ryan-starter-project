namespace ModelBench.Copies;

public static class SessionGit
{
    public const string Marker = "of-the-session";

    private const string FolderName = "session.git";

    public static string Create(Workspace workspace)
    {
        string folder = Locate(workspace);
        if (!Directory.Exists(folder))
        {
            CopyWhole(source: workspace.GitFolder, target: folder);
        }

        File.WriteAllText(Path.Combine(folder, Marker), "");
        return folder;
    }

    public static void HandIn(Workspace workspace)
    {
        if (Directory.Exists(Locate(workspace)))
        {
            GitHistory.Replace(Locate(workspace), with: workspace.GitFolder);
        }
    }

    public static void HandBack(Workspace workspace) =>
        GitHistory.Replace(workspace.GitFolder, with: Locate(workspace));

    public static string Locate(Workspace workspace) => Path.Combine(workspace.WorkFolder, FolderName);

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
