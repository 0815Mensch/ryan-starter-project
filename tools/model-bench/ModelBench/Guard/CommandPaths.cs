using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class CommandPaths
{
    private const string PartPattern =
        """
        (?<continuation>\\\n)
        |(?<end>[;|&()`\r\n])
        |(?<text><<<)
        |(?<redirect>\d?(?:>>?|<)&?)
        |(?<comment>\#[^\r\n]*)
        |(?<word>(?:
            \\\n
            |(?<part>\\\\)
            |\\(?<part>[\s;|&<>()"'`])
            |"(?<part>(?>(?:[^"\\]|\\.)*))(?:\\\n(?<part>(?>(?:[^"\\]|\\.)*)))*"
            |'(?<part>[^']*)'
            |(?<part>[^\s;|&<>()"'`])
        )+)
        """;

    private const string HereDocumentPattern =
        """
        (?<!<)<<-?[ \t]*(?<quote>["']?)(?<mark>\w+)\k<quote>(?<rest>(?>(?:
            "(?>(?:\\.|[^"\\\n])*)"
            |'[^'\n]*'
            |(?<=[\s;|&()<>])\#[^\n]*
            |\\[^\n]\#?
            |\\\n
            |[^\n]
        )*))\n
        (.*?\n)??
        [ \t]*(\k<mark>[ \t]*(\n|\z)|\z)
        """;

    public static IEnumerable<GivenPath> ReadPaths(string command, GivenPath copy)
    {
        string folder = copy.Folder;
        ExpectedArgument expected = ExpectedArgument.FirstOfCommand;
        foreach (Match part in CommandPart().Matches(HereDocument().Replace(command, "${rest}\n")))
        {
            if (!part.Groups["word"].Success)
            {
                expected = PassSign(part, expected);
                continue;
            }

            string word = string.Concat(part.Groups["part"].Captures);
            Argument kind = expected.ClassifyWord(word);
            string value = OptionNameOrMsBuildSwitch().Replace(expected.RemoveJoinedLetters(word), "");
            GivenPath path = copy with { Text = value, Folder = folder, IsReadOnly = expected.IsReading };
            if (kind is Argument.Path or Argument.ExtraFile or Argument.Folder && !LineBreak().IsMatch(word))
            {
                yield return path;
            }

            string file = expected.FindFileTakenForPattern(word);
            if (file.Length > 0)
            {
                yield return path with { Text = file };
            }

            folder = kind == Argument.Folder ? path.ListFolders()[0] : folder;
            expected = expected.AdvancePastWord(word);
        }
    }

    private static ExpectedArgument PassSign(Match sign, ExpectedArgument expected) => sign switch
    {
        _ when sign.Groups["continuation"].Success => expected,
        _ when sign.Groups["text"].Success => expected.ExpectRedirectTarget(Argument.Text),
        _ when sign.Groups["redirect"].Success => expected.ExpectRedirectTarget(Argument.Path),
        _ => ExpectedArgument.FirstOfCommand,
    };

    [GeneratedRegex(PartPattern, RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CommandPart();

    [GeneratedRegex(
        HereDocumentPattern,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex HereDocument();

    [GeneratedRegex(@"\A((--?[\w.-]+|//?[A-Za-z]+)[=:]|\w+=|//?nologo\z)+", RegexOptions.ExplicitCapture)]
    private static partial Regex OptionNameOrMsBuildSwitch();

    [GeneratedRegex(@"[\r\n]")]
    private static partial Regex LineBreak();
}
