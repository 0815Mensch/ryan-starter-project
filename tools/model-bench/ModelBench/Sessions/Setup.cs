using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Sessions;

public sealed partial record Setup(ModelChoice Writer, ReviewerChoice Reviewer, bool UsesSkills)
{
    private const string Form = "writer[@level][/reviewer[@level]][+skills][~wrapper]";

    public WrapperChoice Wrapper { get; init; } = new NotNamed();

    public Wrapper LocalWrapper => Wrapper is Named named ? named.Value : Winners.NoneRecorded.WithoutSkills;

    public bool HasLocalRole => Writer.IsLocal || Reviewer.IsLocal;

    public string FolderName =>
        $"{Writer}{Reviewer.FolderPart}{(UsesSkills ? "+skills" : "")}{WrapperPart}".Replace(':', '=');

    public static Setup FromFolderName(string folderName) =>
        Parse(folderName.Replace(',', '/').Replace('=', ':')).Resolve(Winners.NoneRecorded);

    public static Setup Parse(string text)
    {
        Match match = SetupPattern().Match(text);
        if (!match.Success)
        {
            throw new FormatException($"Not a setup: \"{text}\". It is written {Form}.");
        }

        Group reviewer = match.Groups["reviewer"];
        Group wrapper = match.Groups["wrapper"];
        Setup setup = new Setup(
            ModelChoice.Parse(match.Groups["writer"].Value),
            reviewer.Success ? new WithReviewer(ModelChoice.Parse(reviewer.Value)) : new NoReviewer(),
            UsesSkills: match.Groups["skills"].Success)
        {
            Wrapper = wrapper.Success ? new Named(WrapperNames.Parse(wrapper.Value)) : new NotNamed(),
        };
        return setup.HasLocalRole || !wrapper.Success
            ? setup
            : throw new FormatException(
                $"Not a setup: \"{text}\". A wrapper is only for a local model: Claude models run in Claude Code.");
    }

    public Setup Resolve(Winners recorded) => (Wrapper, HasLocalRole) switch
    {
        (NotNamed, true) => this with
        {
            Wrapper = new Named(UsesSkills ? recorded.WithSkills : recorded.WithoutSkills),
        },
        _ => this,
    };

    public ModelChoice ModelOf(Role role) =>
        (role, Reviewer) is (Role.Reviewer, WithReviewer reviewer) ? reviewer.Model : Writer;

    public CopyKind NeededCopy => UsesSkills ? CopyKind.WithSkills : CopyKind.WithoutSkills;

    public string RefuseUnbuilt() => Refuse(
        "Not built yet",
        new Part(!WrapperLaunches.IsBuilt(LocalWrapper), $"the wrapper {WrapperNames.NameOf(LocalWrapper)}"),
        new Part(
            UsesSkills && SkillsLaunches.For(LocalWrapper) is NotBuilt,
            $"skills in the wrapper {WrapperNames.NameOf(LocalWrapper)}"),
        new Part(
            Writer.IsLocal && Reviewer is WithReviewer && LocalWrapper != Wrappers.Wrapper.ClaudeCode,
            "a reviewer for a local writer outside Claude Code, whose session cannot be resumed for a fix"));

    public string RefusePlace(BuildPlace place)
    {
        Part local = new Part(HasLocalRole, "a local model");
        return place switch
        {
            BuildPlace.Local => Refuse("Not possible with --builds local", local),
            BuildPlace.Bubblewrap =>
                Refuse("Not possible with --builds bwrap", new Part(UsesSkills, "skills"), local),
            _ => "",
        };
    }

    private string WrapperPart =>
        LocalWrapper == Wrappers.Wrapper.ClaudeCode ? "" : $"~{WrapperNames.NameOf(LocalWrapper)}";

    private static string Refuse(string reason, params Part[] parts)
    {
        string[] used = [.. parts.Where(part => part.IsUsed).Select(part => part.Name)];
        return used.Length == 0 ? "" : $"{reason}: a setup with {string.Join(", ", used)}.";
    }

    [GeneratedRegex(
        @"\A(?<writer>[^/+~]+)(/(?<reviewer>[^/+~]+))?(?<skills>\+skills)?(~(?<wrapper>[^~]+))?\z",
        RegexOptions.ExplicitCapture)]
    private static partial Regex SetupPattern();

    private sealed record Part(bool IsUsed, string Name);
}

public abstract record ReviewerChoice(string FolderPart, bool IsLocal);

public sealed record NoReviewer() : ReviewerChoice(FolderPart: "", IsLocal: false);

public sealed record WithReviewer(ModelChoice Model)
    : ReviewerChoice(FolderPart: $",{Model}", IsLocal: Model.IsLocal);

public sealed partial record ModelChoice(string Name, string Level)
{
    private static readonly string[] ClaudeLevels = ["low", "medium", "high", "xhigh", "max"];

    public const string ThinkingOff = "nothink";

    public const string ThinkingOn = "think";

    private static readonly string[] LocalLevels = [ThinkingOff, ThinkingOn];

    private static readonly string[] ClaudeNames = ["haiku", "sonnet", "opus", "fable"];

    public bool IsLocal => IsLocalName(Name);

    public bool IsThinkingSwitch => Level is ThinkingOff or ThinkingOn;

    public static ModelChoice Parse(string text)
    {
        Match match = ModelPattern().Match(text);
        string name = match.Groups["name"].Value;
        string[] levels = IsLocalName(name) ? LocalLevels : ClaudeLevels;
        Group named = match.Groups["level"];
        string level = named.Success ? named.Value : levels[0];
        return match.Success && levels.Contains(level)
            ? new ModelChoice(name, level)
            : throw new FormatException(
                $"Not a model: \"{text}\". It is written model[@level], with a level of {string.Join(", ", levels)}.");
    }

    public static bool IsLocalName(string name) =>
        !ClaudeNames.Contains(name) && !name.StartsWith("claude-", StringComparison.Ordinal);

    public override string ToString() => $"{Name}@{Level}";

    [GeneratedRegex(@"\A(?<name>[A-Za-z0-9][A-Za-z0-9._:-]*)(@(?<level>[^@]+))?\z", RegexOptions.ExplicitCapture)]
    private static partial Regex ModelPattern();
}
