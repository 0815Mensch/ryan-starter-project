using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockView(string sharedFolder, string currentFolder, MockFence fence)
{
    private static readonly EnumerationOptions EveryPlainFile = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
    };

    public string? Find(string path)
    {
        string target = MockFence.FollowLinks(Locate(path));
        return IsShared(target) ? fence.RequireInside(target) : null;
    }

    public string LocateNewLink(string path) =>
        Path.Combine(
            Find(Path.Combine(path, "..")) ?? throw new InvalidOperationException($"No folder for the link {path}"),
            Path.GetFileName(path));

    public string LocateLinkTarget(string path) => fence.RequireInside(MockFence.FollowLinks(Locate(path)));

    public IEnumerable<string> ListFiles() =>
        fence.Folders
            .Where(folder => IsShared(MockFence.FollowLinks(folder)))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", EveryPlainFile));

    private string Locate(string path) => Path.GetFullPath(path, currentFolder);

    private bool IsShared(string target) => MockFence.Holds(MockFence.FollowLinks(sharedFolder), target);
}

internal sealed class MockFence(params string[] folders)
{
    public IReadOnlyList<string> Folders => folders;

    // Never taken from what the runner shares, which is what the tests check.
    public static string LocateWorkFolder(ProcessRequest command)
    {
        string folder = Path.GetFullPath(Path.Combine(command.Folder, ".."));
        return Path.GetDirectoryName(folder) == TemporaryFolder.RunnerTemp
            ? folder
            : throw new InvalidOperationException($"Not a folder of this test: {folder}");
    }

    public static string FollowLinks(string path)
    {
        string followed = Path.GetFullPath(path);
        while (FindFirstLink(followed) is FileInfo { LinkTarget: string target } link)
        {
            string linkedTo = Path.GetFullPath(target, Path.GetDirectoryName(link.FullName) ?? "");
            followed = Path.GetFullPath(linkedTo + followed[link.FullName.Length..]);
        }

        return followed;
    }

    public static bool Holds(string folder, string path) =>
        path == folder
        || path.StartsWith(
            Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar,
            StringComparison.Ordinal);

    public string RequireInside(string target) =>
        Array.Exists(folders, folder => Holds(FollowLinks(folder), target))
            ? target
            : throw new InvalidOperationException($"Not touched, not a folder of this test: {target}");

    private static FileInfo? FindFirstLink(string path)
    {
        string[] names = Path.GetRelativePath(Path.GetPathRoot(path) ?? "", path).Split(Path.DirectorySeparatorChar);
        return Enumerable.Range(1, names.Length)
            .Select(count => new FileInfo(Path.Combine([Path.GetPathRoot(path) ?? "", .. names.Take(count)])))
            .FirstOrDefault(entry => entry.LinkTarget is not null);
    }
}
