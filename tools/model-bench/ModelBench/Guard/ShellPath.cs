using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class ShellPath
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static bool AreSame(string path, string expected, string copy) =>
        string.Equals(ResolveFullPath(path, copy), ResolveFullPath(expected, copy), PathComparison);

    public static bool IsInside(string path, string copy)
    {
        string folder = ResolveFullPath(copy, copy);
        return AreSame(path, copy, copy)
            || ResolveFullPath(path, copy).StartsWith(folder + Path.DirectorySeparatorChar, PathComparison);
    }

    public static bool StartsWithTwoSlashes(string path) => TwoSlashes().IsMatch(path);

    public static bool IsOnServer(string path) => OperatingSystem.IsWindows() && StartsWithTwoSlashes(path);

    public static string ResolveFullPath(string path, string copy)
    {
        // The shell of Git for Windows writes C:\ as /c/.
        string native = OperatingSystem.IsWindows() ? DriveFolder().Replace(path, "${drive}:/") : path;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(native, copy));
    }

    [GeneratedRegex(@"\A/(?<drive>[A-Za-z])(/|\z)", RegexOptions.ExplicitCapture)]
    private static partial Regex DriveFolder();

    [GeneratedRegex(@"\A[/\\]{2}")]
    private static partial Regex TwoSlashes();
}
