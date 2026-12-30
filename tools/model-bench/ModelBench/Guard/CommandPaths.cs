using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class CommandPaths
{
    private const string PartPattern =
        """
        (?<end>[;|&()`\r\n])
        |(?<text><<<)
        |(?<redirect>\d?(?:>>?|<)&?)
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

    public static IEnumerable<GivenPath> ReadPaths(string command, GivenPath copy)
    {
        string folder = copy.Folder;
        string program = "";
        ExpectedArgument expected = ExpectedArgument.FirstOfCommand;
        foreach (Match part in CommandPart().Matches(HereDocument().Replace(command, "${rest}\n")))
        {
            if (!part.Groups["word"].Success)
            {
                expected = PassSign(part, expected);
                program = part.Groups["end"].Success ? "" : program;
                continue;
            }

            string word = string.Concat(part.Groups["part"].Captures);
            if (program.Length == 0 && !expected.IsRedirectTarget)
            {
                program = word;
            }

            Argument kind = expected.ClassifyWord(word);
            string value = OptionNameOrMsBuildSwitch().Replace(expected.RemoveJoinedLetters(word), "");
            bool isReadOnly = !expected.IsRedirectTarget && CommandChain.ReadingPrograms.Contains(program);
            GivenPath path = copy with { Text = value, Folder = folder, IsReadOnly = isReadOnly };
            if (kind is Argument.Path or Argument.Folder && !LineBreak().IsMatch(word))
            {
                yield return path;
            }

            folder = kind == Argument.Folder ? path.ListFolders()[0] : folder;
            expected = expected.AdvancePastWord(word);
        }
    }

    private static ExpectedArgument PassSign(Match sign, ExpectedArgument expected) => sign switch
    {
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
