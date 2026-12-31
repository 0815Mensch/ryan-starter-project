using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CommandLineTests
{
    private const string OnlyAsFallback = "only as the fallback";

    [Theory]
    [InlineData("haiku", "haiku@low")]
    [InlineData("haiku/opus", "haiku@low,opus@low")]
    [InlineData("gpt-oss:20b~pi", "gpt-oss=20b@nothink~pi")]
    public async Task Assert_a_setup_without_skills_is_refused_before_any_session(string setup, string name)
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, setup);

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(OnlyAsFallback, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains(name, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_named_ticket_call_without_skills_is_refused_too()
    {
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, "haiku", "--ticket", MockRepository.TicketName);

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(OnlyAsFallback, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public void Assert_one_setup_without_skills_refuses_the_whole_call()
    {
        FormatException refusal = Assert.Throws<FormatException>(
            () => CommandLine.Parse(["haiku+skills", "sonnet"], _repository.Files));

        Assert.Contains(OnlyAsFallback, refusal.Message, StringComparison.Ordinal);
        Assert.Contains("sonnet@low", refusal.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("haiku", refusal.Message, StringComparison.Ordinal);
    }
}
