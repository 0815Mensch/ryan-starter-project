using ModelBench.Judging;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public abstract record TwoBest
{
    private const int PairSize = 2;

    public static readonly IReadOnlySet<Wrapper> WithoutSubagents = new HashSet<Wrapper>();

    public static TwoBest Choose(IReadOnlyList<WrapperRuns> ordered, IReadOnlySet<Wrapper> withoutSubagents) =>
        Pick(
            ordered,
            runs => !withoutSubagents.Contains(runs.Wrapper),
            "fewer than two wrappers with a passed run are not known to lack subagents.");

    // Shown beside the recorded pair for comparison only; it is never written to two-best.txt.
    public static TwoBest ChooseIgnoringSubagents(IReadOnlyList<WrapperRuns> ordered) =>
        Pick(ordered, _ => true, "fewer than two wrappers have a passed run.");

    private static TwoBest Pick(
        IReadOnlyList<WrapperRuns> ordered,
        Func<WrapperRuns, bool> eligible,
        string whyNot)
    {
        Wrapper[] able =
        [
            .. ordered
                .Where(runs => runs.Passed > 0 && eligible(runs))
                .Select(runs => runs.Wrapper)
                .Take(PairSize),
        ];
        return able.Length == PairSize
            ? new Pair(First: able[0], Second: able[1])
            : new NoPair(whyNot);
    }
}

public sealed record Pair(Wrapper First, Wrapper Second) : TwoBest;

public sealed record NoPair(string Why) : TwoBest;
