using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class BubblewrapOrSkip
{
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

        Assert.SkipUnless(
            outcome is Finished { ExitCode: 0 },
            $"Bubblewrap cannot start on this computer: {outcome.Errors.Trim()}");
    }
}
