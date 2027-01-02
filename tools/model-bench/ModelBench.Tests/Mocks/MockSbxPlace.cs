using System.Globalization;
using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

[UnsupportedOSPlatform("windows")]
internal sealed class MockSbxPlace : IDisposable
{
    public const int FloodCharacters = 80_000_000;

    private const int MostFillSteps = 2000;

    private const int BytesOfAFillStep = 100;

    private const int KilledExitCode = 137;

    private const string SbxInFront =
        """
        #!/bin/bash
        folder='{folder}'
        export PATH="$folder/programs:$PATH"
        if [ ! "$(command -v claude)" -ef "$folder/programs/claude" ]; then
          echo 'Another claude than the mock would start.' >&2
          exit 1
        fi
        if [ "$1" = create ] && [ "$3" != "$(cat "$folder/own-folder")" ]; then
          echo "Not a folder of this test: $3" >&2
          exit 1
        fi
        exec '{sbx}' "$@"
        """;

    private const string Claude =
        """
        #!/bin/bash
        folder='{folder}'
        live_for_two_minutes() {
          for ((i = 0; i < 2400; i++)); do
            [ ! -e "$folder/$1" ] || return
            echo alive >> "$folder/signs-of-life"
            sleep 0.05
          done
        }
        env > "$folder/variables"
        touch "$folder/started"
        live_for_two_minutes worked
        [ ! -e "$folder/leaves-a-program" ] || live_for_two_minutes never &
        cat "$folder/output"
        [ ! -e "$folder/floods" ] || head -c {flood} /dev/zero | tr '\0' a
        exit "$(cat "$folder/exit-code")"
        """;

    private static readonly TimeSpan TimeToShowLife = TimeSpan.FromMilliseconds(500);

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("mock-place");

    private readonly SandboxProgram _program;

    public MockSbxPlace(IReadOnlyDictionary<string, string> variablesOfTheUser)
    {
        WriteProgram("programs/claude", Claude);
        WriteProgram("sbx", SbxInFront);
        Dictionary<string, string> environment = UserEnvironment.Read();
        foreach (KeyValuePair<string, string> variable in variablesOfTheUser)
        {
            environment[variable.Key] = variable.Value;
        }

        _program = new SandboxProgram(Locate("sbx"), environment) { Disk = Disk };
    }

    public MockSbx Sbx { get; } = new MockSbx();

    public DiskSpace Disk => MockDisk.Create(() => FreeBytesAtFirst - ReadFilledBytes());

    public int TimeDivisor { get; set; } = 1;

    public bool HasStarted => File.Exists(Locate("started"));

    public string VariablesInside => File.ReadAllText(Locate("variables"));

    public string WorkFolder => File.ReadAllText(Locate("own-folder"));

    public string SandboxName => Assert.Single(ListCreateCalls()).Split(' ')[4];

    public bool WasSandboxGoneAtReturn { get; private set; }

    private static long FreeBytesAtFirst => MostFillSteps * BytesOfAFillStep / 2;

    private string FillFile => Path.Combine(WorkFolder, "copy", "fill.bin");

    public void PutAround(MockLocalRun run)
    {
        run.ProxyPort = Sbx.Port;
        run.Disk = Disk;
        run.PlaceSandbox = worker => new Place(this, worker);
    }

    public void LeaveAProgram() => TestFile.Write(Locate("leaves-a-program"), "");

    public void Flood() => TestFile.Write(Locate("floods"), "");

    public async Task<SandboxRun> FillDiskAsync(MockWrapperCall call)
    {
        await call.AskModelAsync();
        for (int i = 0; i < MostFillSteps; i++)
        {
            await File.AppendAllTextAsync(FillFile, new string('x', BytesOfAFillStep), call.Command.Stop);
            await Task.Delay(TimeSpan.FromMilliseconds(1), call.Command.Stop);
        }

        return await call.AnswerAsync("The disk is full.");
    }

    public async Task<SandboxRun> TakeMemoryAsync(MockWrapperCall call, long mebibytes)
    {
        await call.AskModelAsync();
        return mebibytes > ReadMemoryLimit()
            ? MockWrapperCall.EndWith(new Finished(KilledExitCode, Output: "", Errors: "Killed"))
            : await call.AnswerAsync("All memory is taken.");
    }

    public async Task<bool> IsAnyProgramAliveAsync()
    {
        long before = new FileInfo(Locate("signs-of-life")).Length;
        await Task.Delay(TimeToShowLife, TestContext.Current.CancellationToken);
        return new FileInfo(Locate("signs-of-life")).Length > before;
    }

    public void Dispose()
    {
        Sbx.Dispose();
        _folder.Dispose();
    }

    private string Locate(string name) => Path.Combine(_folder.Path, name);

    private void WriteProgram(string name, string text) => TestFile.WriteProgram(
        Locate(name),
        text
            .Replace("{folder}", _folder.Path, StringComparison.Ordinal)
            .Replace("{sbx}", Sbx.ProgramFile, StringComparison.Ordinal)
            .Replace("{flood}", $"{FloodCharacters}", StringComparison.Ordinal));

    private IEnumerable<string> ListCreateCalls() =>
        Sbx.Calls.Where(call => call.StartsWith("create ", StringComparison.Ordinal));

    private long ReadFilledBytes() =>
        File.Exists(Locate("own-folder")) && File.Exists(FillFile) ? new FileInfo(FillFile).Length : 0;

    private long ReadMemoryLimit()
    {
        string[] words = Assert.Single(ListCreateCalls()).Split(' ');
        string limit = words.SkipWhile(word => word != "--memory").ElementAtOrDefault(1) ?? "";
        return limit.Length == 0
            ? long.MaxValue
            : long.Parse(limit.TrimEnd('m'), NumberStyles.None, CultureInfo.InvariantCulture);
    }

    private async Task WorkOnceStartedAsync(ISandbox worker, SandboxSpec spec, ProcessRequest command)
    {
        try
        {
            while (!HasStarted)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), command.Stop);
            }

            string sharedFolder = Assert.Single(ListCreateCalls()).Split(' ')[2];
            ProcessOutcome outcome =
                Assert.IsType<Ran>(await worker.RunAsync(spec with { SharedFolder = sharedFolder }, command)).Outcome;
            TestFile.Write(Locate("output"), outcome.Output);
            TestFile.Write(Locate("exit-code"), $"{(outcome as Finished)?.ExitCode}");
        }
        catch (OperationCanceledException) when (command.Stop.IsCancellationRequested)
        {
            // The runner ended the session, which is what the test looks at.
        }
        finally
        {
            TestFile.Write(Locate("worked"), "");
        }
    }

    private sealed class Place(MockSbxPlace place, ISandbox worker) : ISandbox
    {
        private readonly DockerSandbox _docker =
            new DockerSandbox(place._program, "modelbench:oak", [.. InstructionFiles.Names]);

        public async Task<SandboxRun> RunAsync(SandboxSpec spec, ProcessRequest command)
        {
            TestFile.Write(place.Locate("own-folder"), MockFence.LocateWorkFolder(command));
            using CancellationTokenSource stop = new CancellationTokenSource();
            Task working = place.WorkOnceStartedAsync(worker, spec, command with { Stop = stop.Token });
            try
            {
                return await _docker.RunAsync(
                    spec,
                    command with { TimeLimit = command.TimeLimit / place.TimeDivisor });
            }
            finally
            {
                place.WasSandboxGoneAtReturn =
                    place.Sbx.Calls.Any(call => call.StartsWith("rm ", StringComparison.Ordinal));
                await stop.CancelAsync();
                await working;
            }
        }
    }
}
