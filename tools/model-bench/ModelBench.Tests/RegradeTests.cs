using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class RegradeTests : IDisposable
{
    private const string MendedLine = "    public const int Cents = 7;";

    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private static readonly Limits UsualLimits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-regrade");

    private readonly StringWriter _output = new StringWriter();

    private readonly List<string> _builtCode = [];

    private readonly ResultStore _store;

    public RegradeTests()
    {
        _store = new ResultStore(Path.Combine(_folder.Path, ResultStore.FolderName));
        MockWriterPrompt.Write(_repository.Files);
    }

    private string LocalFolder => _store.RunFolder(MockRepository.TicketName, Haiku, repeat: 1, BuildPlace.Local);

    private string SandboxFolder =>
        _store.RunFolder(MockRepository.TicketName, Haiku, repeat: 1, BuildPlace.Sandbox);

    public void Dispose()
    {
        _repository.Dispose();
        _folder.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_regrade_grades_local_results_from_their_stored_change_without_a_session()
    {
        await StoreLocalResultAsync("session.jsonl");

        int graded = await RegradeAsync(PassingSandbox());

        Assert.Equal(1, graded);
        Assert.Contains(MendedLine, _builtCode[^1], StringComparison.Ordinal);
        Assert.True(ResultStore.TryRead(SandboxFolder, out RunResult? regraded));
        Assert.True(regraded is { IsPassed: true, Place: BuildPlace.Sandbox });
    }

    [Fact]
    public async Task Assert_regrade_keeps_the_first_result_and_names_it()
    {
        RunResult first = await StoreLocalResultAsync("session.jsonl");

        await RegradeAsync(PassingSandbox());

        Assert.True(ResultStore.TryRead(LocalFolder, out RunResult? kept));
        Assert.Equivalent(first, kept, strict: true);
        Assert.True(ResultStore.TryRead(SandboxFolder, out RunResult? regraded));
        Assert.Equal($"runs-local/{MockRepository.TicketName}/haiku@low/1", regraded.RegradedFrom);
        Assert.Equal(first.Turns, regraded.Turns);
        Assert.Equivalent(first.Usage, regraded.Usage, strict: true);
        Assert.Equivalent(first.Versions, regraded.Versions, strict: true);
        Assert.NotEqual(first.Key, regraded.Key);
        Assert.Equal(ReadChange(LocalFolder), ReadChange(SandboxFolder));
    }

    [Fact]
    public async Task Assert_a_regraded_result_keeps_its_origin()
    {
        RunResult first = await StoreLocalResultAsync("session.jsonl");
        RunOrigin origin = new RunOrigin(
            DateTimeOffset.UnixEpoch, MockMachine.Facts, OllamaSettings: null, LocalModels: []);
        _store.Save(first with { Origin = origin });

        await RegradeAsync(PassingSandbox());

        Assert.True(ResultStore.TryRead(SandboxFolder, out RunResult? regraded));
        Assert.Equivalent(origin, regraded.Origin, strict: true);
    }

    [Fact]
    public async Task Assert_regrade_stores_what_the_sandbox_says_about_the_change()
    {
        await StoreLocalResultAsync("session.jsonl");

        await RegradeAsync(SandboxFailingTheHiddenTests());

        Assert.True(ResultStore.TryRead(SandboxFolder, out RunResult? regraded));
        Assert.True(regraded is { IsPassed: false, Reason: FailReason.HiddenTestsFailed });
        string log = await File.ReadAllTextAsync(
            Path.Combine(SandboxFolder, "check.log"),
            TestContext.Current.CancellationToken);
        Assert.Contains("a red test", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_regrade_with_skills_installs_no_hook()
    {
        string installMark = Path.Combine(_folder.Path, "installed");
        MockSkills.Write(_repository.Files);
        MockSkills.WriteInstallThatLeaves(installMark, _repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        await RunAsync("session.jsonl", MockBuildHost.Passing, MendFee, Setup.Parse("haiku@low+skills"));
        Assert.True(File.Exists(installMark));
        File.Delete(installMark);

        int graded = await RegradeAsync(PassingSandbox());

        Assert.Equal(1, graded);
        Assert.False(File.Exists(installMark));
    }

    [Fact]
    public async Task Assert_regrade_keeps_the_reason_of_a_run_that_reached_a_limit()
    {
        await StoreLocalResultAsync("turn-cap.jsonl");
        MockSandbox sandbox = PassingSandbox();

        int graded = await RegradeAsync(sandbox);

        Assert.Equal(1, graded);
        Assert.Empty(sandbox.Commands);
        Assert.True(ResultStore.TryRead(SandboxFolder, out RunResult? regraded));
        Assert.True(regraded is { IsPassed: false, Reason: FailReason.TurnCap });
    }

    [Fact]
    public async Task Assert_regrade_keeps_the_flags_of_the_first_result()
    {
        RunResult first = await StoreLocalResultAsync("session.jsonl");
        _store.Save(first with { Flags = ["Read: /etc/x"], HasTouchedRules = true });

        await RegradeAsync(PassingSandbox());

        Assert.True(ResultStore.TryRead(SandboxFolder, out RunResult? regraded));
        Assert.True(regraded is { Reason: FailReason.None, HasTouchedRules: true });
        Assert.Equal(["Read: /etc/x"], regraded.Flags);
    }

    [Fact]
    public async Task Assert_regrade_skips_outdated_and_already_regraded_results()
    {
        await StoreLocalResultAsync("session.jsonl");
        await RegradeAsync(PassingSandbox());
        MockSandbox again = PassingSandbox();

        Assert.Equal(0, await RegradeAsync(again));
        Assert.Empty(again.Commands);

        TestFile.Write(Path.Combine(_repository.Files.BenchFolder, "writer.md"), "Another prompt.");
        await ResultStore.EmptyRunAsync(SandboxFolder, CreateOptions(again, MockTemplate.Usual).Sandbox);

        Assert.Equal(0, await RegradeAsync(again));
        Assert.Empty(again.Commands);
        Assert.False(ResultStore.TryRead(SandboxFolder, out _));
    }

    [Fact]
    public async Task Assert_regrade_grades_again_after_the_template_changed()
    {
        await StoreLocalResultAsync("session.jsonl");
        await RegradeAsync(PassingSandbox());

        int graded = await RegradeAsync(PassingSandbox(), MockTemplate.Usual with { BuildId = "elm" });

        Assert.Equal(1, graded);
    }

    [Fact]
    public async Task Assert_regrade_leaves_results_built_in_bubblewrap()
    {
        MockBuildHost bubblewrap = new MockBuildHost(MockBuildHost.Passing) { Place = BuildPlace.Bubblewrap };
        await RunAsync("session.jsonl", bubblewrap, MendFee);
        MockSandbox sandbox = PassingSandbox();

        Assert.Equal(0, await RegradeAsync(sandbox));
        Assert.Empty(sandbox.Commands);
    }

    [Fact]
    public async Task Assert_a_regraded_result_is_not_run_again_in_the_sandbox()
    {
        await StoreLocalResultAsync("session.jsonl");
        await RegradeAsync(PassingSandbox());
        MockSessions sessions = MockFixture("session.jsonl");
        RunOptions options = CreateOptions(PassingSandbox(), MockTemplate.Usual);
        TicketRun run = new TicketRun(_repository.Files, sessions, MockSessions.LoadModelAsync, options);
        RepeatedRuns runs = new RepeatedRuns(run, options, TimeProvider.System, _output);

        await runs.RunAsync(_repository.ReadTicket(), Haiku, repeats: 1);

        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_sandbox_run_never_empties_a_local_result()
    {
        await StoreLocalResultAsync("session.jsonl");
        RunOptions options = CreateOptions(PassingSandbox(), MockTemplate.Usual);
        TicketRun run = new TicketRun(
            _repository.Files,
            MockFixture("session.jsonl"),
            MockSessions.LoadModelAsync,
            options);

        await new RepeatedRuns(run, options, TimeProvider.System, _output)
            .RunAsync(_repository.ReadTicket(), Haiku, repeats: 1);

        Assert.True(ResultStore.TryRead(LocalFolder, out _));
        Assert.True(ResultStore.TryRead(SandboxFolder, out _));
    }

    [Fact]
    public async Task Assert_a_stored_change_that_does_not_apply_stops_with_the_reason()
    {
        await StoreLocalResultAsync("session.jsonl");
        await File.WriteAllTextAsync(
            Path.Combine(LocalFolder, "change.diff"),
            "not a diff\n",
            TestContext.Current.CancellationToken);

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RegradeAsync(PassingSandbox()));

        Assert.Contains($"runs-local/{MockRepository.TicketName}", stop.Message, StringComparison.Ordinal);
        Assert.Contains("git apply failed", stop.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(SandboxFolder));
    }

    [Fact]
    public async Task Assert_regrade_grades_a_result_without_a_change()
    {
        await RunAsync("session.jsonl", MockBuildHost.Passing, work: _ => { });

        int graded = await RegradeAsync(PassingSandbox());

        Assert.Equal(1, graded);
        Assert.Equal("", ReadChange(SandboxFolder));
    }

    [Fact]
    public async Task Assert_a_lost_sandbox_stops_the_regrade_and_stores_nothing()
    {
        await StoreLocalResultAsync("session.jsonl");

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RegradeAsync(MockSandbox.Answering(new Sandbox.Lost("no sbx"))));

        Assert.Equal("no sbx", stop.Message);
        Assert.False(Directory.Exists(SandboxFolder));
    }

    private static MockSessions MockFixture(string name) => new MockSessions(_ => MockSessions.ReadFixture(name));

    private static string ReadChange(string folder) => File.ReadAllText(Path.Combine(folder, "change.diff"));

    private Task<RunResult> StoreLocalResultAsync(string fixture) =>
        RunAsync(fixture, MockBuildHost.Passing, MendFee);

    private Task<RunResult> RunAsync(string fixture, MockBuildHost host, Action<string> work) =>
        RunAsync(fixture, host, work, Haiku);

    private async Task<RunResult> RunAsync(string fixture, MockBuildHost host, Action<string> work, Setup setup)
    {
        MockSessions sessions = new MockSessions(request =>
        {
            work(request.Folder);
            return MockSessions.ReadFixture(fixture);
        });
        TicketRun run = new TicketRun(
            _repository.Files,
            sessions,
            MockSessions.LoadModelAsync,
            new RunOptions(_store, UsualLimits, host));
        return Assert.IsType<Stored>(await run.RunAsync(_repository.ReadTicket(), setup, repeat: 1)).Result;
    }

    private static void MendFee(string copy)
    {
        string file = Path.Combine(copy, MockRepository.CodeFile);
        string mended = File.ReadAllText(file).Replace(
            MockRepository.StartLine,
            MendedLine,
            StringComparison.Ordinal);
        File.WriteAllText(file, mended);
    }

    private MockSandbox PassingSandbox() => new MockSandbox(command =>
    {
        _builtCode.Add(File.ReadAllText(Path.Combine(command.Folder, MockRepository.CodeFile)));
        return new Sandbox.Ran(new Finished(ExitCode: 0, Output: "built", Errors: ""));
    });

    private static MockSandbox SandboxFailingTheHiddenTests() => new MockSandbox(command =>
    {
        int exitCode = command.Arguments[0] == "test" ? 2 : 0;
        return new Sandbox.Ran(new Finished(exitCode, Output: "a red test", Errors: ""));
    });

    private RunOptions CreateOptions(MockSandbox sandbox, Template template) =>
        new RunOptions(_store, UsualLimits, new SandboxBuildHost(_repository.Files, sandbox, template));

    private Task<int> RegradeAsync(MockSandbox sandbox) => RegradeAsync(sandbox, MockTemplate.Usual);

    private Task<int> RegradeAsync(MockSandbox sandbox, Template template)
    {
        Regrade regrade = new Regrade(
            _repository.Files,
            MockSessions.ResolveModelAsync,
            CreateOptions(sandbox, template),
            _output);
        return regrade.RunAsync();
    }
}
