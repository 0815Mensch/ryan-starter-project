using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class BubblewrapOrSkip
{
    // The CI workflow sets it.
    private const string NeededVariable = "BUBBLEWRAP_NEEDED";

    public static async Task StartAsync()
    {
        ProcessRequest smallest = new ProcessRequest(
            FileName: "bwrap",
            Arguments: ["--unshare-all", "--unshare-user", "--ro-bind", "/", "/", "true"],
            Environment: new Dictionary<string, string>(),
            Folder: Path.GetTempPath(),
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1));

        ProcessOutcome outcome = await ProcessRunner.RunAsync(smallest);

        bool hasStarted = outcome is Finished { ExitCode: 0 };
        bool isNeeded = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(NeededVariable));
        string reason = $"Bubblewrap cannot start on this computer: {outcome.Errors.Trim()}";
        Assert.True(hasStarted || !isNeeded, reason);
        Assert.SkipUnless(hasStarted, reason);
    }
}
