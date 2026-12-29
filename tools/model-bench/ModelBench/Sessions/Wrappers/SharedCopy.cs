using ModelBench.Copies;

namespace ModelBench.Sessions.Wrappers;

public static class SharedCopy
{
    private static readonly TimeSpan RemovalLimit = TimeSpan.FromMinutes(2);

    public static async Task RemoveTrapsAsync(string workFolder)
    {
        string copy = Workspace.LocateCopyFolder(workFolder);
        ReplaceUnlessFolder(copy);
        if (!OperatingSystem.IsWindows())
        {
            await RemovePipesAndDevicesAsync(copy);
        }
    }

    private static void ReplaceUnlessFolder(string copy)
    {
        DirectoryInfo folder = new DirectoryInfo(copy);
        if (folder.Exists && !FileSystemEntries.IsLink(folder.Attributes))
        {
            return;
        }

        foreach (FileSystemInfo entry in new DirectoryInfo(Path.Combine(copy, "..")).EnumerateFileSystemInfos(
            folder.Name))
        {
            entry.Delete();
        }

        folder.Create();
    }

    private static async Task RemovePipesAndDevicesAsync(string copy)
    {
        ProcessOutcome removal = await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "find",
            Arguments:
            [
                copy,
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
                $"What the session left in {copy} cannot be searched for pipes: {removal.Errors.Trim()}");
        }
    }
}
