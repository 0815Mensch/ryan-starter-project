using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public sealed partial record ExpectedArgument
{
    private static readonly Dictionary<string, Argument> NoOptions = [];

    private static readonly string[] ContextOptions =
    [
        "-A", "--after-context",
        "-B", "--before-context",
        "-C", "--context",
        "-m", "--max-count",
    ];

    private static readonly string[] GitFormatOptions = ["--format", "--pretty"];

    private static readonly Dictionary<string, Argument> GrepOptions = CreateOptions(
        text: [.. ContextOptions, "-d", "-D", "--include", "--exclude", "--exclude-dir"],
        pattern: ["-e", "--regexp"],
        path: ["-f", "--file"]);

    private static readonly ProgramArguments OtherProgram = new ProgramArguments(Argument.Path, NoOptions);

    private static readonly Dictionary<string, ProgramArguments> Programs =
        new Dictionary<string, ProgramArguments>(StringComparer.Ordinal)
        {
            ["cd"] = new ProgramArguments(Argument.Folder, NoOptions),
            ["pushd"] = new ProgramArguments(Argument.Folder, NoOptions),
            ["echo"] = new ProgramArguments(Argument.Text, NoOptions),
            ["printf"] = new ProgramArguments(Argument.Text, NoOptions),
            ["tr"] = new ProgramArguments(Argument.Text, NoOptions),
            ["grep"] = new ProgramArguments(Argument.Pattern, GrepOptions),
            ["egrep"] = new ProgramArguments(Argument.Pattern, GrepOptions),
            ["fgrep"] = new ProgramArguments(Argument.Pattern, GrepOptions),
            ["rg"] = new ProgramArguments(Argument.Pattern, CreateOptions(
                text:
                [
                    .. ContextOptions,
                    "-t", "-T", "--type", "--type-not",
                    "-g", "--glob", "--iglob",
                    "-M", "--max-columns", "-d", "--max-depth",
                    "-r", "--replace", "--color", "--sort",
                ],
                pattern: ["-e", "--regexp"],
                path: ["-f", "--file"],
                standalone: "--files")),
            ["sed"] = new ProgramArguments(Argument.Pattern, CreateOptions(
                text: [],
                pattern: ["-e", "--expression"],
                path: ["-f", "--file"])),
            ["awk"] = new ProgramArguments(Argument.Pattern, CreateOptions(
                text: ["-F", "-v"],
                pattern: [],
                path: ["-f", "--file"])),
            ["perl"] = new ProgramArguments(Argument.Path, CreateOptions(text: [], pattern: ["-e", "-E"], path: [])),
            ["cut"] = new ProgramArguments(Argument.Path, CreateOptions(text: ["-d"], pattern: [], path: [])),
            ["find"] = new ProgramArguments(Argument.Path, CreateOptions(
                text: ["-name", "-iname", "-path", "-ipath", "-wholename", "-regex", "-iregex"],
                pattern: [],
                path: [])),
            ["dotnet"] = new ProgramArguments(Argument.Path, CreateOptions(
                text:
                [
                    "--filter", "--filter-query", "--treenode-filter", "--filter-trait",
                    "--filter-class", "--filter-method", "--filter-namespace",
                ],
                pattern: [],
                path: ["-o", "--output"])),
            ["git"] = new ProgramArguments(Argument.Path, CreateOptions(
                text: ["-m", "--message", "--grep", "-S", "-G"],
                pattern: [],
                path: [],
                standalone: GitFormatOptions)),
        };

    public static readonly ExpectedArgument FirstOfCommand = new ExpectedArgument();

    private ProgramArguments Program { get; init; } = OtherProgram;

    private Argument Positional { get; init; } = Argument.Path;

    private Argument OptionValue { get; init; } = Argument.None;

    private Argument RedirectTarget { get; init; } = Argument.None;

    public ExpectedArgument ExpectRedirectTarget(Argument target) => this with { RedirectTarget = target };

    public Argument ClassifyWord(string word) => this switch
    {
        { RedirectTarget: not Argument.None } => RedirectTarget,
        { OptionValue: not Argument.None } => OptionValue,
        _ when IsOption(word) => ReadOption(word) is { Kind: not Argument.None } option ? option.Kind : Argument.Path,
        _ => Positional,
    };

    public ExpectedArgument AdvancePastWord(string word) => this switch
    {
        { RedirectTarget: not Argument.None } => this with { RedirectTarget = Argument.None },
        { OptionValue: Argument.Text } => this with { OptionValue = Argument.None },
        { OptionValue: not Argument.None } => this with
        {
            OptionValue = Argument.None,
            Positional = Argument.Path,
        },
        _ when IsOption(word) => AfterOption(ReadOption(word)),
        { Positional: Argument.Text } => this,
        { Positional: Argument.Path } when Programs.TryGetValue(word, out ProgramArguments? program) =>
            this with { Program = program, Positional = program.First },
        _ => this with { Positional = Argument.Path },
    };

    public string RemoveJoinedLetters(string word)
    {
        bool isValue = RedirectTarget != Argument.None || OptionValue != Argument.None;
        return isValue || !IsOption(word) ? word : word[ReadOption(word).LettersToRemove..];
    }

    private static Dictionary<string, Argument> CreateOptions(
        string[] text,
        string[] pattern,
        string[] path,
        params string[] standalone) =>
        text.Select(name => KeyValuePair.Create(name, Argument.Text))
            .Concat(pattern.Select(name => KeyValuePair.Create(name, Argument.Pattern)))
            .Concat(path.Select(name => KeyValuePair.Create(name, Argument.Path)))
            .Concat(standalone.Select(name => KeyValuePair.Create(name, Argument.Standalone)))
            .ToDictionary(StringComparer.Ordinal);

    private static bool IsOption(string word) => word.StartsWith('-');

    private ExpectedArgument AfterOption(GivenOption option) => option switch
    {
        { Kind: Argument.Standalone } => this with { Positional = Argument.Path },
        { Kind: Argument.Pattern or Argument.Path, HasValue: true } => this with { Positional = Argument.Path },
        _ => this with { OptionValue = option.HasValue ? Argument.None : option.Kind },
    };

    private GivenOption ReadOption(string word)
    {
        Match parts = OptionParts().Match(word);
        bool hasValue = parts.Groups["value"].Success;
        if (Program.Options.TryGetValue(parts.Groups["name"].Value, out Argument kind))
        {
            return new GivenOption(kind, hasValue, LettersToRemove: 0);
        }

        return hasValue
            ? new GivenOption(FindLetter(parts.Groups["letter"]), HasValue: true, LettersToRemove: 0)
            : ReadJoinedLetters(word);
    }

    // As in `-nf/etc/x`: the first letter that takes a value takes all that follows it.
    private GivenOption ReadJoinedLetters(string word)
    {
        Capture? taker = JoinedLetters().Match(word).Groups["letter"].Captures
            .FirstOrDefault(letter => FindLetter(letter) != Argument.None);
        if (taker is null)
        {
            return new GivenOption(Argument.None, HasValue: false, LettersToRemove: 0);
        }

        int end = taker.Index + taker.Length;
        return end == word.Length
            ? new GivenOption(FindLetter(taker), HasValue: false, LettersToRemove: 0)
            : new GivenOption(FindLetter(taker), HasValue: true, LettersToRemove: end);
    }

    private Argument FindLetter(Capture letter) =>
        Program.Options.GetValueOrDefault($"-{letter.Value}", Argument.None);

    [GeneratedRegex(@"\A(?<name>-\w*(?<letter>\w)|--[\w-]+)((?<value>[=:].*)|\z)",
        RegexOptions.ExplicitCapture | RegexOptions.Singleline)]
    private static partial Regex OptionParts();

    [GeneratedRegex(@"\A-(?<letter>\w)+", RegexOptions.ExplicitCapture)]
    private static partial Regex JoinedLetters();

    private sealed record GivenOption(Argument Kind, bool HasValue, int LettersToRemove);

    private sealed record ProgramArguments(Argument First, IReadOnlyDictionary<string, Argument> Options);
}

public enum Argument
{
    None,
    Path,
    Folder,
    Pattern,
    Standalone,
    Text,
}
