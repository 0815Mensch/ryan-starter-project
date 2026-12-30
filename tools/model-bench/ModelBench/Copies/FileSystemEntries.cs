namespace ModelBench.Copies;

internal static class FileSystemEntries
{
    public static readonly EnumerationOptions EveryPlainFile = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
        RecurseSubdirectories = true,
    };

    public static bool IsLink(FileAttributes attributes) => attributes.HasFlag(FileAttributes.ReparsePoint);

    public static IEnumerable<DirectoryInfo> ListWithParents(DirectoryInfo folder)
    {
        for (DirectoryInfo? current = folder; current is not null; current = current.Parent)
        {
            yield return current;
        }
    }
}
