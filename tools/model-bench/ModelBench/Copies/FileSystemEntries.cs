namespace ModelBench.Copies;

internal static class FileSystemEntries
{
    private static readonly EnumerationOptions EveryPlainFile = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
        RecurseSubdirectories = true,
    };

    public static bool IsLink(FileAttributes attributes) => attributes.HasFlag(FileAttributes.ReparsePoint);

    // Paths relative to the folder. A link below it is neither listed nor followed.
    public static IEnumerable<string> ListPlainFiles(string folder) => Directory
        .EnumerateFiles(folder, "*", EveryPlainFile)
        .Select(file => Path.GetRelativePath(folder, file));

    public static IEnumerable<DirectoryInfo> ListWithParents(DirectoryInfo folder)
    {
        for (DirectoryInfo? current = folder; current is not null; current = current.Parent)
        {
            yield return current;
        }
    }
}
