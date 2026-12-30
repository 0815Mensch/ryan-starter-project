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

    public static IEnumerable<string> ListRelativePlainFiles(string folder) => Directory
        .EnumerateFiles(folder, "*", EveryPlainFile)
        .Select(file => Path.GetRelativePath(folder, file));

    public static void CopyFiles(IEnumerable<string> files, string from, string to)
    {
        foreach (string file in files)
        {
            string target = Path.Combine(to, file);
            Directory.CreateDirectory(Path.Combine(target, ".."));
            File.Copy(Path.Combine(from, file), target);
        }
    }

    public static IEnumerable<DirectoryInfo> ListWithParents(DirectoryInfo folder)
    {
        for (DirectoryInfo? current = folder; current is not null; current = current.Parent)
        {
            yield return current;
        }
    }
}
