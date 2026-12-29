namespace ModelBench.Local;

internal sealed record ModelAnswer(long Input, long Output, long CacheRead, bool IsTooLong, bool HasError)
{
    public long PromptTokens => Input + CacheRead;
}
