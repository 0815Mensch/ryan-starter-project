using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class UserShell
{
    private const string KeepsTheShellUntilTheCommandEnds = "\nexit $?";

    public static Task<ProcessOutcome> RunAsync(
        string folder,
        string command,
        IReadOnlyDictionary<string, string> variables,
        string input) =>
        ProcessRunner.RunAsync(new ProcessRequest(
            FileName: GitBash.Program,
            Arguments: ["-c", command + KeepsTheShellUntilTheCommandEnds],
            Environment: variables,
            Folder: folder,
            Input: input,
            TimeLimit: BubblewrapFixture.Generous));
}
