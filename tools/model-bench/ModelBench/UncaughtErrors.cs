namespace ModelBench;

public static class UncaughtErrors
{
    public static async Task<ExitCode> RunAndPrintErrorsAsync(Func<Task<ExitCode>> run, TextWriter errors)
    {
        try
        {
            return await run();
        }
        catch (Exception exception)
        {
            await errors.WriteLineAsync(Printable.Clean(exception.ToString()));
            return ExitCode.Stopped;
        }
    }
}
