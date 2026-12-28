using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public sealed partial record GivenPath(string Text, string Folder, PathScope Scope)
{
    private const int MostLinks = 40;

    private string CleanText => Text.Replace("\0", "", StringComparison.Ordinal).Trim();

    public bool IsOutside()
    {
        if (NullDevice().IsMatch(CleanText))
        {
            return false;
        }

        // Comes first: Windows would ask the server of a network path when it is resolved.
        if (IsOnOtherDrive())
        {
            return true;
        }

        string path = FollowLinks(Locate());
        return !IsInside(path, Scope.WorkFolder) && !IsInside(path, Scope.SessionOutputFolder);
    }

    public string EnterFolder() => IsOutside() ? Folder : Locate();

    private string Locate()
    {
        string expanded = StartVariable().Replace(CleanText, ExpandVariable);
        return ShellPath.ResolveFullPath(expanded.Replace('\\', '/'), Folder);
    }

    private static bool IsInside(string path, string folder) =>
        folder.Length > 0 && ShellPath.IsInside(path, FollowLinks(folder));

    private static string FollowLinks(string path)
    {
        string followed = path;
        DirectoryInfo? link = FindFirstLink(path);
        for (int i = 0; i < MostLinks && link is not null; i++)
        {
            string rest = Path.GetRelativePath(link.FullName, followed);
            string linkFolder = Path.Combine(link.FullName, "..");
            followed = Path.GetFullPath(Path.Combine(ReadLink(link), rest), linkFolder);
            link = FindFirstLink(followed);
        }

        return followed;
    }

    private static DirectoryInfo? FindFirstLink(string path) =>
        NetworkFolder().IsMatch(path)
            ? null
            : FileSystemEntries
                .ListWithParents(new DirectoryInfo(path))
                .Reverse() // From the root down: Windows would ask the server for what is below a link to it.
                .FirstOrDefault(folder => ReadLink(folder).Length > 0);

    private static string ReadLink(DirectoryInfo folder)
    {
        try
        {
            return folder.LinkTarget ?? "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    private bool IsOnOtherDrive() =>
        NetworkFolder().IsMatch(CleanText)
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

    [GeneratedRegex(@"\A(/dev/null|(?i:NUL))\z", RegexOptions.ExplicitCapture)]
    private static partial Regex NullDevice();

    [GeneratedRegex(
        @"\A((?<name>~)(?=[/\\]|\z)|\$\{(?<name>\w+)\}|\$(?<name>\w+)|%(?<name>\w+)%)",
        RegexOptions.ExplicitCapture)]
    private static partial Regex StartVariable();

    [GeneratedRegex(@"\A[/\\]{2}")]
    private static partial Regex NetworkFolder();

    [GeneratedRegex(@"\A[A-Za-z]:")]
    private static partial Regex WindowsDrive();
}
