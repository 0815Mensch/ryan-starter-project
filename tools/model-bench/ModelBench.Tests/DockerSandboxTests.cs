using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class DockerSandboxTests : IDisposable
{
    private const string TemplateName = "modelbench:oak";

    private static readonly TimeSpan Generous = TimeSpan.FromMinutes(1);

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-sandbox");

    private readonly MockSbx _sbx;

    public DockerSandboxTests()
    {
        _sbx = new MockSbx();
        Directory.CreateDirectory(SharedFolder);
    }

    private string SharedFolder => Path.Combine(_folder.Path, "copy");

    private string KeptFile => Path.Combine(SharedFolder, "kept.txt");

    public void Dispose()
    {
        _sbx.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData(@"C:\Users\oak\copy", "/c/Users/oak/copy")]
    [InlineData("D:/shed", "/d/shed")]
    [InlineData("/tmp/copy", "/tmp/copy")]
    public void Assert_a_folder_of_the_computer_is_found_inside(string path, string inside) =>
        Assert.Equal(inside, DockerSandbox.LocateInside(path));

    [Fact]
    public async Task Assert_exit_code_output_and_errors_of_the_command_come_back()
    {
        SandboxRun run = await RunScriptAsync("cat; echo $SHELF; pwd; echo red >&2; exit 7", Generous);
        string folderInside = DockerSandbox.LocateInside(SharedFolder);

        Assert.Equal(
            new Ran(new Finished(ExitCode: 7, Output: $"late fee\noak\n{folderInside}\n", Errors: "red\n")),
            run);
    }

    [Fact]
    public async Task Assert_a_command_is_stopped_at_its_last_line()
    {
        SandboxRun run = await RunAsync(CreateCommand("echo stop; sleep 60", Generous) with
        {
            IsLastLine = line => line == "stop",
        });

        Assert.IsType<CutShort>(Assert.IsType<Ran>(run).Outcome);
        Assert.Equal($"rm {Assert.Single(ListNames())} --force", _sbx.Calls[^1]);
    }

    [Fact]
    public async Task Assert_each_run_gets_a_new_sandbox_that_is_removed_after()
    {
        await RunScriptAsync("true", Generous);
        await RunScriptAsync("true", Generous);

        string[] names = ListNames();
        Assert.Equal(2, names.Distinct().Count());
        Assert.Equal(names.Select(name => $"rm {name} --force"), ListCalls("rm "));
    }

    [Fact]
    public async Task Assert_a_removal_that_fails_once_is_tried_again()
    {
        _sbx.FailRemovals(1);

        Ran run = Assert.IsType<Ran>(await RunScriptAsync("true", Generous));

        Assert.Equal(string.Empty, run.Warning);
        Assert.Equal(2, ListCalls("rm ").Count());
    }

    [Theory]
    [InlineData("echo planted > kept.txt", "sbx printed nothing.")]
    [InlineData("echo planted > kept.txt; echo gone >&2; exit 125", "gone")]
    [InlineData("echo planted > kept.txt; echo second > \"$SYSTEM_ID\"", "lost during sh")]
    public async Task Assert_a_sandbox_that_cannot_be_removed_stops_the_call_and_leaves_its_folder_alone(
        string script,
        string reason)
    {
        _sbx.FailRemovals(2);

        SandboxLeftException left = await LeaveAsync(
            _sbx.CreateProgram(),
            script.Replace("$SYSTEM_ID", _sbx.SystemIdFile, StringComparison.Ordinal));
        _folder.Dispose();

        string name = Assert.Single(ListNames());
        Assert.Equal(2, ListCalls("rm ").Count());
        Assert.Contains($"sbx rm {name} --force", left.Message, StringComparison.Ordinal);
        Assert.Contains($" {_folder.Path},", left.Message, StringComparison.Ordinal);
        Assert.Contains(reason, left.Message, StringComparison.Ordinal);
        Assert.Contains(
            name,
            Assert.Throws<SandboxLeftException>(() => TemporaryFolder.Empty(_folder.Path)).Message,
            StringComparison.Ordinal);
        Assert.Equal("planted\n", await File.ReadAllTextAsync(KeptFile, TestContext.Current.CancellationToken));
        LeftFolder.Remove(_folder.Path);
    }

    [Fact]
    public async Task Assert_a_sandbox_whose_making_took_too_long_stops_the_call_when_it_cannot_be_removed()
    {
        _sbx.CreateSlowly();
        _sbx.FailRemovals(2);
        SandboxProgram impatient = new SandboxProgram(_sbx.ProgramFile, UserEnvironment.Read())
        {
            CreateLimit = TimeSpan.FromSeconds(1),
        };

        SandboxLeftException left = await LeaveAsync(impatient, "true");

        Assert.Contains("could not be made", left.Message, StringComparison.Ordinal);
        LeftFolder.Remove(_folder.Path);
    }

    [Fact]
    public async Task Assert_a_sandbox_whose_making_a_full_disk_ended_stops_the_call_when_it_cannot_be_removed()
    {
        _sbx.CreateSlowly();
        _sbx.FailRemovals(2);
        SandboxProgram program = new SandboxProgram(_sbx.ProgramFile, UserEnvironment.Read())
        {
            Disk = MockDisk.FilledOnceExists(_sbx.CreatingFile),
        };

        await LeaveAsync(program, "true");

        LeftFolder.Remove(_folder.Path);
    }

    [Fact]
    public async Task Assert_a_folder_is_not_emptied_while_its_sandbox_runs()
    {
        Task<SandboxRun> running = RunScriptAsync("touch started; until [ -e end ]; do sleep 0.05; done", Generous);
        while (!File.Exists(Path.Combine(SharedFolder, "started")) && !running.IsCompleted)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);
        }

        string name = Assert.Single(ListNames());
        Assert.Equal([name], SandboxRecords.List(_folder.Path));
        Assert.Throws<SandboxLeftException>(() => TemporaryFolder.Empty(_folder.Path));
        TestFile.Write(Path.Combine(SharedFolder, "end"), "");

        Assert.IsType<Ran>(await running);
        Assert.Empty(SandboxRecords.List(_folder.Path));
    }

    [Fact]
    public async Task Assert_no_sandbox_is_made_that_cannot_be_put_on_record()
    {
        DirectoryInfo parent = Directory.CreateTempSubdirectory("test-unrecorded");
        string folder = parent.CreateSubdirectory(new string('x', count: 250)).FullName;
        SandboxSpec spec = new SandboxSpec(folder, new None(_sbx.Port));

        await Assert.ThrowsAnyAsync<IOException>(() =>
            new DockerSandbox(_sbx.CreateProgram(), TemplateName, []).RunAsync(spec, CreateCommand("true", Generous)));

        Assert.Empty(ListCalls("create "));
        parent.Delete(recursive: true);
    }

    [Fact]
    public async Task Assert_a_sandbox_that_was_never_made_stays_lost_when_its_removal_fails()
    {
        _sbx.Refuse("create shell", exitCode: 1);
        _sbx.FailRemovals(2);

        Assert.Contains("could not be made", await LoseAsync("true"), StringComparison.Ordinal);
        Assert.Empty(SandboxRecords.List(_folder.Path));
    }

    [Fact]
    public async Task Assert_a_boot_id_read_that_fails_once_is_tried_again()
    {
        Ran run = Assert.IsType<Ran>(
            await RunScriptAsync($"echo 1 > '{_sbx.FailingBootReadsFile}'; exit 7", Generous));

        Assert.Equal(new Finished(ExitCode: 7, Output: "", Errors: ""), run.Outcome);
        Assert.Equal(string.Empty, run.Warning);
        Assert.Equal(3, _sbx.Calls.Count(call => call.EndsWith("boot_id", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Assert_a_boot_id_read_that_fails_twice_is_a_warning_and_the_run_is_kept()
    {
        Ran run = Assert.IsType<Ran>(
            await RunScriptAsync($"echo 2 > '{_sbx.FailingBootReadsFile}'; exit 7", Generous));

        Assert.Equal(new Finished(ExitCode: 7, Output: "", Errors: ""), run.Outcome);
        Assert.Contains("did not say whether it started again", run.Warning, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_boot_id_that_changed_after_a_failed_read_is_lost() =>
        Assert.Contains(
            "lost during sh",
            await LoseAsync($"echo 1 > '{_sbx.FailingBootReadsFile}'; echo second > '{_sbx.SystemIdFile}'"),
            StringComparison.Ordinal);

    [Fact]
    public async Task Assert_a_sandbox_is_removed_after_a_time_limit()
    {
        SandboxRun run = await RunScriptAsync("sleep 60", TimeSpan.FromSeconds(1));

        Assert.IsType<TimedOut>(Assert.IsType<Ran>(run).Outcome);
        Assert.Equal($"rm {Assert.Single(ListNames())} --force", _sbx.Calls[^1]);
    }

    [Fact]
    public async Task Assert_only_the_given_folder_is_shared_and_skills_and_mcp_are_off()
    {
        await RunScriptAsync("true", Generous);

        Assert.Equal(
            $"create shell {SharedFolder} --name {Assert.Single(ListNames())} --template {TemplateName} --pull never "
            + $"--skills off --static-mcp none --cpus {SandboxSize.OfThisComputer.Processors} "
            + $"--memory {SandboxSize.OfThisComputer.MemoryMebibytes}m --deny-network localhost:{_sbx.Port}",
            Assert.Single(ListCalls("create ")));
    }

    [Fact]
    public async Task Assert_the_sandbox_of_the_template_removes_every_instruction_file_of_the_list()
    {
        using UsualProxyPort port = await UsualProxyPort.TakeAsync();
        using MockRepository repository = MockRepository.Create("\n");
        MockTemplate.Write(repository.Files);
        _sbx.Allow(network: $"\"localhost:{SandboxNetwork.ModelProxyPort}\"", http: "");
        SandboxBuildHost host = SandboxBuildHost.Create(repository.Files, _sbx.CreateProgram());

        Grading.BuildRun run = await host.RunAsync(
            SharedFolder,
            new ProcessRequest(
                FileName: "true",
                Arguments: [],
                Environment: new Dictionary<string, string>(),
                Folder: SharedFolder,
                Input: "",
                TimeLimit: Generous));

        Assert.IsType<Grading.Ran>(run);
        string creation = Assert.Single(ListCalls("create "));
        Assert.Contains($" --template {MockTemplate.Name} ", creation, StringComparison.Ordinal);
        Assert.Contains(
            _sbx.Calls,
            call => call.EndsWith($" -- {string.Join(' ', InstructionFiles.Names)}", StringComparison.Ordinal));
        Assert.False(File.Exists(_sbx.LocateInside(Path.Combine(_folder.Path, "AGENTS.md"))));
    }

    [Fact]
    public async Task Assert_no_token_of_the_user_reaches_sbx()
    {
        Ran run = Assert.IsType<Ran>(await RunScriptAsync("env", Generous));

        Assert.Contains("SHELF=oak", run.Outcome.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(MockSbx.TokenOfTheUser, run.Outcome.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_exit_125_is_lost_not_a_failed_command() =>
        Assert.Contains("gone", await LoseAsync("echo gone >&2; exit 125"), StringComparison.Ordinal);

    [Fact]
    public async Task Assert_a_sandbox_that_started_again_during_the_command_is_lost() =>
        Assert.Contains(
            "lost during sh",
            await LoseAsync($"echo second > '{_sbx.SystemIdFile}'"),
            StringComparison.Ordinal);

    [Fact]
    public async Task Assert_a_sandbox_too_busy_to_answer_after_the_command_is_not_lost()
    {
        // The shell of Git starts programs slowly: the check of the sandbox can take longer than a few seconds.
        TimeSpan answerLimit = TimeSpan.FromSeconds(OperatingSystem.IsWindows() ? 30 : 3);
        SandboxProgram impatient = _sbx.CreateProgram(answerLimit);

        Ran run = Assert.IsType<Ran>(
            await RunScriptAsync(impatient, $"touch '{_sbx.BusyFile}'; exit 7", Generous));

        Assert.Equal(new Finished(ExitCode: 7, Output: "", Errors: ""), run.Outcome);
        Assert.Contains("did not say whether it started again", run.Warning, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("create shell", "could not be made")]
    [InlineData("policy ls", "cannot be read")]
    [InlineData("bash -s", "did not finish")]
    [InlineData("boot_id", "does not say when it started")]
    public async Task Assert_a_refused_step_loses_the_sandbox_and_names_the_step(string call, string reason)
    {
        _sbx.Refuse(call, exitCode: 1);

        string why = await LoseAsync("true");

        Assert.Contains(reason, why, StringComparison.Ordinal);
        Assert.Contains($"refused: {call}", why, StringComparison.Ordinal);
        Assert.Single(ListCalls("rm "));
    }

    [Fact]
    public async Task Assert_a_stopped_daemon_is_named_and_no_sandbox_is_made()
    {
        _sbx.StopDaemon();

        Assert.Equal(SandboxProgram.HowToStartDaemon, await LoseAsync("true"));
        Assert.Empty(ListCalls("create "));
    }

    [Fact]
    public async Task Assert_an_open_setting_is_named_and_no_sandbox_is_made()
    {
        _sbx.Set(SandboxSettings.SshAgent, "true");

        Assert.Contains($"sbx settings set {SandboxSettings.SshAgent} false", await LoseAsync("true"));
        Assert.Empty(ListCalls("create "));
    }

    [Fact]
    public async Task Assert_a_computer_without_sbx_is_a_lost_sandbox()
    {
        SandboxProgram missing =
            new SandboxProgram(Path.Combine(_folder.Path, "no-sbx"), new Dictionary<string, string>());

        Assert.IsType<Lost>(await RunScriptAsync(missing, "true", Generous));
    }

    private async Task<string> LoseAsync(string script) =>
        Assert.IsType<Lost>(await RunScriptAsync(script, Generous)).Why;

    private Task<SandboxLeftException> LeaveAsync(SandboxProgram program, string script) =>
        Assert.ThrowsAsync<SandboxLeftException>(() => RunScriptAsync(program, script, Generous));

    private Task<SandboxRun> RunScriptAsync(string script, TimeSpan limit) =>
        RunScriptAsync(_sbx.CreateProgram(), script, limit);

    private Task<SandboxRun> RunScriptAsync(SandboxProgram program, string script, TimeSpan limit) =>
        RunAsync(program, CreateCommand(script, limit));

    private Task<SandboxRun> RunAsync(ProcessRequest command) => RunAsync(_sbx.CreateProgram(), command);

    private Task<SandboxRun> RunAsync(SandboxProgram program, ProcessRequest command) =>
        new DockerSandbox(program, TemplateName, ["AGENTS.md"]).RunAsync(
            new SandboxSpec(SharedFolder, new None(_sbx.Port)),
            command);

    private ProcessRequest CreateCommand(string script, TimeSpan limit) =>
        new ProcessRequest(
            FileName: "sh",
            Arguments: ["-c", script],
            Environment: new Dictionary<string, string> { ["SHELF"] = "oak" },
            Folder: SharedFolder,
            Input: "late fee\n",
            TimeLimit: limit);

    private IEnumerable<string> ListCalls(string start) =>
        _sbx.Calls.Where(call => call.StartsWith(start, StringComparison.Ordinal));

    private string[] ListNames() =>
        [.. ListCalls("create ").Select(call => call.Split(" --name ")[1].Split(' ')[0])];
}
