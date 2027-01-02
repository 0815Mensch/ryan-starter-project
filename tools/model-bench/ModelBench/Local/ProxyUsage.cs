namespace ModelBench.Local;

public sealed record ProxyUsage(
    int Requests,
    long Input,
    long Output,
    long CacheRead,
    long LargestPromptTokens,
    ProxyStop Stop,
    bool HasServerError)
{
    public static readonly ProxyUsage None = new ProxyUsage(
        Requests: 0,
        Input: 0,
        Output: 0,
        CacheRead: 0,
        LargestPromptTokens: 0,
        Stop: ProxyStop.None,
        HasServerError: false);

    public bool HasAnswered { get; init; }

    public bool HasCrashedLast { get; init; }

    public bool IsPromptRefused { get; init; }
}

public enum ProxyStop
{
    None,
    TurnCap,
    ContextLimit,
    Unreachable,
}
