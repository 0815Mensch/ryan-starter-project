using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class PrintableTests : IDisposable
{
    private const string ClearScreen = "\u001b[2Jshelf";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    public PrintableTests()
    {
        MockSkills.Write(_repository.Files);
        MockWriterPrompt.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
    }

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Theory]
    [InlineData("a\u0000b", "a?b")]
    [InlineData("a\u001bb", "a?b")]
    [InlineData("a\u001fb", "a?b")]
    [InlineData("a\u007fb", "a?b")]
    [InlineData("a\u009bb", "a?b")]
    [InlineData("a\u009fb", "a?b")]
    [InlineData("a\rb", "a?b")]
    [InlineData("a\r\nb", "a\nb")]
    [InlineData("a\n\tb ~\u00a0é€", "a\n\tb ~\u00a0é€")]
    public void Assert_control_characters_are_replaced_except_newline_and_tab(string text, string cleaned) =>
        Assert.Equal(cleaned, Printable.Clean(text));

    [Fact]
    public async Task Assert_the_reason_of_a_stopped_run_is_printed_without_control_characters()
    {
        MockSessions sessions = new MockSessions(_ => throw new InvalidOperationException(ClearScreen));

        await RunAsync(sessions, "haiku+skills", "--ticket", MockRepository.TicketName, "--builds", "local");

        Assert.Contains("?[2Jshelf", _output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain('\u001b', _output.ToString());
    }

    [Fact]
    public async Task Assert_the_report_holds_no_control_characters()
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));
        await RunAsync(sessions, "haiku+skills", "--ticket", MockRepository.TicketName, "--builds", "local");
        ResultStore store = new ResultStore(ResultsFolder);
        foreach (RunResult run in store.ReadAll())
        {
            store.Save(run with { Versions = [new WrapperVersion(Role.Writer, ClearScreen)] });
        }

        await RunAsync(sessions, "--report");

        string report = await ReadResultAsync("report.md");
        Assert.Contains("?[2Jshelf", report, StringComparison.Ordinal);
        Assert.DoesNotContain('\u001b', report);
    }

    [Fact]
    public async Task Assert_a_stage_report_holds_no_control_characters()
    {
        await new StageRecords(ResultsFolder).SaveReportAsync("screen.md", ClearScreen);

        Assert.Equal("?[2Jshelf", await ReadResultAsync("screen.md"));
    }

    [Fact]
    public async Task Assert_an_error_nobody_expected_is_printed_without_control_characters()
    {
        using StringWriter errors = new StringWriter();

        ExitCode code = await UncaughtErrors.PrintAsync(
            () => throw new NotSupportedException($"The reply was {ClearScreen}"),
            errors);

        Assert.Equal(ExitCode.Stopped, code);
        Assert.Contains("The reply was ?[2Jshelf", errors.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain('\u001b', errors.ToString());
    }

    private Task<string> ReadResultAsync(string name) =>
        File.ReadAllTextAsync(Path.Combine(ResultsFolder, name), TestContext.Current.CancellationToken);

    private Task<ExitCode> RunAsync(MockSessions sessions, params string[] arguments) =>
        MockCommandLine.Create(sessions, _output).RunAsync(arguments, _repository.Files.ProjectFolder);
}
