using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Sessions;

public sealed partial record Setup(ModelChoice Writer, ReviewerChoice Reviewer, bool UsesSkills)
{
    private const string Form = "writer[@level][/reviewer[@level]][+skills]";

    public string FolderName => $"{Writer}{Reviewer.FolderPart}{(UsesSkills ? "+skills" : "")}".Replace(':', '=');

    public static Setup FromFolderName(string folderName) => Parse(folderName.Replace(',', '/').Replace('=', ':'));

    public static Setup Parse(string text)
    {
        Match match = SetupPattern().Match(text);
        if (!match.Success)
        {
            throw new FormatException($"Not a setup: \"{text}\". It is written {Form}.");
        }

        Group reviewer = match.Groups["reviewer"];
        return new Setup(
            ModelChoice.Parse(match.Groups["writer"].Value),
            reviewer.Success ? new WithReviewer(ModelChoice.Parse(reviewer.Value)) : new NoReviewer(),
            UsesSkills: match.Groups["skills"].Success);
    }

    public ModelChoice ModelOf(Role role) =>
        (role, Reviewer) is (Role.Reviewer, WithReviewer reviewer) ? reviewer.Model : Writer;

    public CopyKind NeededCopy => UsesSkills ? CopyKind.WithSkills : CopyKind.WithoutSkills;

    public string RefuseUnbuilt() => Refuse("Not built yet", [LocalPart]);

    public string RefusePlace(BuildPlace place) =>
        place == BuildPlace.Bubblewrap ? Refuse("Not possible with --builds bwrap", ListSpecialParts()) : "";

    private static string Refuse(string reason, IReadOnlyList<Part> parts)
    {
        string[] used = [.. parts.Where(part => part.IsUsed).Select(part => part.Name)];
        return used.Length == 0 ? "" : $"{reason}: a setup with {string.Join(", ", used)}.";
    }

    private Part LocalPart => new Part(Writer.IsLocal || Reviewer.IsLocal, "a local model");

    private Part[] ListSpecialParts() => [new Part(UsesSkills, "skills"), LocalPart];

    [GeneratedRegex(@"\A(?<writer>[^/+]+)(/(?<reviewer>[^/+]+))?(?<skills>\+skills)?\z", RegexOptions.ExplicitCapture)]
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
