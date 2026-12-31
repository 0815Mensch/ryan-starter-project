namespace ModelBench.Local;

internal sealed record ModelAnswer(long Input, long Output, long CacheRead, bool IsTooLong, bool HasError)
{
    public bool IsWhole { get; init; }

    public bool IsPromptRefused { get; init; }

    public string Text { get; init; } = "";

    public long PromptTokens => Input + CacheRead;
}
