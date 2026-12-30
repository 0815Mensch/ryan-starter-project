using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Running;

/// <summary>What the finals know: the screen order, its finalists and their current runs.</summary>
public sealed record FinalsStanding(
    IReadOnlyList<ModelChoice> Models,
    IReadOnlyList<WrapperRuns> ScreenOrder,
    IReadOnlyList<Wrapper> Finalists,
    IReadOnlyList<RunResult> Runs)
{
    public static readonly IReadOnlyList<ReviewMethod> Methods =
        [ReviewMethod.WithoutSkills, ReviewMethod.Handoff, ReviewMethod.Continuous];

    private static readonly int[] EveryRepeat = [1, 2, 3];

    private static readonly int[] ScreenRepeat = [1];

    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public IReadOnlyList<SkippedHalf> Skipped { get; init; } = [];

    public IReadOnlyList<RunScore> Scores { get; init; } = [];

    public IReadOnlyDictionary<ModelChoice, int> ContextSizes { get; init; } = new Dictionary<ModelChoice, int>();

    public bool HasEveryRun => Finalists.All(wrapper => Models.All(model => Methods.All(method =>
        Select(wrapper, model, method).Count == CountWanted(wrapper, model, method))));

    public bool HasSubagents(Wrapper wrapper) =>
        SubagentSupport.For(wrapper) is Built && !WithoutSubagents.Contains(wrapper);

    public bool IsSkipped(ModelChoice model, ReviewMethod method)
    {
        ReviewMethod half = method == ReviewMethod.Continuous ? ReviewMethod.Handoff : method;
        return Skipped.Contains(new SkippedHalf(model, half));
    }

    public IReadOnlyList<int> ListRepeats(Wrapper wrapper, ModelChoice model, ReviewMethod method) =>
        (method, IsSkipped(model, method)) switch
        {
            (ReviewMethod.Continuous, false) when HasSubagents(wrapper) => EveryRepeat,
            (ReviewMethod.Continuous, _) => [],
            (_, true) => ScreenRepeat,
            _ => EveryRepeat,
        };

    public int CountWanted(Wrapper wrapper, ModelChoice model, ReviewMethod method) =>
        ListRepeats(wrapper, model, method).Count * FirstStage.TicketNames.Count;

    public IReadOnlyList<RunResult> Select(Wrapper wrapper, ModelChoice model, ReviewMethod method)
    {
        string setup = StageCall.CreateSetup(model, wrapper, method).FolderName;
        IReadOnlyList<int> repeats = ListRepeats(wrapper, model, method);
        return [.. Runs.Where(run => run.Setup == setup && repeats.Contains(run.Repeat))];
    }
}

/// <param name="Model">The model that no finalist passed a screen run with.</param>
/// <param name="Half">Without skills, or handoff for the whole half with skills.</param>
public sealed record SkippedHalf(ModelChoice Model, ReviewMethod Half);
