using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public sealed partial record GivenPath(string Text, string Folder, string WorkFolder)
{
    private const int MostLinks = 40; // Linux gives up after as many.

    public bool IsOutside(PathScope scope)
    {
        if (NullDevice().IsMatch(Text))
        {
            return false;
        }

        // Comes first: to follow links in a network path, Windows would ask its server.
        if (IsOnOtherDrive())
        {
            return true;
        }

        string path = FollowLinks(Locate());
        return !IsInside(path, scope.WorkFolder) && !IsInside(path, scope.SessionOutputFolder);
    }

    public string Locate()
    {
        string expanded = StartVariable().Replace(Text, ExpandVariable);
        return ShellPath.Resolve(expanded.Replace("\0", "", StringComparison.Ordinal).Replace('\\', '/'), Folder);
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
        TemporaryFolder
            .ListWithParents(new DirectoryInfo(path))
            .LastOrDefault(folder => ReadLink(folder).Length > 0);

    private static string ReadLink(DirectoryInfo folder)
    {
        try
        {
            return folder.LinkTarget ?? "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return ""; // What cannot be read cannot be followed by the model either.
        }
    }

    private bool IsOnOtherDrive() =>
        NetworkFolder().IsMatch(Text) || (!OperatingSystem.IsWindows() && WindowsDrive().IsMatch(Text));

    private string ExpandVariable(Match match)
    {
        string name = match.Groups["name"].Value.ToUpperInvariant();
        return name switch
        {
            "~" or "HOME" or "USERPROFILE" => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "PWD" => Folder,
            _ when ClaudeCommand.TemporaryFolderVariables.Contains(name) => Workspace.LocateTempFolder(WorkFolder),
            _ => match.Value,
        };
    }

    [GeneratedRegex(@"\A(/dev/null|(?i:NUL))\z", RegexOptions.ExplicitCapture)]
    private static partial Regex NullDevice();

    [GeneratedRegex(@"\A((?<name>~)(?=[/\\]|\z)|\$\{(?<name>\w+)\}|\$(?<name>\w+)|%(?<name>\w+)%)",
        RegexOptions.ExplicitCapture)]
    private static partial Regex StartVariable();

    [GeneratedRegex(@"\A[/\\]{2}[^/\\]")]
    private static partial Regex NetworkFolder();

    [GeneratedRegex(@"\A[A-Za-z]:")]
    private static partial Regex WindowsDrive();
}
