namespace ModelBench.Copies;

public static class WorkSize
{
    public const long MaxBytes = 128 * 1024 * 1024;

    public const int MaxEntries = 20_000;

    public static bool IsTooLarge(Workspace workspace)
    {
        long bytes = 0;
        int entries = 0;
        foreach (long length in ReadLengths(workspace))
        {
            bytes += length;
            entries++;
            if (bytes > MaxBytes || entries > MaxEntries)
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<long> ReadLengths(Workspace workspace)
    {
        IEnumerable<string> gitFolders = [workspace.GitFolder, workspace.OriginFolder, SessionGit.Locate(workspace)];
        return ListPlain([workspace.Root])
            .SelectMany(WorkFiles.ReadLengthsOfListed)
            .Concat(ListPlain(gitFolders).SelectMany(WorkFiles.ReadLengthsOfAll));
    }

    private static IEnumerable<string> ListPlain(IEnumerable<string> folders) =>
        folders.Where(folder =>
            Directory.Exists(folder) && !FileSystemEntries.IsLink(File.GetAttributes(folder)));
}
