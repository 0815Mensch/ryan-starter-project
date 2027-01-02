using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public sealed partial record CodeChange(string Diff, string Text, string Hash)
{
    public bool IsTooLong { get; private init; }

    public static CodeChange Of(string diff)
    {
        string code = KeepCode(diff);
        if (ScoredSize.IsTooLong(code))
        {
            return new CodeChange(Diff: "", Text: "", Hash: HashText(code)) { IsTooLong = true };
        }

        string text = EscapeStrayLineBreaks(code);
        return new CodeChange(Diff: code, Text: text, Hash: HashText(text));
    }

    public static string EscapeStrayLineBreaks(string text) =>
        StrayLineBreak().Replace(text, found => Escape(found.Value[0]));

    public static string KeepCode(string diff)
    {
        string lines = diff.Replace("\r\n", "\n", StringComparison.Ordinal);
        int[] starts = [0, .. FileStart().Matches(lines).Select(start => start.Index)];
        int[] ends = [.. starts.Skip(1), lines.Length];
        return string.Concat(starts.Zip(ends, (start, end) => lines[start..end]).Where(IsCode));
    }

    public static string HashText(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static bool IsCode(string section) =>
        Moved().IsMatch(section)
            ? MovedCode().IsMatch(section)
            : CodePath().IsMatch(UnmovedFile().Match(section).Groups["path"].Value);

    private static string Escape(char lineBreak) =>
        string.Create(CultureInfo.InvariantCulture, $"\\u{(int)lineBreak:x4}");

    [GeneratedRegex("^diff --git ", RegexOptions.Multiline)]
    private static partial Regex FileStart();

    [GeneratedRegex("""\Adiff --git "?a/(?<path>[^\n]*?)"? "?b/\k<path>"?$""", RegexOptions.Multiline)]
    private static partial Regex UnmovedFile();

    [GeneratedRegex("""\A(src|tests)/""")]
    private static partial Regex CodePath();

    [GeneratedRegex("^(rename|copy) from ", RegexOptions.Multiline)]
    private static partial Regex Moved();

    [GeneratedRegex("""^(rename|copy) (from|to) "?(src|tests)/""", RegexOptions.Multiline)]
    private static partial Regex MovedCode();

    [GeneratedRegex("""[\r\f\v\u0085\u2028\u2029]""")]
    private static partial Regex StrayLineBreak();
}
