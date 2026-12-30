using ModelBench.Judging;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public abstract record TwoBest
{
    private const int PairSize = 2;

    public static readonly IReadOnlySet<Wrapper> WithoutSubagents = new HashSet<Wrapper>();

    public static TwoBest Choose(IReadOnlyList<WrapperRuns> ordered, IReadOnlySet<Wrapper> withoutSubagents)
    {
        Wrapper[] able =
        [
            .. ordered
                .Where(runs => runs.Counted > 0 && !withoutSubagents.Contains(runs.Wrapper))
                .Select(runs => runs.Wrapper)
                .Take(PairSize),
        ];
        return able.Length == PairSize
            ? new Pair(First: able[0], Second: able[1])
            : new NoPair("fewer than two wrappers with a counted run are not known to lack subagents.");
    }
}

public sealed record Pair(Wrapper First, Wrapper Second) : TwoBest;

public sealed record NoPair(string Why) : TwoBest;
