using ModelBench.Judging;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public static class Finalists
{
    private const int Sure = 2;

    private const int FewerRunsAllowed = 1;

    public static IReadOnlyList<Wrapper> Choose(IReadOnlyList<WrapperRuns> ordered)
    {
        WrapperRuns[] able = [.. ordered.Where(runs => runs.Counted > 0)];
        bool hasCloseThird = able.Length > Sure && able[Sure - 1].Counted - able[Sure].Counted <= FewerRunsAllowed;
        return [.. able.Take(hasCloseThird ? Sure + 1 : Sure).Select(runs => runs.Wrapper)];
    }
}
