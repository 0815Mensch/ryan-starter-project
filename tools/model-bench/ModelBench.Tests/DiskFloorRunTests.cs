using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class DiskFloorRunTests : IDisposable
{
    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private static readonly Limits Limits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-runs");

    private readonly ResultStore _store;

    private readonly MockTime _time = new MockTime(DateTimeOffset.UnixEpoch);

    private readonly StringWriter _output = new StringWriter();

    public DiskFloorRunTests()
    {
        _store = new ResultStore(Path.Combine(_folder.Path, ResultStore.FolderName));
        MockWriterPrompt.Write(_repository.Files);
    }

    public void Dispose()
    {
        _repository.Dispose();
        _folder.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_a_run_that_filled_the_drive_is_stored_as_failed_without_its_change()
    {
        MockSessions sessions = new MockSessions(request =>
        {
            File.AppendAllText(Path.Combine(request.Folder, MockRepository.CodeFile), "// mended\n");
            Finished session = MockSessions.ReadFixture("session.jsonl");
            return new FilledDisk(session.Output, session.Errors);
        });

        RunResult result = Assert.IsType<Stored>(await CreateRun(sessions, CreateOptions()).RunAsync(
            _repository.ReadTicket(),
            Haiku,
            repeat: 1)).Result;

        Assert.Equal(FailReason.DiskFull, result.Reason);
        string runFolder = _store.RunFolder(MockRepository.TicketName, Haiku, repeat: 1, BuildPlace.Local);
        Assert.Empty(await File.ReadAllTextAsync(
            Path.Combine(runFolder, "change.diff"),
            TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData((2 * MockDisk.Floor) + 1)]
    [InlineData(1000)]
    public async Task Assert_a_session_that_fills_the_drive_from_its_work_folder_is_stored_as_failed(long freeBytes)
    {
        string large = "";
        MockSessions sessions = new MockSessions(request =>
        {
            large = Path.Combine(request.Folder, "large.bin");
            File.WriteAllText(large, "");
            return FillDrive();
        });
        DiskSpace disk = MockDisk.Create(() => File.Exists(large) ? MockDisk.Floor - 1 : freeBytes);

        TicketRunOutcome outcome = await RunAsync(sessions, disk);

        Assert.Equal(FailReason.DiskFull, Assert.IsType<Stored>(outcome).Result.Reason);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_session_that_fills_the_drive_and_closes_a_folder_of_its_copy_is_stored_as_failed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no modes of folders.");
        MockSessions sessions = new MockSessions(request =>
        {
            string closed = Path.Combine(request.Folder, "closed");
            TestFile.Write(Path.Combine(closed, "large.bin"), "");
            File.SetUnixFileMode(closed, UnixFileMode.None);
            return FillDrive();
        });

        TicketRunOutcome outcome = await RunAsync(sessions, MockDisk.Create(() => 1000));

        Assert.Equal(FailReason.DiskFull, Assert.IsType<Stored>(outcome).Result.Reason);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(400)]
    public async Task Assert_a_drive_another_program_filled_stores_nothing(long freeAfterCleanup)
    {
        string work = "";
        MockSessions sessions = new MockSessions(request =>
        {
            work = Path.Combine(request.Folder, "work.txt");
            File.WriteAllText(work, "");
            return FillDrive();
        });
        long ReadFreeBytes() => (work, File.Exists(work)) switch
        {
            ("", _) => 1000,
            (_, true) => 0,
            (_, false) => freeAfterCleanup,
        };

        await Assert.ThrowsAsync<DiskFullException>(() => RunAsync(sessions, MockDisk.Create(ReadFreeBytes)));

        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_failed_session_on_a_drive_another_program_filled_stores_nothing()
    {
        string left = Path.Combine(_folder.Path, "left.txt");
        MockSessions sessions = new MockSessions(_ =>
        {
            File.WriteAllText(left, "");
            return MockSessions.ReadFixture("turn-cap.jsonl");
        });

        await Assert.ThrowsAsync<DiskFullException>(() => RunAsync(sessions, MockDisk.FilledOnceExists(left)));

        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_session_starts_only_with_twice_the_floor_free()
    {
        MockSessions sessions = MockSession();

        await Assert.ThrowsAsync<DiskFullException>(
            () => RunAsync(sessions, MockDisk.Create(() => (2 * MockDisk.Floor) - 1)));
        Assert.Empty(sessions.Requests);

        await RunAsync(sessions, MockDisk.Create(() => 2 * MockDisk.Floor));
        Assert.Single(sessions.Requests);
    }

    [Fact]
    public async Task Assert_no_session_starts_on_a_drive_below_the_floor_and_nothing_is_stored()
    {
        MockSessions sessions = MockSession();
        TicketRun run = CreateRun(sessions, CreateOptions() with { Disk = MockDisk.Full });

        await Assert.ThrowsAsync<DiskFullException>(() => run.RunAsync(_repository.ReadTicket(), Haiku, repeat: 1));

        Assert.Empty(sessions.Requests);
        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public async Task Assert_no_work_is_taken_over_on_a_drive_below_the_floor_and_nothing_is_stored()
    {
        string left = Path.Combine(_folder.Path, "left.txt");
        MockSessions sessions = new MockSessions(_ =>
        {
            File.WriteAllText(left, "");
            Finished session = MockSessions.ReadFixture("session.jsonl");
            return new CutShort(session.Output, session.Errors);
        });
        TicketRun run = CreateRun(sessions, CreateOptions() with { Disk = MockDisk.FilledOnceExists(left) });

        await Assert.ThrowsAsync<DiskFullException>(() => run.RunAsync(_repository.ReadTicket(), Haiku, repeat: 1));

        Assert.Empty(_store.ReadAll());
    }

    [Fact]
    public async Task Assert_a_drive_below_the_floor_stops_the_repeated_runs_without_waiting()
    {
        RunOptions options = CreateOptions() with { Disk = MockDisk.Full };
        RepeatedRuns runs = new RepeatedRuns(CreateRun(MockSession(), options), options, _time, _output);

        await Assert.ThrowsAsync<DiskFullException>(
            () => runs.RunPastStopsAsync(_repository.ReadTicket(), Haiku, repeat: 1));

        Assert.Equal(DateTimeOffset.UnixEpoch, _time.GetUtcNow());
    }

    [Fact]
    public async Task Assert_a_drive_below_the_floor_stops_the_command_with_the_reason()
    {
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        CommandLine commandLine = MockCommandLine.Create(MockSession(), _output, MockDisk.Full);

        ExitCode exitCode = await commandLine.RunAsync(
            ["haiku+skills", "--ticket", MockRepository.TicketName, "--builds", "local"],
            _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("Stopped: Less than", _output.ToString(), StringComparison.Ordinal);
    }

    private static MockSessions MockSession() =>
        new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

    private static FilledDisk FillDrive()
    {
        Finished session = MockSessions.ReadFixture("session.jsonl");
        return new FilledDisk(session.Output, session.Errors) { FreeBytes = MockDisk.Floor - 1 };
    }

    private Task<TicketRunOutcome> RunAsync(MockSessions sessions, DiskSpace disk) =>
        CreateRun(sessions, CreateOptions() with { Disk = disk }).RunAsync(_repository.ReadTicket(), Haiku, repeat: 1);

    private RunOptions CreateOptions() => new RunOptions(_store, Limits, MockBuildHost.Passing);

    private TicketRun CreateRun(MockSessions sessions, RunOptions options) =>
        new TicketRun(_repository.Files, sessions, MockSessions.LoadModelAsync, options);
}
