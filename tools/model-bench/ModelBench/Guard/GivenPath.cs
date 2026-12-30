using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public sealed partial record GivenPath(string Text, string Folder, PathScope Scope)
{
    public bool IsReadOnly { get; init; }

    private string LiteralText => Text.Replace("\0", "", StringComparison.Ordinal);

    private string CleanText => LiteralText.Trim();

    public bool IsOutside()
    {
        if (IsNullDevice())
        {
            return false;
        }

        // Comes first: Windows would ask the server of a network path when it is resolved.
        return IsOnOtherDrive() || Array.Exists(ListReadings(), LeadsOutside);
    }

    public IReadOnlyList<string> ListFolders() => IsOutside() ? [Folder] : ListReadings();

    private bool IsNullDevice() =>
        CleanText == "/dev/null"
        || (OperatingSystem.IsWindows() && CleanText.Equals("NUL", StringComparison.OrdinalIgnoreCase));

    private string[] ListReadings()
    {
        string expanded = StartVariable().Replace(CleanText, ExpandVariable);
        return
        [
            ShellPath.ResolveFullPath(expanded.Replace('\\', '/'), Folder),
            ShellPath.ResolveFullPath(LiteralText, Folder),
        ];
    }

    private bool LeadsOutside(string path) =>
        !LinkFollower.TryFollow(path, out string followed) || !IsOpen(followed);

    private bool IsOpen(string followed) =>
        IsInside(followed, Scope.WorkFolder)
        || IsInside(followed, Scope.SessionOutputFolder)
        || (IsReadOnly && DotnetFolders.Holds(followed));

    private static bool IsInside(string path, string folder) =>
        folder.Length > 0
        && LinkFollower.TryFollow(folder, out string followed)
        && ShellPath.IsInside(path, followed);

    private bool IsOnOtherDrive() =>
        ShellPath.StartsWithTwoSlashes(CleanText)
        || (!OperatingSystem.IsWindows() && WindowsDrive().IsMatch(CleanText));

    private string ExpandVariable(Match match)
    {
        string name = match.Groups["name"].Value.ToUpperInvariant();
        return name switch
        {
            "~" or "HOME" or "USERPROFILE" => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "PWD" => Folder,
            _ when ClaudeCommand.TemporaryFolderVariables.Contains(name) =>
                Workspace.LocateTempFolder(Scope.WorkFolder),
            _ => match.Value,
        };
    }

    [GeneratedRegex(
        @"\A((?<name>~)(?=[/\\]|\z)|\$\{(?<name>\w+)\}|\$(?<name>\w+)|%(?<name>\w+)%)",
        RegexOptions.ExplicitCapture)]
    private static partial Regex StartVariable();

    [GeneratedRegex(@"\A[A-Za-z]:")]
    private static partial Regex WindowsDrive();
}
