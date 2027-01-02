namespace ModelBench;

public static class UncaughtErrors
{
    public static async Task<ExitCode> PrintAsync(Func<Task<ExitCode>> run, TextWriter errors)
    {
        try
        {
            return await run();
        }

        // An error nobody expected can quote text from a sandbox, and the runtime would print it as it is.
        catch (Exception exception)
        {
            await errors.WriteLineAsync(Printable.Clean(exception.ToString()));
            return ExitCode.Stopped;
        }
    }
}
