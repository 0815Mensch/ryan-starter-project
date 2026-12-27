using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class CommandPaths
{
    private const string PartPattern =
        """
        (?<end>[;|&()`\r\n])
        |(?<redirect>[<>])
        |(?<comment>\#[^\r\n]*)
        |(?<word>(?:
            \\(?<part>[\s;|&<>()"'`])
            |"(?<part>(?:[^"\\]|\\.)*)"
            |'(?<part>[^']*)'
            |(?<part>[^\s;|&<>()"'`])
        )+)
        """;

    private const string HereDocumentPattern =
        """
        (?<!<)<<-?[ \t]*(?<quote>["']?)(?<mark>\w+)\k<quote>(?<rest>[^\n]*)\n
        (.*?\n)??
        [ \t]*(\k<mark>[ \t]*(\n|\z)|\z)
        """;

    private static readonly Dictionary<string, Argument> NextArguments =
        new Dictionary<string, Argument>(StringComparer.Ordinal)
        {
            ["cd"] = Argument.Folder,
            ["pushd"] = Argument.Folder,
            ["echo"] = Argument.Text,
            ["printf"] = Argument.Text,
            ["tr"] = Argument.Text,
            ["grep"] = Argument.Pattern,
            ["egrep"] = Argument.Pattern,
            ["fgrep"] = Argument.Pattern,
            ["rg"] = Argument.Pattern,
            ["sed"] = Argument.Pattern,
            ["awk"] = Argument.Pattern,
            ["perl"] = Argument.Pattern,
            ["-e"] = Argument.Pattern,
        };

    private enum Argument
    {
        Path,
        Folder,
        Pattern,
        Text,
    }

    public static IEnumerable<GivenPath> Read(string command, GivenPath copy)
    {
        GivenPath start = copy;
        Argument expected = Argument.Path;
        foreach (Match part in CommandPart().Matches(HereDocument().Replace(command, "${rest}\n")))
        {
            if (!part.Groups["word"].Success)
            {
                expected = Argument.Path;
                continue;
            }

            string word = string.Concat(part.Groups["part"].Captures);
            GivenPath path = start with { Text = OptionName().Replace(word, "") };
            if (expected is Argument.Path or Argument.Folder && !LineBreak().IsMatch(word))
            {
                yield return path;
            }

            start = expected == Argument.Folder ? start with { Folder = path.Locate() } : start;
            expected = FindNext(expected, word);
        }
    }

    private static Argument FindNext(Argument current, string word) => current switch
    {
        Argument.Text => Argument.Text,
        Argument.Pattern or Argument.Folder when word.StartsWith('-') => current,
        _ => NextArguments.GetValueOrDefault(word, Argument.Path),
    };

    [GeneratedRegex(PartPattern, RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CommandPart();

    [GeneratedRegex(
        HereDocumentPattern,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex HereDocument();

    // Also the switches of MSBuild: /p:name=value and /nologo.
    [GeneratedRegex(@"\A((--?[\w.-]+|//?[A-Za-z]+)[=:]|\w+=|//?nologo\z)+", RegexOptions.ExplicitCapture)]
    private static partial Regex OptionName();

    [GeneratedRegex(@"[\r\n]")]
    private static partial Regex LineBreak();
}
