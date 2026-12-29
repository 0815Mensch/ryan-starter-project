namespace ModelBench.Local;

// What one answer says about its call.
internal sealed record ModelAnswer(long Input, long Output, long CacheRead, bool IsTooLong, bool HasError)
{
    public long PromptTokens => Input + CacheRead;
}
