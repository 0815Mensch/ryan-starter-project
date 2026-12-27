namespace ModelBench.Copies;

public sealed class TemporaryFolder : IDisposable
{
    private const string ResultsFolder = "bench-results";

    private TemporaryFolder(string path) => Path = path;

    public string Path { get; }

    private static string RunnerTemp =>
        System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()), "modelbench");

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

    // A link on the way would lead the deletion out of the runner's folders.
    private static bool IsRunnerFolder(DirectoryInfo folder)
    {
        for (DirectoryInfo current = folder; current.Parent is not null && !IsLink(current); current = current.Parent)
        {
            if (current.Parent.Name == ResultsFolder || current.Parent.FullName == RunnerTemp)
            {
                return true;
            }
        }

        return false;
    }

    // A missing folder has every attribute set.
    private static bool IsLink(FileSystemInfo entry) =>
        entry.Exists && entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    private static void DeleteContents(DirectoryInfo folder)
    {
        foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
        {
            Delete(entry);
        }
    }

    // A link is removed itself: its attributes and what it points at stay as they are.
    private static void Delete(FileSystemInfo entry)
    {
        if (!entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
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
