using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public sealed partial record ExpectedArgument
{
    private const string StandardInput = "-";

    private const string EndOfOptions = "--";

    private const string FoundFiles = "{}";

    private static readonly Dictionary<string, Argument> NoOptions = [];

    private static readonly string[] ContextOptions =
    [
        "-A", "--after-context",
        "-B", "--before-context",
        "-C", "--context",
        "-m", "--max-count",
    ];

    private static readonly string[] GitFormatOptions = ["--format", "--pretty"];

    private static readonly ProgramArguments Grep = new ProgramArguments(
        Argument.Pattern,
        new Dictionary<string, Argument>(
            CreateOptions(
                text:
                [
                    .. ContextOptions,
                    "-d", "--directories", "-D", "--devices", "-X",
                    "--include", "--exclude", "--exclude-dir",
                    "--binary-files", "--group-separator", "--label",
                ],
                pattern: ["-e", "--regexp"],
                path: ["-f", "--file"]),
            StringComparer.Ordinal)
        {
            ["--exclude-from"] = Argument.ExtraFile,
            ["--binary"] = Argument.None,
        })
    {
        IsGrep = true,
    };

    private static readonly ProgramArguments Find = new ProgramArguments(
        Argument.Path,
        CreateOptions(
            text: ["-name", "-iname", "-path", "-ipath", "-wholename", "-regex", "-iregex"],
            pattern: [],
            path: []))
    {
        ProgramMarks = ["-exec", "-execdir", "-ok", "-okdir"],
    };

    private static readonly ProgramArguments FileProgram = new ProgramArguments(Argument.Path, NoOptions);

    private static readonly ProgramArguments OtherProgram = new ProgramArguments(Argument.Path, NoOptions)
    {
        Start = ProgramStart.AtAnyWord,
    };

    private static readonly ProgramArguments GitCommand = new ProgramArguments(
        Argument.Path,
        CreateOptions(
            text: ["-m", "--message", "--grep", "-S", "-G"],
            pattern: [],
            path: [],
            standalone: GitFormatOptions));

    private static readonly Dictionary<string, ProgramArguments> Programs =
        new Dictionary<string, ProgramArguments>(StringComparer.Ordinal)
        {
            ["cd"] = new ProgramArguments(Argument.Folder, NoOptions),
            ["pushd"] = new ProgramArguments(Argument.Folder, NoOptions),
            ["ls"] = FileProgram,
            ["cat"] = FileProgram,
            ["head"] = FileProgram,
            ["tail"] = FileProgram,
            ["wc"] = FileProgram,
            ["sha256sum"] = FileProgram,
            ["mkdir"] = FileProgram,
            ["cp"] = FileProgram,
            ["mv"] = FileProgram,
            ["rm"] = FileProgram,
            ["echo"] = new ProgramArguments(Argument.Text, NoOptions),
            ["printf"] = new ProgramArguments(Argument.Text, NoOptions),
            ["tr"] = new ProgramArguments(Argument.Text, NoOptions),
            ["grep"] = Grep,
            ["egrep"] = Grep,
            ["fgrep"] = Grep,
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
            ["find"] = Find,
            ["dotnet"] = new ProgramArguments(Argument.Path, CreateOptions(
                text:
                [
                    "--filter", "--filter-query", "--treenode-filter", "--filter-trait",
                    "--filter-class", "--filter-method", "--filter-namespace",
                ],
                pattern: [],
                path: ["-o", "--output"]))
            {
                MaxJoinedLetters = 0,
                ProgramMarks = [EndOfOptions],
            },
            ["git"] = new ProgramArguments(Argument.Path, CreateOptions(
                text: [],
                pattern: [],
                path: ["-C", "-c", "--git-dir", "--work-tree", "--namespace"]))
            {
                Start = ProgramStart.AtGitCommand,
            },
        };

    public static readonly ExpectedArgument FirstOfCommand = new ExpectedArgument();

    private ProgramArguments Program { get; init; } = OtherProgram;

    private ProgramStart Start { get; init; } = ProgramStart.AtAnyWord;

    private Argument Positional { get; init; } = Argument.Path;

    private Argument OptionValue { get; init; } = Argument.None;

    private Argument RedirectTarget { get; init; } = Argument.None;

    public bool IsReading =>
        RedirectTarget == Argument.None && CommandChain.ReadingPrograms.Contains(CommandName);

    private string CommandName { get; init; } = "";

    private bool HasEndedOptions { get; init; }

    private bool IsStartedByFind { get; init; }

    private bool IsAfterFoundFiles { get; init; }

    private string AssumedPattern { get; init; } = "";

    public ExpectedArgument ExpectRedirectTarget(Argument target) => this with { RedirectTarget = target };

    public Argument ClassifyWord(string word) => this switch
    {
        { RedirectTarget: not Argument.None } => RedirectTarget,
        { OptionValue: not Argument.None } => OptionValue,
        _ when IsOption(word) => ReadOption(word) is { Kind: not Argument.None } option ? option.Kind : Argument.Path,
        _ => Positional,
    };

    public ExpectedArgument AdvancePastWord(string word)
    {
        bool isArgument = RedirectTarget == Argument.None;
        return Advance(word) with
        {
            IsAfterFoundFiles = isArgument ? word == FoundFiles : IsAfterFoundFiles,
            CommandName = isArgument && CommandName.Length == 0 ? word : CommandName,
        };
    }

    public string FindFileTakenForPattern(string word) =>
        IsOption(word) && ReadOption(word).Kind is Argument.Pattern or Argument.Path ? AssumedPattern : "";

    public string RemoveJoinedLetters(string word) =>
        IsOption(word) ? word[ReadOption(word).LettersToRemove..] : word;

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

    private ExpectedArgument Advance(string word) => this switch
    {
        { RedirectTarget: not Argument.None } => this with { RedirectTarget = Argument.None },
        { OptionValue: Argument.Text or Argument.ExtraFile } => this with { OptionValue = Argument.None },
        { OptionValue: not Argument.None } => this with
        {
            OptionValue = Argument.None,
            Positional = Argument.Path,
        },
        { IsStartedByFind: true } when word == ";" || (IsAfterFoundFiles && word == "+") => StartProgram(Find),
        { Program.IsGrep: true, HasEndedOptions: false } when word == EndOfOptions =>
            this with { HasEndedOptions = true },
        _ when Program.ProgramMarks.Contains(word) => this with { Start = ProgramStart.AtAnyWord },
        _ when IsOption(word) => AfterOption(ReadOption(word)),
        _ => AdvancePastPositional(word),
    };

    private ExpectedArgument AdvancePastPositional(string word) => this switch
    {
        { Positional: Argument.Text } => this,
        { Program.IsGrep: true, Positional: Argument.Pattern } =>
            this with { Positional = Argument.Path, AssumedPattern = word },
        { Start: not ProgramStart.Never, Positional: Argument.Path }
            when Programs.TryGetValue(word, out ProgramArguments? program) =>
            StartProgram(program) with { IsStartedByFind = IsStartedByFind || Program == Find },
        { Start: ProgramStart.AtGitCommand } =>
            this with { Program = GitCommand, Start = GitCommand.Start },
        _ => this with { Positional = Argument.Path },
    };

    private static ExpectedArgument StartProgram(ProgramArguments program) =>
        FirstOfCommand with { Program = program, Positional = program.First, Start = program.Start };

    private bool IsOption(string word)
    {
        bool isValue = RedirectTarget != Argument.None || OptionValue != Argument.None;
        bool isPositionalOfGrep = Program.IsGrep && (HasEndedOptions || word is StandardInput or EndOfOptions);
        return word.StartsWith('-') && !isValue && !isPositionalOfGrep;
    }

    private ExpectedArgument AfterOption(GivenOption option) => option switch
    {
        { Kind: Argument.Standalone } => this with { Positional = Argument.Path },
        { Kind: Argument.Pattern or Argument.Path, HasValue: true } => this with { Positional = Argument.Path },
        _ => this with { OptionValue = option.HasValue ? Argument.None : option.Kind },
    };

    private GivenOption ReadOption(string word)
    {
        Match parts = OptionParts().Match(word);
        return Program.Options.TryGetValue(Program.CompleteName(parts.Groups["name"].Value), out Argument kind)
            ? new GivenOption(kind, parts.Groups["value"].Success, LettersToRemove: 0)
            : ReadFirstLetterWithValue(word);
    }

    private GivenOption ReadFirstLetterWithValue(string word)
    {
        Capture? taker = JoinedLetters().Match(word).Groups["letter"].Captures
            .Take(Program.MaxJoinedLetters)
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

    [GeneratedRegex(@"\A(?<name>--?[\w-]+)((?<value>[=:].*)|\z)",
        RegexOptions.ExplicitCapture | RegexOptions.Singleline)]
    private static partial Regex OptionParts();

    [GeneratedRegex(@"\A-(?<letter>\w)+", RegexOptions.ExplicitCapture)]
    private static partial Regex JoinedLetters();

    private enum ProgramStart
    {
        Never,
        AtGitCommand,
        AtAnyWord,
    }

    private sealed record GivenOption(Argument Kind, bool HasValue, int LettersToRemove);

    private sealed record ProgramArguments(Argument First, IReadOnlyDictionary<string, Argument> Options)
    {
        public int MaxJoinedLetters { get; init; } = int.MaxValue;

        public bool IsGrep { get; init; }

        public ProgramStart Start { get; init; } = ProgramStart.Never;

        public IReadOnlyList<string> ProgramMarks { get; init; } = [];

        public string CompleteName(string name)
        {
            bool isAbbreviated =
                IsGrep && name.StartsWith("--", StringComparison.Ordinal) && !Options.ContainsKey(name);
            return isAbbreviated
                ? Options.Keys.FirstOrDefault(option => option.StartsWith(name, StringComparison.Ordinal), name)
                : name;
        }
    }
}

public enum Argument
{
    None,
    Path,
    Folder,
    Pattern,
    Standalone,
    Text,
    ExtraFile,
}
