namespace ModelBench.Local;

internal sealed class ProxyTally(int contextSize)
{
    private readonly Lock _lock = new Lock();

    private ProxyUsage _usage = ProxyUsage.None;

    private int _errorsInARow;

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

    public RequestCount CountRequest(RequestCap cap)
    {
        lock (_lock)
        {
            if (cap is AtMost limit && _errorsInARow >= limit.ErrorsInARow)
            {
                return RequestCount.ServerKeepsFailing;
            }

            if (cap is AtMost most && _usage.Requests >= most.Requests)
            {
                Stop(ProxyStop.TurnCap);
                return RequestCount.TurnCapReached;
            }

            _usage = _usage with { Requests = _usage.Requests + 1 };
            return RequestCount.Counted;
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
                HasAnswered = _usage.HasAnswered || (answer.IsWhole && !answer.HasError && !answer.IsTooLong),
            };
            CountErrorsInARow(answer);
            if (answer.IsTooLong || answer.PromptTokens + answer.Output >= contextSize)
            {
                Stop(ProxyStop.ContextLimit);
            }
        }
    }

    public void AddUnreachable()
    {
        lock (_lock)
        {
            _usage = _usage with { Stop = ProxyStop.Unreachable };
        }
    }

    private void CountErrorsInARow(ModelAnswer answer)
    {
        if (answer.HasError)
        {
            _errorsInARow++;
        }
        else if (answer.IsWhole)
        {
            _errorsInARow = 0;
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

internal enum RequestCount
{
    Counted,
    TurnCapReached,
    ServerKeepsFailing,
}
