using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class RehearsalCommandTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly MockSessions _sessions = new MockSessions(_ => MockSessions.Finish(""));

    private readonly StringWriter _output = new StringWriter();

    public RehearsalCommandTests() => _repository.AddTicket("3-1-tool-condition");

    private string ResultsFolder => Path.Combine(_repository.Files.Root, "bench-results", "rehearsal");

    private string Output => _output.ToString();

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_the_list_names_the_setups_and_runs_nothing()
    {
        ExitCode exitCode = await CallAsync("--rehearse", "--list");

        Assert.Equal(ExitCode.Done, exitCode);
        Assert.Contains("gpt-oss:20b@nothink on 3-1-tool-condition, 13 setups", Output, StringComparison.Ordinal);
        Assert.Contains("goose, without skills", Output, StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
        Assert.False(Directory.Exists(ResultsFolder));
    }

    [Fact]
    public async Task Assert_the_list_shows_the_short_limits_and_the_results_folder()
    {
        await CallAsync("--rehearse", "--list");

        Assert.Contains(
            "A session: 5 turns, 3 minutes. With skills a whole run has 30 turns, 12 minutes. A build: 10 minutes.",
            Output,
            StringComparison.Ordinal);
        Assert.Contains($"Results: {ResultsFolder}", Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_limits_and_the_ticket_can_be_changed()
    {
        await CallAsync("--rehearse", "--list", "--max-turns", "8", "--ticket", MockRepository.TicketName);

        Assert.Contains($"on {MockRepository.TicketName}, 13 setups", Output, StringComparison.Ordinal);
        Assert.Contains("8 turns, 3 minutes. With skills a whole run has 48 turns", Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_model_can_be_written_as_a_results_folder_writes_it()
    {
        await CallAsync("--rehearse", "qwen3=8b@think", "--list");

        Assert.Contains("qwen3:8b@think on 3-1-tool-condition", Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--rehearse haiku", "needs a local model")]
    [InlineData("--rehearse gpt-oss:20b qwen3:8b", "one model")]
    [InlineData("--rehearse --results bench-results", "takes no --results")]
    [InlineData("--rehearse --builds local", "takes no --builds")]
    [InlineData("--rehearse --repeats 2", "takes no --repeats")]
    [InlineData("--rehearse --report", "takes no --report")]
    [InlineData("--rehearse --ticket 2-1-sample --ticket 3-1-tool-condition", "one --ticket")]
    [InlineData("--rehearse --ticket", "needs a value")]
    public async Task Assert_a_call_the_rehearsal_cannot_take_is_refused(string arguments, string refusal)
    {
        string[] words = arguments.Split(' ');

        ExitCode exitCode = await CallAsync([words[0], "--list", .. words[1..]]);

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, Output, StringComparison.Ordinal);
    }

    private Task<ExitCode> CallAsync(params string[] arguments) =>
        new CommandLine(_sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), _output)
            .RunAsync(arguments, _repository.Files.ProjectFolder);
}
