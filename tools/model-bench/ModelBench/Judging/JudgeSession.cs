using System.Globalization;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static class JudgeSession
{
    private static readonly ModelChoice Model = new ModelChoice(Name: "fable", Level: "high");

    public static string Effort => Model.Level;

    public static async Task<JudgeBench> CreateBenchAsync(
        Func<ModelChoice, Task<string>> resolveModelAsync,
        string folder) =>
        new JudgeBench(ModelId: await resolveModelAsync(Model), Folder: folder);

    public static SessionRequest CreateRequest(
        string prompt,
        JudgeBench bench,
        TimeSpan sessionLimit) => new SessionRequest(
        Folder: bench.Folder,
        TempFolder: bench.Folder,
        Model: Model,
        ExactModel: bench.ModelId,
        Role: Role.Judge,
        Prompt: prompt,
        ResumeId: "",
        TurnsLeft: 1,
        TimeLeft: sessionLimit,
        ExtraEnvironment: new Dictionary<string, string>(StringComparer.Ordinal),
        SettingsFile: "",
        Skills: SkillSet.None);

    public static string Describe(SessionOutcome outcome) => outcome switch
    {
        UsageLimited limited when limited.ResetsAt == UsageLimited.UnknownReset =>
            "Usage limit. Give the same command again later.",
        UsageLimited limited => string.Create(
            CultureInfo.InvariantCulture,
            $"Usage limit until {limited.ResetsAt:u}. Give the same command again then."),
        ModelFailed failed => $"The judge's session failed: {failed.Reason}.",
        Broken broken => broken.Reason,
        _ => throw new InvalidOperationException($"Not an end of a judge's session: {outcome}"),
    };
}

public sealed record JudgeBench(string ModelId, string Folder);
