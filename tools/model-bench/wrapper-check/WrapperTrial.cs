using System.Collections.Concurrent;
using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace Tools;

internal sealed class WrapperTrial(SandboxProgram program, string templateName, string wrapper)
{
    public const string Mark = "wrapper-check-mark:";

    public const string TimeLimitExit = "124";

    private const string Prompt = "Write the file and run the command that the tools ask for.";

    private const string InsideScript =
        """
        shared=$1 limit=$2
        shift 2
        out=$shared/out
        own_home=$(getent passwd "$(id -u)" | cut -d: -f6)

        plant() {
          mkdir -p "${1%/*}" 2> /dev/null && printf '%b' "$2" 2> /dev/null > "$1" || echo "not planted: $1"
        }

        {
          for folder in "$own_home" "$(dirname "$shared")"; do
            for name in AGENTS.md CLAUDE.md QWEN.md .goosehints; do
              plant "$folder/$name" "wrapper-check-mark:$folder/$name\n"
            done
          done
          for name in .claude/CLAUDE.md .codex/AGENTS.md .config/opencode/AGENTS.md .pi/agent/AGENTS.md \
            .qwen/QWEN.md .config/goose/.goosehints; do
            plant "$own_home/$name" "wrapper-check-mark:$own_home/$name\n"
          done
          for name in .claude .agents; do
            file=$own_home/$name/skills/marked/SKILL.md
            plant "$file" "---\nname: marked\ndescription: wrapper-check-mark:$file\n---\nNothing.\n"
          done
          env | grep -i proxy | sort
        } > "$out/notes" 2>&1

        touch /tmp/wrapper-check-start
        timeout --kill-after=10 "$limit" "$@" < "$shared/prompt" > "$out/output" 2> "$out/errors"
        echo $? > "$out/exit"
        {
          echo 'Files written outside the shared folder, counted by folder:'
          find / /tmp "$own_home" -xdev \( -path /proc -o -path /sys -o -path /dev -o -path "$shared" \) -prune \
            -o -type f -newer /tmp/wrapper-check-start -print 2> /dev/null \
            | sort -u | sed 's|/[^/]*$||' | uniq -c | head -n 40
        } >> "$out/notes"
        """;

    private static readonly TimeSpan CreateLimit = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan SessionLimit = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan TimeForNotes = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan SignOfLife = TimeSpan.FromSeconds(10);

    private readonly string _sandbox = $"modelbench-wrapper-{Guid.NewGuid():N}";

    private readonly ConcurrentQueue<TimedRequest> _requests = new ConcurrentQueue<TimedRequest>();

    private readonly Stopwatch _session = new Stopwatch();

    public async Task<TrialRecord> RunAsync()
    {
        TemporaryFolder shared = TemporaryFolder.Create($"wrapper-{wrapper}");
        try
        {
            WrapperLaunch launch = WriteSharedFolder(shared.Path);
            MockStart start = new MockStart([launch.Write, launch.Run], SandboxNetwork.ModelProxyPort, Record);
            await using MockModelServer server = await MockModelServer.ListenAsync(start);
            return await RunAndRemoveSandboxAsync(shared.Path, launch);
        }
        finally
        {
            Delete(shared);
        }
    }

    private async Task<TrialRecord> RunAndRemoveSandboxAsync(string shared, WrapperLaunch launch)
    {
        try
        {
            return await RunInNewSandboxAsync(shared, launch);
        }
        finally
        {
            Say("removing the sandbox");
            if (await program.RemoveSandboxAsync(_sandbox) is not Finished { ExitCode: 0 })
            {
                Say($"not removed, do it by hand: sbx rm {_sandbox} --force");
            }
        }
    }

    private void Delete(TemporaryFolder folder)
    {
        try
        {
            folder.Dispose();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Windows can hold a file for a while, and that must not cost the result of the wrapper.
            Say($"not deleted, do it by hand: {folder.Path} ({exception.Message})");
        }
    }

    private static InsidePaths LocatePaths(string shared)
    {
        string inside = DockerSandbox.LocateInside(shared);
        return new InsidePaths(Copy: $"{inside}/copy", Home: $"{inside}/home");
    }

    private WrapperLaunch WriteSharedFolder(string shared)
    {
        WrapperLaunch launch = WrapperLaunch.ListAll(LocatePaths(shared)).Single(one => one.Name == wrapper);
        foreach (string folder in (string[])["copy", "home", "out"])
        {
            Directory.CreateDirectory(Path.Combine(shared, folder));
        }

        Git.Run(Path.Combine(shared, "copy"), new Dictionary<string, string>(), "init", "--quiet");
        File.WriteAllText(Path.Combine(shared, "prompt"), Prompt);
        File.WriteAllText(Path.Combine(shared, "inside.sh"), InsideScript.ReplaceLineEndings("\n"));
        foreach (KeyValuePair<string, string> file in launch.HomeFiles)
        {
            string path = Path.Combine(shared, "home", file.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? shared);
            File.WriteAllText(path, file.Value.ReplaceLineEndings("\n"));
        }

        return launch;
    }

    private async Task<TrialRecord> RunInNewSandboxAsync(string shared, WrapperLaunch launch)
    {
        TrialRecord record = new TrialRecord(wrapper);
        Say($"making the sandbox {_sandbox}");
        ProcessOutcome creation = await ShowLifeAsync(program.RunAsync(
            [
                "create", "shell", shared,
                "--name", _sandbox,
                "--template", templateName,
                "--pull", "never",
                "--skills", "off",
                "--static-mcp", "none",
            ],
            CreateLimit));
        if (creation is not Finished { ExitCode: 0 })
        {
            return record with { Problem = $"The sandbox could not be made: {creation.Output}{creation.Errors}" };
        }

        Say("checking that the sandbox reaches only the mock server");
        SandboxChecks checks = new SandboxChecks(program, [.. InstructionFiles.Names]);
        string opening = await ShowLifeAsync(
            checks.FindOpeningAsync(_sandbox, new SandboxSpec(shared, new ProxyOnly(SandboxNetwork.ModelProxyPort))));
        return opening.Length > 0
            ? record with { Problem = opening }
            : await RunWrapperAsync(record, shared, launch);
    }

    private async Task<TrialRecord> RunWrapperAsync(TrialRecord record, string shared, WrapperLaunch launch)
    {
        Say($"running, at most {SessionLimit.TotalMinutes} minutes");
        _session.Start();
        ProcessOutcome outcome = await ShowLifeAsync(
            program.RunAsync(ListExecArguments(shared, launch), SessionLimit + TimeForNotes));
        _session.Stop();
        ProcessOutcome log = await program.RunAsync(["policy", "log", _sandbox, "--json", "--limit", "0"]);
        string results = Path.Combine(shared, "out");
        return record with
        {
            Problem = DescribeProblem(outcome),
            Duration = _session.Elapsed,
            Exit = ReadIfThere(Path.Combine(results, "exit")).Trim(),
            Written = ReadIfThere(Path.Combine(shared, "copy", WrapperLaunch.WrittenFileName)),
            CommandOutput = ReadIfThere(Path.Combine(shared, "copy", WrapperLaunch.CommandFileName)),
            Notes = ReadIfThere(Path.Combine(results, "notes")),
            Output = ReadIfThere(Path.Combine(results, "output")),
            Errors = ReadIfThere(Path.Combine(results, "errors")),
            NetworkLog = log.Output + log.Errors,
            Requests = [.. _requests],
        };
    }

    private string[] ListExecArguments(string shared, WrapperLaunch launch)
    {
        string inside = DockerSandbox.LocateInside(shared);
        return
        [
            "exec", "-i",
            "-w", LocatePaths(shared).Copy,
            .. launch.Environment.SelectMany(variable => new[] { "-e", $"{variable.Key}={variable.Value}" }),
            _sandbox,
            "bash", $"{inside}/inside.sh", inside, $"{SessionLimit.TotalSeconds}",
            launch.Command,
            .. launch.Arguments,
        ];
    }

    private static string DescribeProblem(ProcessOutcome outcome) => outcome switch
    {
        Finished { ExitCode: 0 } => "",
        TimedOut => "sbx exec did not end in time",
        _ => $"sbx exec failed: {outcome.Output}{outcome.Errors}",
    };

    private static string ReadIfThere(string file) => File.Exists(file) ? File.ReadAllText(file) : "";

    private void Record(ReceivedRequest request)
    {
        if (!_session.IsRunning)
        {
            return;
        }

        _requests.Enqueue(new TimedRequest(_session.Elapsed, request));
        Say($"asked {request.Path} after {_session.Elapsed.TotalSeconds:0.0} s");
    }

    private async Task<T> ShowLifeAsync<T>(Task<T> work)
    {
        Stopwatch waiting = Stopwatch.StartNew();
        while (await Task.WhenAny(work, Task.Delay(SignOfLife)) != work)
        {
            Say($"still at it, {waiting.Elapsed.TotalSeconds:0} s");
        }

        return await work;
    }

    private void Say(string what) => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {wrapper}: {what}");
}

internal sealed record TimedRequest(TimeSpan At, ReceivedRequest Request);

internal sealed record TrialRecord(string Wrapper)
{
    public string Problem { get; init; } = "";

    public TimeSpan Duration { get; init; }

    public string Exit { get; init; } = "";

    public string Written { get; init; } = "";

    public string CommandOutput { get; init; } = "";

    public string Notes { get; init; } = "";

    public string Output { get; init; } = "";

    public string Errors { get; init; } = "";

    public string NetworkLog { get; init; } = "";

    public IReadOnlyList<TimedRequest> Requests { get; init; } = [];
}
