using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class ShellTokens
{
    // What the shell would expand, such as $, ` or *, is no word: it ends as unreadable, and so refuses the command.
    private const string TokenPattern =
        """
        \G[ \t]*(?:
            (?<redirect>(?:2>&1|[12]?>[ \t]*/dev/null)(?=[\s|&]|\z))
            |(?<and>&&)
            |(?<pipe>\|(?![|&]))
            |(?<word>(?>(?:
                (?<part>[\w./:=@%+,-]+)
                |"(?<part>(?:[^"$`\\!\r\n]|\\(?![\\"$`!\r\n]))*)"
                |'(?<part>[^'\r\n]*)'
            )+))
            |(?<unreadable>.)
        )
        """;

    private static readonly Dictionary<string, TokenKind> Kinds = Enum
        .GetValues<TokenKind>()
        .ToDictionary(kind => kind.ToString().ToLowerInvariant());

    public static IReadOnlyList<ShellToken> Split(string command) =>
        [.. TokenRegex().Matches(command.Trim()).Select(ReadToken)];

    private static ShellToken ReadToken(Match match)
    {
        TokenKind kind = Kinds.Single(entry => match.Groups[entry.Key].Success).Value;
        return new ShellToken(kind, string.Concat(match.Groups["part"].Captures));
    }

    [GeneratedRegex(
        TokenPattern,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex TokenRegex();
}

public enum TokenKind
{
    Word,
    And,
    Pipe,
    Redirect,
    Unreadable,
}

public sealed record ShellToken(TokenKind Kind, string Text);
