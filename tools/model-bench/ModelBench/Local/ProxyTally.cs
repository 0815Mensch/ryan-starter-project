namespace ModelBench.Local;

// What the proxy has seen so far. A wrapper may ask several things at once.
internal sealed class ProxyTally(int contextSize)
{
    private readonly Lock _lock = new Lock();

    private ProxyUsage _usage = ProxyUsage.None;

    public ProxyUsage Usage
    {
        get
        {
            lock (_lock)
            {
                return _usage;
            }
        }
    }

    public bool TryCountRequest(RequestCap cap)
    {
        lock (_lock)
        {
            if (cap is AtMost most && _usage.Requests >= most.Requests)
            {
                Stop(ProxyStop.TurnCap);
                return false;
            }

            _usage = _usage with { Requests = _usage.Requests + 1 };
            return true;
        }
    }

    public void Add(ModelAnswer answer)
    {
        lock (_lock)
        {
            _usage = _usage with
            {
                Input = _usage.Input + answer.Input,
                Output = _usage.Output + answer.Output,
                CacheRead = _usage.CacheRead + answer.CacheRead,
                LargestPromptTokens = Math.Max(_usage.LargestPromptTokens, answer.PromptTokens),
                HasServerError = _usage.HasServerError || answer.HasError,
            };
            if (answer.IsTooLong || answer.PromptTokens + answer.Output >= contextSize)
            {
                Stop(ProxyStop.ContextLimit);
            }
        }
    }

    public void AddServerError()
    {
        lock (_lock)
        {
            _usage = _usage with { HasServerError = true };
        }
    }

    // A server that is gone outweighs a limit the session reached before.
    public void AddUnreachable()
    {
        lock (_lock)
        {
            _usage = _usage with { Stop = ProxyStop.Unreachable };
        }
    }

    private void Stop(ProxyStop stop)
    {
        if (_usage.Stop == ProxyStop.None)
        {
            _usage = _usage with { Stop = stop };
        }
    }
}
