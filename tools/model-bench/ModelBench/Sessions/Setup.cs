using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions;

public sealed partial record Setup(ModelChoice Writer, ReviewerChoice Reviewer, ReviewMethod Method)
{
    private const string Form = "writer[@level][/reviewer[@level]][+skills[-continuous]][~wrapper]";

    private static readonly Dictionary<ReviewMethod, string> MethodParts = new Dictionary<ReviewMethod, string>
    {
        [ReviewMethod.WithoutSkills] = "",
        [ReviewMethod.Handoff] = "+skills",
        [ReviewMethod.Continuous] = "+skills-continuous",
    };

    public WrapperChoice Wrapper { get; init; } = new NotNamed();

    public Wrapper LocalWrapper => Wrapper is Named named ? named.Value : Wrappers.Wrapper.ClaudeCode;

    public bool UsesSkills => Method != ReviewMethod.WithoutSkills;

    public bool HasLocalRole => Writer.IsLocal || Reviewer.IsLocal;

    public bool HasClaudeRole => !Writer.IsLocal || Reviewer is WithReviewer { IsLocal: false };

    public string FolderName =>
        $"{Writer}{Reviewer.FolderPart}{MethodParts[Method]}{WrapperPart}".Replace(':', '=');

    public static Setup FromFolderName(string folderName) =>
        Parse(folderName.Replace(',', '/').Replace('=', ':')).Resolve(Wrappers.Wrapper.ClaudeCode);

    public static Setup Parse(string text)
    {
        Match match = SetupPattern().Match(text);
        if (!match.Success)
        {
            throw new FormatException($"Not a setup: \"{text}\". It is written {Form}.");
        }

        Group wrapper = match.Groups["wrapper"];
        ModelChoice writer = ModelChoice.Parse(match.Groups["writer"].Value);
        ReviewMethod method = MethodParts.Single(part => part.Value == match.Groups["method"].Value).Key;
        Setup setup = new Setup(writer, ReadReviewer(match.Groups["reviewer"], writer, method), method)
        {
            Wrapper = wrapper.Success ? new Named(WrapperNames.Parse(wrapper.Value)) : new NotNamed(),
        };
        return setup.HasLocalRole || !wrapper.Success
            ? setup
            : throw new FormatException(
                $"Not a setup: \"{text}\". A wrapper is only for a local model: Claude models run in Claude Code.");
    }

    public Setup Resolve(Wrapper recorded) => (Wrapper, HasLocalRole) switch
    {
        (NotNamed, true) => this with { Wrapper = new Named(recorded) },
        _ => this,
    };

    public ModelChoice ModelOf(Role role) =>
        (role, Reviewer) is (Role.Reviewer, WithReviewer reviewer) ? reviewer.Model : Writer;

    public SkillSet WriterSkills => Method switch
    {
        ReviewMethod.Handoff => SkillSet.WithoutSubagents,
        ReviewMethod.Continuous => SkillSet.Full,
        _ => SkillSet.None,
    };

    public CopyKind NeededCopy => UsesSkills ? CopyKind.WithSkills : CopyKind.WithoutSkills;

    public Setup WithoutSkills() => this with
    {
        Method = ReviewMethod.WithoutSkills,
        Reviewer = Reviewer is NoReviewer ? new WithReviewer(Writer) : Reviewer,
    };

    public string RefuseUnbuilt() => RefuseUnbuilt(SkillsLaunches.Usual);

    public string RefuseUnbuilt(SkillsLaunches skillsLaunches) => Refuse(
        "Not built yet",
        new Part(
            UsesSkills && skillsLaunches.Find(LocalWrapper) is Wrappers.Skills.NotBuilt,
            $"skills in the wrapper {WrapperNames.NameOf(LocalWrapper)}"),
        new Part(
            Method == ReviewMethod.Continuous
                && SubagentSupport.For(LocalWrapper) is Wrappers.Subagents.NotBuilt,
            $"a continuous worker in the wrapper {WrapperNames.NameOf(LocalWrapper)}"),
        new Part(
            !UsesSkills && Writer.IsLocal && Reviewer is WithReviewer && LocalWrapper != Wrappers.Wrapper.ClaudeCode,
            "a reviewer for a local writer outside Claude Code, whose session cannot be resumed for a fix"));

    public string RefuseSecondReviewer() => Refuse(
        "Not possible with a continuous worker, which starts its own reviewers",
        new Part(Method == ReviewMethod.Continuous && Reviewer is WithReviewer, "a separate reviewer"));

    public string RefusePlace(BuildPlace place)
    {
        Part local = new Part(HasLocalRole, "a local model");
        return place switch
        {
            BuildPlace.Local => Refuse("Not possible with --builds local", local),
            BuildPlace.Bubblewrap => Refuse("Not possible with --builds bwrap", local),
            _ => "",
        };
    }

    private string WrapperPart =>
        LocalWrapper == Wrappers.Wrapper.ClaudeCode ? "" : $"~{WrapperNames.NameOf(LocalWrapper)}";

    private static ReviewerChoice ReadReviewer(Group named, ModelChoice writer, ReviewMethod method)
    {
        if (!named.Success)
        {
            return new NoReviewer();
        }

        ModelChoice reviewer = ModelChoice.Parse(named.Value);
        bool isWhoReviewsAnyway = method != ReviewMethod.WithoutSkills && reviewer == writer;
        return isWhoReviewsAnyway ? new NoReviewer() : new WithReviewer(reviewer);
    }

    private static string Refuse(string reason, params Part[] parts)
    {
        string[] used = [.. parts.Where(part => part.IsUsed).Select(part => part.Name)];
        return used.Length == 0 ? "" : $"{reason}: a setup with {string.Join(", ", used)}.";
    }

    [GeneratedRegex(
        @"\A(?<writer>[^/+~]+)(/(?<reviewer>[^/+~]+))?(?<method>\+skills(-continuous)?)?(~(?<wrapper>[^~]+))?\z",
        RegexOptions.ExplicitCapture)]
    private static partial Regex SetupPattern();

    private sealed record Part(bool IsUsed, string Name);
}

public enum ReviewMethod
{
    WithoutSkills,
    Handoff,
    Continuous,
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
