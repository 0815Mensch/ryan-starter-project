namespace ModelBench.Sessions;

internal sealed class OutputBudget(long limit)
{
    private readonly TaskCompletionSource _overflow =
        new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly Lock _lock = new Lock();

    private long _left = limit;

    public Task Overflow => _overflow.Task;

    public int Take(int length)
    {
        lock (_lock)
        {
            int taken = (int)Math.Min(length, _left);
            _left -= taken;
            if (taken < length)
            {
                _overflow.TrySetResult();
            }

            return taken;
        }
    }
}
