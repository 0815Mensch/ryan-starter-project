using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CommandLineTests
{
    [Theory]
    [InlineData("haiku+skills", "--builds", "local", "--ticket", MockRepository.TicketName)]
    [InlineData("haiku+skills", "--builds", "local")]
    [InlineData("--reference", "--builds", "local")]
    public async Task Assert_a_call_for_a_ticket_without_a_spec_stops_and_names_it(params string[] arguments)
    {
        MockSkills.AddSkilledTicket(_repository, "1-1-second");
        Array.ForEach(
            [.. Ticket.ReadAll(_repository.Files.BenchFolder)],
            ticket => File.Delete(ticket.SpecFile));
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, arguments);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(sessions.Requests);
        Assert.Contains("approved spec", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains(MockRepository.TicketName, _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_review_test_for_a_ticket_without_a_spec_stops_and_names_it()
    {
        File.Delete(_repository.AddPlantedChanges(MockRepository.TicketName).SpecFile);
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        ExitCode exitCode = await RunAsync(sessions, "--review-test", "haiku", "--builds", "local");

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Empty(sessions.Requests);
        Assert.Contains(
            $"no approved spec (spec.md) for: {MockRepository.TicketName}",
            _output.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_ladder_call_needs_no_spec_of_a_ticket_without_a_reference_solution()
    {
        _repository.AddTicketWithoutReference("1-1-second");
        File.Delete(Ticket.Find(["1-1-second"], _repository.Files.BenchFolder)[0].SpecFile);
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("session.jsonl"));

        await RunAsync(sessions, "haiku+skills", "--builds", "local");

        Assert.Contains("tickets with a reference.diff", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_session_of_a_writing_run_finds_the_approved_spec()
    {
        List<bool> found = [];
        MockSessions sessions = new MockSessions(request =>
        {
            string spec = Path.Combine(request.Folder, "specs", MockRepository.TicketName, "spec.md");
            found.Add(File.Exists(spec));
            return MockSessions.ReadFixture("session.jsonl");
        });

        await RunAsync(
            sessions, "haiku+skills", "--ticket", MockRepository.TicketName, "--builds", "local", "--repeats", "1");

        Assert.Equal([true], found);
    }
}
