using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public sealed partial record ExpectedArgument
{
    private static readonly Dictionary<string, Argument> NoOptions = [];

    private static readonly Dictionary<string, Argument> GrepOptions = CreateOptions(
        text: ["-A", "-B", "-C", "-m", "--include", "--exclude", "--exclude-dir"],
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
                text: ["-A", "-B", "-C", "-m", "-t", "-T", "-g", "--type", "--glob"],
                pattern: ["-e", "--regexp"],
                path: ["-f", "--file", "--files"])),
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
                text: ["--filter", "--filter-query", "--filter-class", "--filter-method", "--filter-namespace"],
                pattern: [],
                path: [])),
            ["git"] = new ProgramArguments(Argument.Path, CreateOptions(
                text: ["-m", "--message", "--format", "--pretty", "--grep", "-S", "-G"],
                pattern: [],
                path: [])),
        };

    public static readonly ExpectedArgument FirstOfCommand = new ExpectedArgument();

    private ProgramArguments Program { get; init; } = OtherProgram;

    private Argument Positional { get; init; } = Argument.Path;

    private Argument OptionValue { get; init; } = Argument.None;

    private Argument RedirectTarget { get; init; } = Argument.None;

    public ExpectedArgument AfterRedirect(Argument target) => this with { RedirectTarget = target };

    public Argument Classify(string word) => this switch
    {
        { RedirectTarget: not Argument.None } => RedirectTarget,
        { OptionValue: not Argument.None } => OptionValue,
        _ when IsOption(word) => FindOption(word) == Argument.None ? Argument.Path : FindOption(word),
        _ => Positional,
    };

    public ExpectedArgument After(string word) => this switch
    {
        { RedirectTarget: not Argument.None } => this with { RedirectTarget = Argument.None },
        { OptionValue: Argument.Text } => this with { OptionValue = Argument.None },
        { OptionValue: not Argument.None } => this with
        {
            OptionValue = Argument.None,
            Positional = Argument.Path,
        },
        _ when IsOption(word) => this with { OptionValue = HasValue(word) ? Argument.None : FindOption(word) },
        { Positional: Argument.Text } => this,
        { Positional: Argument.Path } when Programs.TryGetValue(word, out ProgramArguments? program) =>
            this with { Program = program, Positional = program.First },
        _ => this with { Positional = Argument.Path },
    };

    private static Dictionary<string, Argument> CreateOptions(string[] text, string[] pattern, string[] path) =>
        text.Select(name => KeyValuePair.Create(name, Argument.Text))
            .Concat(pattern.Select(name => KeyValuePair.Create(name, Argument.Pattern)))
            .Concat(path.Select(name => KeyValuePair.Create(name, Argument.Path)))
            .ToDictionary(StringComparer.Ordinal);

    private static bool IsOption(string word) => word.StartsWith('-');

    private static bool HasValue(string word) => OptionParts().Match(word).Groups["value"].Success;

    private Argument FindOption(string word)
    {
        Match parts = OptionParts().Match(word);
        string lastOfJoinedLetters = $"-{parts.Groups["letter"].Value}";
        return Program.Options.TryGetValue(parts.Groups["name"].Value, out Argument kind)
            ? kind
            : Program.Options.GetValueOrDefault(lastOfJoinedLetters, Argument.None);
    }

    [GeneratedRegex(@"\A(?<name>-\w*(?<letter>\w)|--[\w-]+)((?<value>[=:].*)|\z)",
        RegexOptions.ExplicitCapture | RegexOptions.Singleline)]
    private static partial Regex OptionParts();

    private sealed record ProgramArguments(Argument First, IReadOnlyDictionary<string, Argument> Options);
}

public enum Argument
{
    None,
    Path,
    Folder,
    Pattern,
    Text,
}
