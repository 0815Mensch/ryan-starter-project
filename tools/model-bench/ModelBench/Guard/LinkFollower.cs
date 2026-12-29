using System.Text;

namespace ModelBench.Guard;

public sealed class LinkFollower
{
    // Linux gives up at these too.
    private const int MostLinks = 40;

    private const int LongestPath = 4095;

    private const int LongestName = 255;

    // .NET puts this in place of bytes that are no text, so the real name is not known.
    private const char UnknownCharacter = '\uFFFD';

    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    private readonly HashSet<string> _openLinks = new HashSet<string>(StringComparer.Ordinal);

    private int _linksLeft = MostLinks;

    private bool _isLost;

    private LinkFollower()
    {
    }

    public static bool TryFollow(string path, out string followed)
    {
        LinkFollower follower = new LinkFollower();
        followed = follower.Walk(folder: "", path);
        return !follower._isLost;
    }

    private string Walk(string folder, string path)
    {
        string root = Path.GetPathRoot(path) ?? "";
        string start = root.Length > 0 ? root : folder;
        return path[root.Length..]
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Aggregate(start, EnterPart);
    }

    private string EnterPart(string folder, string part)
    {
        string next = part switch
        {
            "." => folder,
            ".." => Path.GetDirectoryName(folder) ?? folder,
            _ => Path.Combine(folder, part),
        };
        _isLost |= CountBytes(next) > LongestPath && CanHold(folder, part);
        string target = _isLost ? "" : ReadLink(next);
        bool leadsBackToItself = _openLinks.Contains(next);
        return target.Length == 0 || leadsBackToItself ? next : FollowLink(folder, next, target);
    }

    private static bool CanHold(string folder, string name) =>
        CountBytes(name) <= LongestName && Directory.Exists(folder);

    private static int CountBytes(string text) => Encoding.UTF8.GetByteCount(text);

    private string FollowLink(string folder, string link, string target)
    {
        _isLost = _linksLeft == 0 || target.Contains(UnknownCharacter) || ShellPath.IsOnServer(target);
        if (_isLost)
        {
            return link;
        }

        _linksLeft--;
        _openLinks.Add(link);
        string followed = Walk(folder, target);
        _openLinks.Remove(link);
        return followed;
    }

    private static string ReadLink(string path)
    {
        try
        {
            return new DirectoryInfo(path).LinkTarget ?? "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }
}
