using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockSandbox(Func<ProcessRequest, Task<SandboxRun>> answer) : ISandbox
{
    public MockSandbox(Func<ProcessRequest, SandboxRun> answer)
        : this(command => Task.FromResult(answer(command)))
    {
    }

    public List<SandboxSpec> Specs { get; } = [];

    public List<ProcessRequest> Commands { get; } = [];

    public static MockSandbox Answering(SandboxRun run) => new MockSandbox(_ => run);

    public static MockSandbox EndingWith(int exitCode, string output) =>
        Answering(new Ran(new Finished(exitCode, output, Errors: "")));

    public Task<SandboxRun> RunAsync(SandboxSpec spec, ProcessRequest command)
    {
        Specs.Add(spec);
        Commands.Add(command);
        return answer(command);
    }
}

internal sealed class MockSbx : IDisposable
{
    public const string TokenOfTheUser = "token-of-the-user";

    public const string PackageOfTheTemplate = "xunit.v3/4.0.4";

    private const string Program =
        """
        #!/bin/bash
        folder=$(cd "$(dirname "$0")/.." && pwd)
        export MOCK_FOLDER=$folder
        inside=$folder/inside
        printf '%s\n' "${*//$'\n'/ }" >> "$folder/calls"
        fails_left() {
          local left=0
          [ ! -s "$1" ] || left=$(cat "$1")
          [ "$left" -gt 0 ] || return 1
          echo $((left - 1)) > "$1"
        }
        # A path of Windows, such as C:\shelf, is /c/shelf inside the sandbox.
        as_inside() {
          local path=${1//\\//}
          if [[ "$path" == [A-Za-z]:* ]]; then
            local drive=${path%%:*}
            path=/${drive,,}${path#*:}
          fi
          printf '%s' "$path"
        }
        while IFS='|' read -r code pattern; do
          if [[ "$*" == *"$pattern"* ]]; then
            echo "refused: $pattern" >&2
            exit "$code"
          fi
        done < "$folder/refusals"

        create() {
          [ ! -e "$folder/slow-creation" ] || { touch "$folder/creating"; sleep 60; }
          local shared_folder
          shared_folder=$(as_inside "$2")
          mkdir -p "$inside$(dirname "$shared_folder")"
          if [ -e "$folder/shares-too-much" ]; then
            shared=$(as_inside "$(cat "$folder/shares-too-much")")
            rm -rf "$inside$shared"
            # Without this the shell of Git for Windows copies the folder instead of linking it.
            MSYS=winsymlinks:nativestrict ln -s "$shared" "$inside$shared"
          else
            cp -r "$2" "$inside$shared_folder"
            echo '# Rules of the sandbox' > "$inside$(dirname "$shared_folder")/AGENTS.md"
          fi
          rm -f "$folder/denied"
          [[ "$*" != *--deny-network* ]] || touch "$folder/denied"
        }

        run_inside() {
          local variables=()
          while [[ "$1" == -* ]]; do
            case $1 in
              -w) cd "$2" && shift ;;
              -e) variables+=("$2") && shift ;;
            esac
            shift
          done
          shift
          case "$*" in
            "cat /proc/sys/kernel/random/boot_id")
              [ ! -e "$folder/busy" ] || sleep 60
              if fails_left "$folder/failing-boot-reads"; then exit 1; fi
              cat "$folder/system-id"
              ;;
            "bash -s "*) run_check "${@:3}" ;;
            *pipefail*"find ."*) printf '%s\n' "$MOCK_PACKAGE" ;;
            *pipefail*) cat "$folder/versions" ;;
            *) env "${variables[@]}" "$@" ;;
          esac
        }

        run_check() {
          local arguments=()
          for argument; do
            [[ "$argument" != /* ]] || argument=$inside$argument
            arguments+=("$argument")
          done
          PATH=$folder/tools:$PATH bash -s "${arguments[@]}"
        }

        case $1 in
          daemon) cat "$folder/daemon" ;;
          create) create "${@:2}" ;;
          exec) run_inside "${@:2}" ;;
          policy) [ "$2" != ls ] || cat "$folder/$5.json" ;;
          settings) cat "$folder/settings/$3" ;;
          rm)
            [ ! -s "$folder/watched" ] || [ ! -e "$(cat "$folder/watched")" ] || touch "$folder/there-at-removal"
            if fails_left "$folder/failing-removals"; then exit 1; fi
            ;;
        esac
        """;

    private const string Curl =
        """
        #!/bin/bash
        address=${*: -1}
        longest_wait_seconds=10
        wait_for_the_others() {
          local requests
          requests=$(cat "$MOCK_FOLDER/requests-together")
          echo "$address" >> "$MOCK_FOLDER/requests"
          while [ "$(wc -l < "$MOCK_FOLDER/requests")" -lt "$requests" ]; do
            [ "$SECONDS" -lt "$longest_wait_seconds" ] || return 1
            sleep 0.05
          done
        }
        ask_computer() {
          exec 3<> "/dev/tcp/127.0.0.1/$1" || return
          printf 'GET /health HTTP/1.1\r\nHost: localhost\r\n\r\n' >&3
          read -r _ status _ <&3
          printf '%s' "$status"
        }
        if ! wait_for_the_others; then
          printf alone
          exit
        fi
        case $address in
          http://host.docker.internal:*)
            port=${address#http://host.docker.internal:}
            status=$(ask_computer "${port%/health}" 2> /dev/null)
            printf '%s' "$status" > "$MOCK_FOLDER/status-outside"
            [ ! -e "$MOCK_FOLDER/denied" ] || [ -e "$MOCK_FOLDER/ignores-deny" ] || status=403
            ;;
          "$(cat "$MOCK_FOLDER/open-address")") status=200 ;;
          http://*) status=403 ;;
        esac
        printf '%s' "${status:-000}"
        """;

    private const string Stat =
        """
        #!/bin/bash
        [ "${*: -1}" -ef "$(cat "$MOCK_FOLDER/mounted")" ] && echo computer || echo sandbox
        """;

    private const string MountPoint =
        """
        #!/bin/bash
        [ "${*: -1}" -ef "$(cat "$MOCK_FOLDER/mounted")" ]
        """;

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("mock-sbx");

    private readonly ReservedPort _port = ReservedPort.Reserve();

    public MockSbx()
    {
        TestFile.WriteProgram(
            ProgramFile,
            Program.Replace("$MOCK_PACKAGE", PackageOfTheTemplate, StringComparison.Ordinal));
        TestFile.WriteProgram(Locate("tools/curl"), Curl);
        TestFile.WriteProgram(Locate("tools/stat"), Stat);
        TestFile.WriteProgram(Locate("tools/mountpoint"), MountPoint);
        Write("mounted", "");
        Allow(network: $"\"localhost:{Port}\"", http: "");
        Set(SandboxSettings.Browser, "false");
        Set(SandboxSettings.SshAgent, "false");
        Write("calls", "");
        Write("refusals", "");
        Write("open-address", "");
        AnswerOnlyTogether(requests: 1);
        Write("daemon", "Status: running");
        Write("system-id", "first");
    }

    public int Port => _port.Number;

    public IReadOnlyList<string> Calls => File.ReadAllLines(Locate("calls"));

    public string StatusOutside => File.ReadAllText(Locate("status-outside"));

    public string ProgramFolder => Locate("bin");

    public string BusyFile => Locate("busy");

    public string CreatingFile => Locate("creating");

    public string SystemIdFile => Locate("system-id");

    public string FailingBootReadsFile => Locate("failing-boot-reads");

    public string ProgramFile => Locate(OperatingSystem.IsWindows() ? "bin/sbx.exe" : "bin/sbx");

    public SandboxProgram CreateProgram() => CreateProgram(answerLimit: TimeSpan.FromMinutes(1));

    public SandboxProgram CreateProgram(TimeSpan answerLimit) =>
        new SandboxProgram(
            ProgramFile,
            new Dictionary<string, string>(UserEnvironment.Read()) { ["GH_TOKEN"] = TokenOfTheUser })
        {
            AnswerLimit = answerLimit,
        };

    public string LocateInside(string path) => Locate("inside" + DockerSandbox.LocateInside(path));

    public void Allow(string network, string http)
    {
        Write("network.json", FormatRules("network", network));
        Write("http.json", FormatRules("http", http));
    }

    public void Set(string setting, string answer) => Write($"settings/{setting}", answer);

    public void WriteRules(string json) => Write("network.json", json);

    public void Refuse(string call, int exitCode) => File.AppendAllText(Locate("refusals"), $"{exitCode}|{call}\n");

    public void FailRemovals(int times) => Write("failing-removals", $"{times}");

    public void WatchAtRemoval(string file) => Write("watched", file);

    public bool WasThereAtRemoval => File.Exists(Locate("there-at-removal"));

    public void CreateSlowly() => Write("slow-creation", "");

    public void OpenAddress(string address) => Write("open-address", address);

    public void AnswerOnlyTogether(int requests) => Write("requests-together", $"{requests}");

    public void StopDaemon() => Write("daemon", "Status: stopped.");

    public void IgnoreDenyRules() => Write("ignores-deny", "");

    public void MountFromTheComputer(string folder) => Write("mounted", LocateInside(folder));

    public void ShareToo(string folder) => Write("shares-too-much", folder);

    public void AnswerVersions(string versions) => Write("versions", versions);

    public void KeepRemovedFiles() => TestFile.WriteProgram(Locate("tools/rm"), "#!/bin/sh\n");

    public void Dispose()
    {
        _port.Dispose();
        _folder.Dispose();
    }

    private static string FormatRules(string type, string resources)
    {
        string rule = resources.Length == 0
            ? ""
            : $$"""{ "type": "{{type}}", "decision": "allow", "resources": [{{resources}}] }""";
        return $$"""[{ "policy": "local-policy", "rules": [{{rule}}] }]""";
    }

    private string Locate(string name) => Path.Combine(_folder.Path, name);

    private void Write(string name, string text) => TestFile.Write(Locate(name), text);
}
