using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CommandLineTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    public CommandLineTests()
    {
        MockSkills.Write(_repository.Files);
        MockWriterPrompt.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
    }

    private ResultStore Store => new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName));

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public void Assert_missing_options_get_the_usual_limits()
    {
        RunCommand command = CommandLine.Parse(["haiku+skills"], _repository.Files);

        Assert.Equal([Setup.Parse("haiku@low+skills")], command.Setups);
        Assert.Equal(3, command.Repeats);
        Assert.Equal(new Limits(Turns: 200, SessionMinutes: 60, BuildMinutes: 10), command.Limits);
        Assert.Equal(BuildPlace.Sandbox, command.Builds);
        Assert.Equal(Path.Combine(_repository.Files.Root, "bench-results"), command.ResultsFolder);
    }

    [Fact]
    public void Assert_each_option_is_read()
    {
        string results = Path.Combine(_repository.Files.Root, "other", "bench-results");

        RunCommand command = CommandLine.Parse(
            [
                "haiku+skills",
                "--ticket", MockRepository.TicketName,
                "--ticket", "9-9-second",
                "--repeats", "2",
                "--max-turns", "30",
                "--session-minutes", "4",
                "--build-minutes", "5",
                "--builds", "local",
                "--results", results + Path.DirectorySeparatorChar,
                "sonnet@high+skills",
            ],
            _repository.Files);

        Assert.Equal([Setup.Parse("haiku@low+skills"), Setup.Parse("sonnet@high+skills")], command.Setups);
        Assert.Equal([MockRepository.TicketName, "9-9-second"], command.TicketNames);
        Assert.Equal(2, command.Repeats);
        Assert.Equal(new Limits(Turns: 30, SessionMinutes: 4, BuildMinutes: 5), command.Limits);
        Assert.Equal(BuildPlace.Local, command.Builds);
        Assert.Equal(results, command.ResultsFolder);
    }

    [Fact]
    public void Assert_a_self_test_needs_no_setup()
    {
        RunCommand command = CommandLine.Parse(["--self-test"], _repository.Files);

        Assert.Equal(BenchTask.SelfTest, command.Task);
        Assert.Empty(command.TicketNames);
    }

    [Theory]
    [InlineData("setup")]
    [InlineData("--colour", "haiku", "--colour", "red")]
    [InlineData("--ticket", "haiku", "--ticket")]
    [InlineData("0", "haiku", "--repeats", "0")]
    [InlineData("many", "haiku", "--max-turns", "many")]
    [InlineData("10001", "haiku", "--session-minutes", "10001")]
    [InlineData("bench-results", "haiku", "--results", "my-results")]
    [InlineData("local, sandbox, bwrap", "haiku", "--builds", "cloud")]
    [InlineData("a local model", "haiku/gpt-oss:20b+skills", "--builds", "local")]
    [InlineData("a local model", "gpt-oss:20b+skills", "--builds", "local")]
    [InlineData("a setup with a separate reviewer", "haiku/opus+skills-continuous")]
    [InlineData("takes no setup", "haiku", "--report")]
    [InlineData("takes no setup", "--self-test", "haiku")]
    [InlineData("cannot be used together", "--report", "--self-test")]
    [InlineData("cannot be used together", "--self-test", "--report")]
    [InlineData("cannot be used together", "--regrade", "--report")]
    [InlineData("cannot be used together", "--self-test", "--regrade")]
    [InlineData("takes no setup", "haiku", "--regrade")]
    [InlineData("takes no setup", "haiku", "--judge")]
    [InlineData("takes no --ticket", "--judge", "--ticket", "2-1-sample")]
    [InlineData("cannot be used together", "--judge", "--report")]
    [InlineData("grades in the sandbox", "--regrade", "--builds", "local")]
    [InlineData("grades in the sandbox", "--builds", "bwrap", "--regrade")]
    [InlineData("takes no --ticket", "--regrade", "--ticket", MockRepository.TicketName)]
    [InlineData("--repeats needs --ticket", "haiku+skills", "--repeats", "2")]
    [InlineData("takes no setup", "--reference", "haiku")]
    [InlineData("cannot be used together", "--reference", "--self-test")]
    public void Assert_a_wrong_call_is_refused_with_the_reason(string reason, params string[] arguments)
    {
        FormatException refusal =
            Assert.Throws<FormatException>(() => CommandLine.Parse(arguments, _repository.Files));

        Assert.Contains(reason, refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_builds_in_bubblewrap_can_be_asked_for() =>
        Assert.Equal(
            BuildPlace.Bubblewrap,
            CommandLine.Parse(["--builds", "bwrap", "haiku+skills"], _repository.Files).Builds);

    [Fact]
    public async Task Assert_bubblewrap_is_refused_outside_Linux()
    {
        Assert.SkipWhen(OperatingSystem.IsLinux(), "Linux has bubblewrap.");
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(
            sessions,
            "haiku+skills",
            "--ticket",
            MockRepository.TicketName,
            "--builds",
            "bwrap");

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(sessions.Requests);
        Assert.Contains("needs Linux", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_whole_run_from_a_subfolder_stores_each_repeat()
    {
        ExitCode exitCode = await RunAsync(
            "session.jsonl",
            "haiku+skills",
            "--ticket",
            MockRepository.TicketName,
            "--builds",
            "local",
            "--repeats",
            "2");

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal([1, 2], Store.ReadAll().Select(result => result.Repeat));
    }

    [Fact]
    public async Task Assert_the_report_of_a_run_is_printed_and_saved()
    {
        await RunAsync("session.jsonl", "haiku+skills", "--ticket", MockRepository.TicketName, "--builds", "local");

        ExitCode exitCode = await RunAsync("session.jsonl", "--report");

        Assert.Equal(ExitCode.Done, exitCode);
        string saved = await ReadReportAsync(Path.Combine(_repository.Files.Root, ResultStore.FolderName));
        Assert.Contains("| haiku@low+skills |", saved, StringComparison.Ordinal);
        Assert.EndsWith(saved, _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_report_of_an_empty_results_folder_says_so()
    {
        string results = Path.Combine(_repository.Files.Root, "other", "bench-results");

        ExitCode exitCode = await RunAsync("session.jsonl", "--report", "--results", results);

        Assert.Equal(ExitCode.Done, exitCode);
        string saved = await ReadReportAsync(results);
        Assert.Contains("No results to show.", saved, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_ticket_without_results_does_not_stop_the_report()
    {
        string broken = Path.Combine(_repository.Files.BenchFolder, "tickets", "3-1-broken");
        Directory.CreateDirectory(broken);
        await File.WriteAllTextAsync(
            Path.Combine(broken, "start.diff"),
            "not a diff",
            TestContext.Current.CancellationToken);

        ExitCode exitCode = await RunAsync("session.jsonl", "--report");

        Assert.Equal(ExitCode.Done, exitCode);
    }

    [Fact]
    public async Task Assert_a_stop_ends_all_further_runs()
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("not-logged-in.jsonl"));

        ExitCode exitCode = await RunAsync(
            sessions,
            "haiku+skills",
            "--ticket",
            MockRepository.TicketName,
            "--builds",
            "local");

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Single(sessions.Requests);
        Assert.Contains("Not logged in", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("--builds", "sandbox")]
    public async Task Assert_builds_default_to_the_sandbox(params string[] buildsOption)
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(
            sessions,
            ["haiku+skills", "--ticket", MockRepository.TicketName, .. buildsOption]);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(sessions.Requests);
        Assert.Contains("There is no sandbox template yet.", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--regrade")]
    [InlineData("--regrade", "--builds", "sandbox")]
    public async Task Assert_regrade_without_local_results_grades_nothing(params string[] arguments)
    {
        MockTemplate.Write(_repository.Files);
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, arguments);

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Empty(sessions.Requests);
        Assert.Contains("Results graded again: 0", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_unknown_ticket_names_the_known_ones()
    {
        ExitCode exitCode = await RunAsync("session.jsonl", "haiku+skills", "--ticket", "9-9-unknown");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(MockRepository.TicketName, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("--session-minutes", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("--ticket", MockRepository.TicketName)]
    public async Task Assert_a_self_test_exits_with_1_for_a_ticket_that_is_not_ready(params string[] ticketOption)
    {
        ExitCode exitCode = await RunAsync("session.jsonl", ["--self-test", "--builds", "local", .. ticketOption]);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains(
            $"{MockRepository.TicketName}: Not ready: the start fails the check",
            _output.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_named_ticket_runs_outside_the_ladder()
    {
        MockSkills.AddSkilledTicket(_repository, "1-1-second");

        ExitCode exitCode = await RunAsync(
            "session.jsonl",
            "haiku+skills",
            "--ticket",
            MockRepository.TicketName,
            "--ticket",
            "1-1-second",
            "--builds",
            "local",
            "--repeats",
            "1");

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(
            ["1-1-second", MockRepository.TicketName],
            Store.ReadAll().Select(result => result.Ticket));
    }

    [Fact]
    public async Task Assert_every_setup_climbs_in_a_call_without_a_ticket()
    {
        string[] tierOne = ["1-1-late-fee", "1-2-search", "1-3-return"];
        Array.ForEach(tierOne, ticket => MockSkills.AddSkilledTicket(_repository, ticket));
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("turn-cap.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, "haiku+skills", "sonnet+skills", "--builds", "local");

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Equal(18, sessions.Requests.Count);
        Assert.Contains("haiku@low+skills: Highest tier passed: 0.", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("sonnet@low+skills: Highest tier passed: 0.", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_halted_ladder_lets_the_next_setup_climb_and_exits_with_1()
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, "haiku+skills", "sonnet+skills", "--builds", "local");

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(sessions.Requests);
        Assert.Contains("haiku@low+skills: Halted at tier 1", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("sonnet@low+skills: Halted at tier 1", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_self_test_tests_each_named_ticket()
    {
        _repository.AddTicket("1-1-second");
        _repository.AddTicket("3-1-not-named");

        await RunAsync(
            "session.jsonl",
            "--self-test",
            "--builds",
            "local",
            "--ticket",
            MockRepository.TicketName,
            "--ticket",
            "1-1-second");

        Assert.Contains($"{MockRepository.TicketName}: Not ready", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("1-1-second: Not ready", _output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("3-1-not-named", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_call_outside_the_repository_stops()
    {
        using TemporaryFolder elsewhere = TemporaryFolder.Create("test-elsewhere");
        CommandLine commandLine = CreateCommandLine(new MockSessions(_ => MockSessions.Finish("")));

        Assert.Equal(ExitCode.Stopped, await commandLine.RunAsync(["haiku+skills"], elsewhere.Path));
    }

    private static Task<string> ReadReportAsync(string resultsFolder) =>
        File.ReadAllTextAsync(Path.Combine(resultsFolder, "report.md"), TestContext.Current.CancellationToken);

    private Task<ExitCode> RunAsync(string fixture, params string[] arguments) =>
        RunAsync(new MockSessions(_ => MockSessions.ReadFixture(fixture)), arguments);

    private Task<ExitCode> RunAsync(MockSessions sessions, params string[] arguments) =>
        CreateCommandLine(sessions).RunAsync(arguments, _repository.Files.ProjectFolder);

    private CommandLine CreateCommandLine(MockSessions sessions) =>
        MockCommandLine.Create(sessions, _output);
}
