using System.Text.RegularExpressions;

namespace ModelBench.Copies;

public static partial class WindowsNames
{
    private const string EndsInDotOrSpace = @"[^/]*[. ]";

    private const string LiteralStart = @"\\?\";

    private const string NamesAStream = "[^/]*:[^/]*";

    private const string ShortName = @"[^/.]{1,6}~[0-9]{1,6}(\.[^/.]{0,3})?";

    private const string Device = @"(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[1-9\u00b9\u00b2\u00b3]) *(\.[^/]*)?";

    public static bool HasAnotherName(string path) =>
        PartWithAnotherName().IsMatch(path.Replace(Path.DirectorySeparatorChar, '/'));

    // Windows reads `x.\file` as `x\file`, unless the path starts with this.
    public static string TakeLiterally(string path) => path switch
    {
        [_, ':', '\\', ..] => LiteralStart + path,
        ['\\', '\\', not '?', ..] => $@"{LiteralStart}UNC\{path[2..]}",
        _ => path,
    };

    [GeneratedRegex(
        $"(^|/)({EndsInDotOrSpace}|{NamesAStream}|{ShortName}|{Device})(/|$)",
        RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartWithAnotherName();
}
