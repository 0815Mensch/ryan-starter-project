using System.IO.Enumeration;

namespace ModelBench.Copies;

public static class WorkFiles
{
    public static readonly EnumerationOptions EveryEntry = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.None,
        IgnoreInaccessible = false,
        RecurseSubdirectories = true,
    };

    private static readonly EnumerationOptions ExactCase = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.None,
        MatchCasing = MatchCasing.CaseSensitive,
    };

    public static IReadOnlyList<string> List(string root)
    {
        if (FileSystemEntries.IsLink(File.GetAttributes(root)))
        {
            throw new InvalidOperationException($"Not listed, a link stands in place of the folder {root}");
        }

        FileSystemEnumerable<string> files = new FileSystemEnumerable<string>(
            root,
            (ref FileSystemEntry entry) => Path.Join(
                    entry.Directory[entry.RootDirectory.Length..].TrimStart(Path.DirectorySeparatorChar),
                    entry.FileName)
                .Replace(Path.DirectorySeparatorChar, '/'),
            EveryEntry)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !IsLeftOut(ref entry) && !IsEntered(ref entry),
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !IsLeftOut(ref entry) && IsEntered(ref entry),
        };
        return [.. files.Order(StringComparer.Ordinal)];
    }

    public static IEnumerable<long> ReadLengthsOfListed(string root) =>
        new FileSystemEnumerable<long>(root, ReadLength, EveryEntry)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !IsLeftOut(ref entry),
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !IsLeftOut(ref entry) && IsEntered(ref entry),
        };

    public static IEnumerable<long> ReadLengthsOfAll(string root) =>
        new FileSystemEnumerable<long>(root, ReadLength, EveryEntry)
        {
            ShouldRecursePredicate = IsEntered,
        };

    private static long ReadLength(ref FileSystemEntry entry) =>
        entry.IsDirectory || FileSystemEntries.IsLink(entry.Attributes) ? 0 : entry.Length;

    // Windows, and git everywhere, take `.GIT` for `.git`.
    private static bool IsLeftOut(ref FileSystemEntry entry) =>
        entry.FileName.Equals(".git", StringComparison.OrdinalIgnoreCase)
        || (entry.IsDirectory && (IsOpenedAs(ref entry, "bin") || IsOpenedAs(ref entry, "obj")));

    private static bool IsOpenedAs(ref FileSystemEntry entry, string name)
    {
        if (!entry.FileName.Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (entry.FileName.SequenceEqual(name))
        {
            return true;
        }

        // Where names ignore case, a build opens `Obj` as `obj`, though no folder is listed as `obj`.
        string folder = entry.Directory.ToString();
        return Path.Exists(Path.Combine(folder, name))
            && !Directory.EnumerateFileSystemEntries(folder, name, ExactCase).Any();
    }

    private static bool IsEntered(ref FileSystemEntry entry) =>
        entry.IsDirectory && !FileSystemEntries.IsLink(entry.Attributes);
}
