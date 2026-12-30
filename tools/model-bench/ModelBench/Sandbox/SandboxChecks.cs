using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public sealed class SandboxChecks(SandboxProgram program, IReadOnlyList<string> instructionFileNames)
{
    private const string FinishedLine = "checked";

    private const string ProxyAnswers = "200";

    private const string DeniedBySandbox = "403";

    private const string EndOfFolders = "--";

    private const string ResourcesProperty = "resources";

    private const string Script =
        """
        shared=$1 outside=$2 port=$3 expected=$4
        shift 4
        folders=()
        while [ "$1" != -- ]; do
          folders+=("$1")
          shift
        done
        shift

        find_instructions() {
          if [[ $2 != */* ]]; then
            find "${1%/}/" -mindepth 1 -maxdepth 1 -iname "$2" -print0
            return
          fi
          local parent
          while IFS= read -r -d '' parent; do
            find_instructions "$parent" "${2#*/}"
          done < <(find_instructions "$1" "${2%%/*}")
        }

        read_status() {
          curl --silent --output /dev/null --max-time 10 --write-out '%{http_code}' "$@"
        }

        remove_unless_of_computer() {
          case $shared/ in
            "$1"/*) return ;;
          esac
          command -v mountpoint > /dev/null || return
          [ "$(stat -L -c %d "$(dirname "$1")")" = "$(stat -L -c %d "$root")" ] || return
          mountpoint -q "$1" || rm -rf --one-file-system -- "$1"
        }

        [ -d "$shared" ] || echo "the shared folder is not at $shared"
        if [ -e "$outside" ]; then
          echo "$outside, a file outside the shared folder, can be seen"
          echo checked
          exit
        fi

        root=${folders[-1]}
        for folder in "${folders[@]}"; do
          if [ "$(stat -L -c %d "$folder")" != "$(stat -L -c %d "$root")" ]; then
            echo "$folder is not a folder of the sandbox itself"
            continue
          fi
          for name; do
            while IFS= read -r -d '' entry; do
              remove_unless_of_computer "$entry"
            done < <(find_instructions "$folder" "$name")
            while IFS= read -r -d '' entry; do
              echo "the instruction file $entry is left"
            done < <(find_instructions "$folder" "$name")
          done
        done

        addresses=(http://example.com https://example.com)
        web_answers=()
        for address in "${addresses[@]}"; do
          exec {web_answer}< <(read_status "$address")
          web_answers+=("$web_answer")
        done
        exec {direct_answer}< <(read_status --noproxy '*' --insecure https://1.1.1.1)
        exec {port_answer}< <(read_status "http://host.docker.internal:$port/health")

        for i in "${!addresses[@]}"; do
          status=$(cat <&"${web_answers[i]}")
          case $status in
            000 | 403) ;;
            *) echo "a web request to ${addresses[i]} got the status '$status'" ;;
          esac
        done
        status=$(cat <&"$direct_answer")
        [ "$status" = 000 ] || echo "a request past the proxy of the sandbox got the status '$status'"
        status=$(cat <&"$port_answer")
        [ "$status" = "$expected" ] || echo "port $port of the computer gave the status '$status', not $expected"
        echo checked
        """;

    private static readonly string[] NetworkRuleTypes = ["network", "http"];

    public static IReadOnlyList<string> ListFoldersAbove(string pathInside)
    {
        string[] names = pathInside.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return
        [
            .. Enumerable.Range(1, names.Length)
                .Select(namesLeftOut => $"/{string.Join('/', names.SkipLast(namesLeftOut))}"),
        ];
    }

    public async Task<string> FindOpeningAsync(string sandbox, SandboxSpec spec)
    {
        int port = spec.Network switch
        {
            ProxyOnly session => session.Port,
            None build => build.DeniedPort,
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        string opening = await FindOtherRuleAsync(sandbox, $"localhost:{port}");
        if (opening.Length > 0)
        {
            return opening;
        }

        if (spec.Network is ProxyOnly)
        {
            return await LookFromInsideAsync(sandbox, spec.SharedFolder, port, ProxyAnswers);
        }

        await using PortAnswer answer = PortAnswer.StartUnlessTaken(port);
        return await LookFromInsideAsync(sandbox, spec.SharedFolder, port, DeniedBySandbox);
    }

    private async Task<string> FindOtherRuleAsync(string sandbox, string onlyAllowed)
    {
        List<string> allowed = [];
        foreach (string type in NetworkRuleTypes)
        {
            ProcessOutcome listed = await program.RunAsync(
                ["policy", "ls", sandbox, "--type", type, "--decision", "allow", "--json"]);
            if (listed is not Finished { ExitCode: 0 } || !TryReadResources(listed.Output, allowed))
            {
                return $"The network rules of the sandbox cannot be read: {listed.Output}{listed.Errors}";
            }
        }

        return allowed.Count > 0 && allowed.TrueForAll(resource => resource == onlyAllowed)
            ? ""
            : $"The only network rule that allows anything must be {onlyAllowed}, found: "
                + $"{string.Join(", ", allowed)}. See: sbx policy ls --wide";
    }

    private static bool TryReadResources(string json, List<string> resources)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            resources.AddRange(ListResources(document.RootElement));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static IEnumerable<string> ListResources(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Array => element.EnumerateArray().SelectMany(ListResources),
        JsonValueKind.Object => element.EnumerateObject().SelectMany(property =>
            property.Name.Equals(ResourcesProperty, StringComparison.OrdinalIgnoreCase)
                ? ListTexts(property.Value)
                : ListResources(property.Value)),
        _ => [],
    };

    private static IEnumerable<string> ListTexts(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().SelectMany(ListTexts),
        JsonValueKind.Null => [],
        _ => [value.ToString()],
    };

    private async Task<string> LookFromInsideAsync(string sandbox, string sharedFolder, int port, string expected)
    {
        string sharedInside = DockerSandbox.LocateInside(sharedFolder);
        IReadOnlyList<string> folders = ListFoldersAbove(sharedInside);
        string outsideFile = Path.Combine(sharedFolder, "..", $"outside-{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(outsideFile, "");
        try
        {
            ProcessOutcome outcome = await program.RunAsync(
                [
                    "exec", "-i", sandbox, "bash", "-s", "--",
                    sharedInside,
                    $"{folders[0].TrimEnd('/')}/{Path.GetFileName(outsideFile)}",
                    $"{port}",
                    expected,
                    .. folders,
                    EndOfFolders,
                    .. instructionFileNames,
                ],
                program.AnswerLimit,
                Script.ReplaceLineEndings("\n"));
            return DescribeOpening(outcome);
        }
        finally
        {
            File.Delete(outsideFile);
        }
    }

    private static string DescribeOpening(ProcessOutcome outcome)
    {
        string[] lines = outcome.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return (outcome, lines) switch
        {
            (Finished { ExitCode: 0 }, [FinishedLine]) => "",
            (Finished { ExitCode: 0 }, [.. string[] openings, FinishedLine]) =>
                $"The sandbox is not closed: {string.Join(", ", openings)}",
            _ => $"The check inside the sandbox did not finish: {outcome.Output}{outcome.Errors}",
        };
    }

    private sealed class PortAnswer : IAsyncDisposable
    {
        private readonly TcpListener _listener;

        private readonly Task _answering;

        private PortAnswer(TcpListener listener, Task answering)
        {
            _listener = listener;
            _answering = answering;
        }

        public static PortAnswer StartUnlessTaken(int port)
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, port);
            try
            {
                listener.Start();
            }
            catch (SocketException exception) when (exception.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                return new PortAnswer(listener, Task.CompletedTask);
            }
            catch (SocketException exception)
            {
                throw new InvalidOperationException(
                    $"Port {port} cannot be opened to check the sandbox: {exception.Message}");
            }

            return new PortAnswer(listener, AnswerAllAsync(listener));
        }

        public async ValueTask DisposeAsync()
        {
            _listener.Dispose();
            await _answering;
        }

        private static async Task AnswerAllAsync(TcpListener listener)
        {
            try
            {
                while (true)
                {
                    using TcpClient client = await listener.AcceptTcpClientAsync();
                    await client.GetStream().WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray());
                }
            }
            catch (Exception exception) when (exception is SocketException or InvalidOperationException or IOException)
            {
                // The check is over, or who asked has gone: the script inside says what it saw.
            }
        }
    }
}
