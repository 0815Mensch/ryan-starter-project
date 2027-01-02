using System.Globalization;
using System.Net;
using System.Net.Sockets;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Bubblewrap;

public sealed class BubblewrapCheck(IReadOnlyList<string> hiddenPaths)
{
    private const string FinishedLine = "checked";

    private static readonly string ScriptFile =
        Path.Combine(AppContext.BaseDirectory, nameof(Bubblewrap), "find-openings.sh");

    private static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(1);

    public async Task<string> FindOpeningAsync(IReadOnlyList<string> words, SharedFolders folders)
    {
        string? holder = hiddenPaths.FirstOrDefault(hidden => ShellPath.IsInside(folders.Copy, hidden));
        if (holder is not null)
        {
            return $"The temporary folder lies inside {holder}, which must not be seen: set another TMPDIR.";
        }

        using TcpListener listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return DescribeOpening(await RunScriptAsync(words, folders, port));
    }

    private static string DescribeOpening(ProcessOutcome outcome)
    {
        string[] lines = outcome.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return (outcome, lines) switch
        {
            (Finished { ExitCode: 0 }, [FinishedLine]) => "",
            (Finished { ExitCode: 0 }, [.. string[] openings, FinishedLine]) =>
                $"Bubblewrap is not closed: {string.Join(", ", openings)}",
            _ => $"The check inside bubblewrap did not finish: {outcome.Output}{outcome.Errors}",
        };
    }

    private async Task<ProcessOutcome> RunScriptAsync(
        IReadOnlyList<string> words,
        SharedFolders folders,
        int port) =>
        await BubblewrapCommand.RunAsync(
            words,
            new ProcessRequest(
                FileName: "bash",
                Arguments:
                [
                    "-c", await File.ReadAllTextAsync(ScriptFile),
                    "check",
                    port.ToString(CultureInfo.InvariantCulture),
                    FinishedLine,
                    folders.Links.ToString(),
                    folders.TemporaryFolder,
                    string.Join('\n', hiddenPaths),
                    string.Join('\n', [BubblewrapCommand.PackagesInside, .. folders.Protected]),
                    string.Join('\n', folders.Writable),
                    folders.FindSessionGitMarker(),
                ],
                Environment: new Dictionary<string, string>(),
                Folder: folders.Copy,
                Input: "",
                TimeLimit: TimeLimit));
}
