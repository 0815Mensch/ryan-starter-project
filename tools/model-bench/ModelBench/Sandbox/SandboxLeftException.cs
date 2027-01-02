namespace ModelBench.Sandbox;

public sealed class SandboxLeftException : Exception
{
    public SandboxLeftException()
    {
    }

    public SandboxLeftException(string message)
        : base(message)
    {
    }

    public SandboxLeftException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public static void ThrowIfAnyIn(AggregateException? failures)
    {
        SandboxLeftException[] left = [.. failures?.InnerExceptions.OfType<SandboxLeftException>() ?? []];
        if (left.Length > 0)
        {
            throw new SandboxLeftException(string.Join('\n', left.Select(each => each.Message)), failures);
        }
    }
}
