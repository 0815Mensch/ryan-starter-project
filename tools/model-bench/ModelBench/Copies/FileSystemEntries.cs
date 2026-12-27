namespace ModelBench.Copies;

internal static class FileSystemEntries
{
    public static bool IsLink(FileAttributes attributes) => attributes.HasFlag(FileAttributes.ReparsePoint);

    public static IEnumerable<DirectoryInfo> ListWithParents(DirectoryInfo folder)
    {
        for (DirectoryInfo? current = folder; current is not null; current = current.Parent)
        {
            yield return current;
        }
    }
}
