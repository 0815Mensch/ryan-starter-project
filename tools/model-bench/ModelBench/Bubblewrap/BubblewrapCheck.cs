using System.Globalization;
using System.Net;
using System.Net.Sockets;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Bubblewrap;

public sealed class BubblewrapCheck(IReadOnlyList<string> hiddenPaths)
{
    private const string FinishedLine = "checked";

    private const string Script =
        $$"""
        port=$1 copy=$2
        shift 2
        for path; do
          if [ -e "$path" ] || [ -L "$path" ]; then echo "$path can be seen"; fi
        done
        shopt -s globstar
        for path in / /usr {{BubblewrapCommand.PackagesInside}} /dev "$copy/.git" /proc/sysrq-trigger /proc/sys/**; do
          if [ -w "$path" ]; then echo "$path can be written"; fi
        done
        [ -w "$copy" ] || echo "$copy cannot be written"
        [ "$(wc -l < /proc/net/route)" = 1 ] || echo 'there is a route'
        [ "$(sed -n '3,$s/^ *\([^:]*\):.*/\1/p' /proc/net/dev)" = lo ] || echo 'there is a network device'
        if (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null; then echo 'a port of the computer can be reached'; fi
        if head -c 1 /proc/keys >/dev/null 2>&1; then echo 'the keys of the computer can be seen'; fi
        grep -q '^Seccomp:[[:space:]]*2$' /proc/self/status || echo 'system calls are not filtered'
        for program in dotnet git; do
          [ -x "$(command -v "$program")" ] || echo "$program is missing"
        done
        echo {{FinishedLine}}
        """;

    private static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(1);

    public async Task<string> FindOpeningAsync(IReadOnlyList<string> words, string copy)
    {
        string? holder = hiddenPaths.FirstOrDefault(hidden => ShellPath.IsInside(copy, hidden));
        if (holder is not null)
        {
            return $"The temporary folder lies inside {holder}, which must not be seen: set another TMPDIR.";
        }

        using TcpListener listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return DescribeOpening(await RunScriptAsync(words, copy, port));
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

    private Task<ProcessOutcome> RunScriptAsync(IReadOnlyList<string> words, string copy, int port) =>
        BubblewrapCommand.RunAsync(
            words,
            new ProcessRequest(
                FileName: "bash",
                Arguments:
                [
                    "-c", Script,
                    "check",
                    port.ToString(CultureInfo.InvariantCulture),
                    copy,
                    .. hiddenPaths,
                ],
                Environment: new Dictionary<string, string>(),
                Folder: copy,
                Input: "",
                TimeLimit: TimeLimit));
}
