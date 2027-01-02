using ModelBench.Sandbox;

namespace ModelBench.Copies;

public sealed class TemporaryFolder : IDisposable
{
    private const string ResultsFolder = "bench-results";

    private const string RunnerFolder = "modelbench";

    private const string PrivateSuffix = ".private";

    private TemporaryFolder(string path) => Path = path;

    public static string RunnerTemp =>
        System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()), RunnerFolder);

    public string Path { get; }

    public static TemporaryFolder Create(string label)
    {
        string path = System.IO.Path.Combine(RunnerTemp, $"{label}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new TemporaryFolder(path);
    }

    public static string LocatePrivate(string path) => path + PrivateSuffix;

    public static string LocateOwnerOf(string path) =>
        FileSystemEntries.ListWithParents(new DirectoryInfo(path))
            .FirstOrDefault(folder => folder.Parent?.FullName == RunnerTemp)
            ?.FullName
        ?? path;

    public static void Empty(string path)
    {
        DirectoryInfo folder = new DirectoryInfo(System.IO.Path.GetFullPath(path));
        if (!IsRunnerFolder(folder))
        {
            throw new InvalidOperationException($"Not emptied, not a folder of the runner: {folder.FullName}");
        }

        string owner = LocateOwnerOf(folder.FullName);
        IReadOnlyList<string> sandboxes = SandboxRecords.List(owner);
        if (sandboxes.Count > 0)
        {
            throw new SandboxLeftException(
                SandboxRecords.Describe(owner, sandboxes[0], "an earlier try failed or was cut short."));
        }

        DeleteContents(new DirectoryInfo(WindowsNames.TakeLiterally(folder.FullName)));
        DeleteIfThere(LocatePrivate(folder.FullName));
    }

    public void Dispose()
    {
        DeleteIfThere(LocatePrivate(Path));
        if (Directory.Exists(Path) && SandboxRecords.List(Path).Count == 0)
        {
            DeleteIfThere(Path);
        }
    }

    private static bool IsRunnerFolder(DirectoryInfo folder) =>
        FileSystemEntries.ListWithParents(folder)
            .TakeWhile(current => !IsExistingLink(current))
            .Any(current => current.Parent is { Name: ResultsFolder } || current.Parent?.FullName == RunnerTemp);

    // A missing folder has every attribute set.
    private static bool IsExistingLink(FileSystemInfo entry) =>
        entry.Exists && FileSystemEntries.IsLink(entry.Attributes);

    private static void DeleteIfThere(string path)
    {
        DirectoryInfo folder = new DirectoryInfo(WindowsNames.TakeLiterally(path));
        if (folder.Exists)
        {
            Delete(folder);
        }
    }

    private static void DeleteContents(DirectoryInfo folder)
    {
        foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
        {
            Delete(entry);
        }
    }

    private static void Delete(FileSystemInfo entry)
    {
        if (!FileSystemEntries.IsLink(entry.Attributes))
        {
            entry.Attributes = FileAttributes.Normal; // git writes its objects read-only
            if (entry is DirectoryInfo folder)
            {
                OpenToUser(folder);
                DeleteContents(folder);
            }
        }

        entry.Delete();
    }

    private static void OpenToUser(DirectoryInfo folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            folder.UnixFileMode |= UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        }
    }
}
