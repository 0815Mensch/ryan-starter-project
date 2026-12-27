namespace ModelBench.Copies;

public sealed class TemporaryFolder : IDisposable
{
    private const string ResultsFolder = "bench-results";

    private const string RunnerFolder = "modelbench";

    private TemporaryFolder(string path) => Path = path;

    public string Path { get; }

    public static TemporaryFolder Create(string label)
    {
        string path = System.IO.Path.Combine(RunnerTemp, $"{label}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new TemporaryFolder(path);
    }

    public static void Empty(string path)
    {
        DirectoryInfo folder = new DirectoryInfo(System.IO.Path.GetFullPath(path));
        if (!IsRunnerFolder(folder))
        {
            throw new InvalidOperationException($"Not emptied, not a folder of the runner: {folder.FullName}");
        }

        DeleteContents(folder);
    }

    public void Dispose()
    {
        DirectoryInfo folder = new DirectoryInfo(Path);
        if (folder.Exists)
        {
            Delete(folder);
        }
    }

    private static string RunnerTemp =>
        System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()), RunnerFolder);

    private static bool IsRunnerFolder(DirectoryInfo folder) =>
        ListWithParents(folder)
            .TakeWhile(current => !IsLink(current))
            .Any(current => current.Parent is { Name: ResultsFolder } || current.Parent?.FullName == RunnerTemp);

    private static IEnumerable<DirectoryInfo> ListWithParents(DirectoryInfo folder)
    {
        for (DirectoryInfo? current = folder; current is not null; current = current.Parent)
        {
            yield return current;
        }
    }

    // A missing folder has every attribute set.
    private static bool IsLink(FileSystemInfo entry) => entry.Exists && HasLinkAttribute(entry);

    private static bool HasLinkAttribute(FileSystemInfo entry) =>
        entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    private static void DeleteContents(DirectoryInfo folder)
    {
        foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
        {
            Delete(entry);
        }
    }

    private static void Delete(FileSystemInfo entry)
    {
        if (!HasLinkAttribute(entry))
        {
            entry.Attributes = FileAttributes.Normal; // git writes its objects read-only
            if (entry is DirectoryInfo folder)
            {
                DeleteContents(folder);
            }
        }

        entry.Delete();
    }
}
