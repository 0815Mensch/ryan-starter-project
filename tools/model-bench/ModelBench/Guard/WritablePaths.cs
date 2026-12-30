using System.Text.RegularExpressions;
using ModelBench.Copies;

namespace ModelBench.Guard;

public static partial class WritablePaths
{
    private const string GitFolder = ".git";

    private const string ToolsFolder = "tools";

    public static ShellDecision JudgeWrite(string path, ShellPlace place) =>
        CanChange(path, place) ? new Allowed() : new Refused(ExplainRefusal(path, place.Scope));

    public static bool CanChange(string path, ShellPlace place) =>
        IsBelowRoot(path, place, ListRoots(place.Scope));

    public static bool IsInTemporaryFolder(string path, ShellPlace place) =>
        IsBelowRoot(path, place, [Workspace.LocateTempFolder(place.Scope.WorkFolder)]);

    public static bool IsAtOrBelowTemporaryFolder(string path, ShellPlace place) =>
        IsAtOrBelow(path, place, [Workspace.LocateTempFolder(place.Scope.WorkFolder)]);

    public static bool IsAtOrBelowRoot(string path, ShellPlace place) =>
        IsAtOrBelow(path, place, ListRoots(place.Scope));

    public static bool IsRoot(string path, ShellPlace place) =>
        Array.Exists(ListRoots(place.Scope), root => ShellPath.AreSame(path, root, place.Folder));

    private static string ExplainRefusal(string path, ShellScope scope) =>
        scope.CanBuild
            ? $"{path} may not be written. Write in {scope.Copy} or its temporary folder ../tmp, and nothing in .git, "
                + ".claude, .githooks or the root's tools/."
            : $"{path} may not be written: this work is only read. Write in its temporary folder ../tmp only.";

    private static string[] ListRoots(ShellScope scope)
    {
        string temporary = Workspace.LocateTempFolder(scope.WorkFolder);
        return scope.CanBuild ? [scope.Copy, temporary] : [temporary];
    }

    private static bool IsAtOrBelow(string path, ShellPlace place, string[] roots) =>
        LinkFollower.TryFollow(ShellPath.ResolveFullPath(path, place.Folder), out string followed)
        && Array.Exists(
            roots,
            root => LinkFollower.TryFollow(root, out string real) && ShellPath.IsInside(followed, real));

    private static bool IsBelowRoot(string path, ShellPlace place, string[] roots)
    {
        string full = ShellPath.ResolveFullPath(path, place.Folder);
        return Array.Exists(roots, root => IsOpen(full, root))
            && LinkFollower.TryFollow(full, out string followed)
            && Array.Exists(roots, root => LinkFollower.TryFollow(root, out string real) && IsOpen(followed, real));
    }

    private static bool IsOpen(string full, string root)
    {
        if (!ShellPath.IsInside(full, root) || ShellPath.AreSame(full, root, root))
        {
            return false;
        }

        string parent = root;
        foreach (string name in Path.GetRelativePath(root, full).Split(Path.DirectorySeparatorChar))
        {
            bool isRootsTools = PlainName().Match(name).Value.Equals(ToolsFolder, StringComparison.OrdinalIgnoreCase)
                && Path.Exists(Path.Combine(parent, GitFolder));
            if (isRootsTools || ProtectedName().IsMatch(name))
            {
                return false;
            }

            parent = Path.Combine(parent, name);
        }

        return true;
    }

    // Windows opens a folder also by its short name, with dots or spaces after it and by the name of a stream.
    [GeneratedRegex(
        @"\A(\.(git|claude|githooks)|(git|claude|githoo)~\d+|.*\.git)([. ]*|:.*)\z",
        RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture)]
    private static partial Regex ProtectedName();

    [GeneratedRegex(@"\A[^. :]*(?=[. ]*(:.*)?\z)", RegexOptions.ExplicitCapture)]
    private static partial Regex PlainName();
}
