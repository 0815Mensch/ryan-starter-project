using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class ShellPath
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static bool AreSame(string path, string expected, string copy) =>
        string.Equals(Resolve(path, copy), Resolve(expected, copy), PathComparison);

    public static bool IsInside(string path, string copy)
    {
        string folder = Resolve(copy, copy);
        return AreSame(path, copy, copy)
            || Resolve(path, copy).StartsWith(folder + Path.DirectorySeparatorChar, PathComparison);
    }

    private static string Resolve(string path, string copy)
    {
        // The shell of Git for Windows writes C:\ as /c/.
        string native = OperatingSystem.IsWindows() ? DriveFolder().Replace(path, "${drive}:/") : path;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(native, copy));
    }

    [GeneratedRegex(@"\A/(?<drive>[A-Za-z])(/|\z)", RegexOptions.ExplicitCapture)]
    private static partial Regex DriveFolder();
}
