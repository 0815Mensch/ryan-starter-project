using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ModelBench.Judging;

public sealed partial record CodeChange(string Text, string Hash)
{
    public static CodeChange Of(string diff)
    {
        string text = string.Concat(FileStart()
            .Split(diff.ReplaceLineEndings("\n"))
            .Where(section => CodeSection().IsMatch(section)));
        return new CodeChange(text, HashText(text));
    }

    public static string HashText(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [GeneratedRegex("^(?=diff --git )", RegexOptions.Multiline)]
    private static partial Regex FileStart();

    [GeneratedRegex("""\Adiff --git ("?a/(src|tests)/|.* "?b/(src|tests)/)""")]
    private static partial Regex CodeSection();
}
