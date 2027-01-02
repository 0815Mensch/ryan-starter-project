using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Sessions.Wrappers;

public static class SharedCopy
{
    private static readonly TimeSpan RemovalLimit = TimeSpan.FromMinutes(2);

    public static async Task RemoveTrapsAsync(string workFolder)
    {
        string[] folders =
        [
            Workspace.LocateCopyFolder(workFolder),
            Workspace.LocateTempFolder(workFolder),
            HomeFolder.Locate(workFolder),
            .. new[] { SkillCopy.LocateOrigin(workFolder) }.Where(Path.Exists),
        ];
        foreach (string folder in folders)
        {
            ReplaceUnlessFolder(folder);
        }

        if (!OperatingSystem.IsWindows())
        {
            await RemovePipesAndDevicesAsync(folders);
        }
    }

    internal static void ReplaceUnlessFolder(string path)
    {
        DirectoryInfo folder = new DirectoryInfo(path);
        if (folder.Exists && !FileSystemEntries.IsLink(folder.Attributes))
        {
            return;
        }

        foreach (FileSystemInfo entry in new DirectoryInfo(Path.Combine(path, "..")).EnumerateFileSystemInfos(
            folder.Name))
        {
            entry.Delete();
        }

        folder.Create();
    }

    private static async Task RemovePipesAndDevicesAsync(string[] folders)
    {
        ProcessOutcome removal = await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "find",
            Arguments:
            [
                .. folders,
                "(", "-type", "p", "-o", "-type", "s", "-o", "-type", "b", "-o", "-type", "c", ")",
                "-delete",
            ],
            Environment: new Dictionary<string, string>(),
            Folder: AppContext.BaseDirectory,
            Input: "",
            TimeLimit: RemovalLimit));
        if (removal is not Finished { ExitCode: 0 })
        {
            throw new InvalidOperationException(
                $"What the session left in {string.Join(", ", folders)} cannot be searched for pipes: "
                + removal.Errors.Trim());
        }
    }
}
