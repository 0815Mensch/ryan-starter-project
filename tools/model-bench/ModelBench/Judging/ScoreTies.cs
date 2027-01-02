namespace ModelBench.Judging;

internal static class ScoreTies
{
    private const int TieTenths = 3;

    private const int TenthsPerPoint = 10;

    public static IEnumerable<IEnumerable<T>> Split<T>(IEnumerable<T> rows, Func<T, decimal> sum, decimal count)
    {
        T[] left = [.. rows.OrderByDescending(sum)];
        while (left.Length > 0)
        {
            decimal best = sum(left[0]);
            T[] tied =
            [
                .. left.TakeWhile(row =>
                    JudgedScore.RoundSum(TenthsPerPoint * (best - sum(row))) <= TieTenths * count),
            ];
            yield return tied;
            left = left[tied.Length..];
        }
    }
}
