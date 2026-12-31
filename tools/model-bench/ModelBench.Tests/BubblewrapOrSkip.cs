using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class BubblewrapOrSkip
{
    public const string NeededVariable = "BUBBLEWRAP_NEEDED";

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

        string reason = $"Bubblewrap cannot start on this computer: {outcome.Errors.Trim()}";
        BubblewrapTest decision = Decide(
            hasStarted: outcome is Finished { ExitCode: 0 },
            needed: Environment.GetEnvironmentVariable(NeededVariable));

        Assert.False(decision == BubblewrapTest.Fail, reason);
        Assert.SkipWhen(decision == BubblewrapTest.Skip, reason);
    }

    public static BubblewrapTest Decide(bool hasStarted, string? needed) =>
        (hasStarted, string.IsNullOrEmpty(needed)) switch
        {
            (true, _) => BubblewrapTest.Run,
            (false, true) => BubblewrapTest.Skip,
            (false, false) => BubblewrapTest.Fail,
        };
}

internal enum BubblewrapTest
{
    Run,
    Skip,
    Fail,
}
