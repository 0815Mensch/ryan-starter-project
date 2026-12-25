namespace ModelBench;

public sealed record Usage(long Input, long Output, long CacheWrite, long CacheRead, decimal? Cost)
{
    public static readonly Usage None = new(Input: 0, Output: 0, CacheWrite: 0, CacheRead: 0, Cost: null);

    public static Usage operator +(Usage first, Usage second) => new(
        Input: first.Input + second.Input,
        Output: first.Output + second.Output,
        CacheWrite: first.CacheWrite + second.CacheWrite,
        CacheRead: first.CacheRead + second.CacheRead,
        Cost: first.Cost is null ? second.Cost : first.Cost + (second.Cost ?? 0));
}
