using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Running;

public sealed record FinalsStanding(
    IReadOnlyList<ModelChoice> Models,
    IReadOnlyList<WrapperRuns> ScreenOrder,
    IReadOnlyList<Wrapper> Finalists,
    IReadOnlyList<RunResult> Runs)
{
    public static readonly IReadOnlyList<ReviewMethod> Methods = [ReviewMethod.Handoff, ReviewMethod.Continuous];

    private static readonly int[] EveryRepeat = [1, 2, 3];

    private static readonly int[] ScreenRepeat = [1];

    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public IReadOnlyList<ModelChoice> Skipped { get; init; } = [];

    public IReadOnlyList<FinalsPair> FellBack { get; init; } = [];

    public IReadOnlyList<FinalsPair> ScreenFellBack { get; init; } = [];

    public IReadOnlyList<RunScore> Scores { get; init; } = [];

    public IReadOnlyDictionary<ModelChoice, int> ContextSizes { get; init; } = new Dictionary<ModelChoice, int>();

    public bool HasEveryRun =>
        Finalists.All(wrapper => Models.All(model => Methods.All(method => HasAll(wrapper, model, method))))
        && FellBack.All(pair => HasAll(pair.Wrapper, pair.Model, ReviewMethod.WithoutSkills));

    public bool HasSubagents(Wrapper wrapper) =>
        SubagentSupport.For(wrapper) is Built && !WithoutSubagents.Contains(wrapper);

    public IReadOnlyList<int> ListRepeats(Wrapper wrapper, ModelChoice model, ReviewMethod method) =>
        (method, Skipped.Contains(model)) switch
        {
            (ReviewMethod.WithoutSkills, _) => ListRepeatsWithoutSkills(new FinalsPair(wrapper, model)),
            (ReviewMethod.Continuous, false) when HasSubagents(wrapper) => EveryRepeat,
            (ReviewMethod.Continuous, _) => [],
            (_, true) => ScreenRepeat,
            _ => EveryRepeat,
        };

    public int CountWanted(Wrapper wrapper, ModelChoice model, ReviewMethod method) =>
        ListRepeats(wrapper, model, method).Count * ScreenTickets.Names.Count;

    public IReadOnlyList<RunResult> Select(Wrapper wrapper, ModelChoice model, ReviewMethod method)
    {
        string setup = StageCall.CreateSetup(model, wrapper, method).FolderName;
        IReadOnlyList<int> repeats = ListRepeats(wrapper, model, method);
        return [.. Runs.Where(run => run.Setup == setup && repeats.Contains(run.Repeat))];
    }

    private bool HasAll(Wrapper wrapper, ModelChoice model, ReviewMethod method) =>
        Select(wrapper, model, method).Count == CountWanted(wrapper, model, method);

    private int[] ListRepeatsWithoutSkills(FinalsPair pair) =>
        (pair.CanRunWithoutSkills, FellBack.Contains(pair), ScreenFellBack.Contains(pair)) switch
        {
            (false, _, _) => [],
            (_, true, _) => EveryRepeat,
            (_, _, true) => ScreenRepeat,
            _ => [],
        };
}

public sealed record FinalsPair(Wrapper Wrapper, ModelChoice Model)
{
    public bool CanRunWithoutSkills =>
        StageCall.CreateSetup(Model, Wrapper, ReviewMethod.WithoutSkills).RefuseUnbuilt().Length == 0;
}
