namespace ModelBench.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public static class ProcessEnvironment
{
    public const string Name = "Tests that change the process environment";

    public static string TempVariable => OperatingSystem.IsWindows() ? "TMP" : "TMPDIR";

    public static void RunWith(string variable, string value, Action action)
    {
        string? before = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, value);
        try
        {
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, before);
        }
    }
}
