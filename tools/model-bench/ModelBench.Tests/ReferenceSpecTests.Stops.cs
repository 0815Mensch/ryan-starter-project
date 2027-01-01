using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReferenceSpecTests
{
    [Fact]
    public async Task Assert_a_hole_in_the_guard_stores_nothing()
    {
        _alter = MockOutsideRead.GotThrough;

        bool isDone = await CreateAsync();

        Assert.False(isDone, _log.ToString());
        Assert.False(File.Exists(Ticket.SpecFile), "No spec is stored.");
        Assert.Contains("a person has to look", _log.ToString(), StringComparison.Ordinal);
        Assert.Contains($"- {ReferenceSpec.StoreFolder}/spec-runs-local/", WriteReport(), StringComparison.Ordinal);
        Assert.Contains("## Holes in the guard, to fix", WriteReport(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assert_a_stopped_run_is_logged_and_the_call_goes_on_to_the_next_ticket(bool isHole)
    {
        const string secondName = "4-1-other";
        Ticket first = Ticket;
        MockSkills.AddSkilledTicket(_repository, secondName);
        Ticket second = Ticket.Find([secondName], _repository.Files.BenchFolder)[0];
        File.Delete(second.SpecFile);
        Func<SessionRequest, Finished, Finished> stop = isHole
            ? MockOutsideRead.GotThrough
            : (_, _) => MockSessions.Finish("");
        int writers = 0;
        _alter = (request, session) =>
        {
            bool isFirstWriter = request.Role == Role.Writer && writers++ == 0;
            return isFirstWriter ? stop(request, session) : session;
        };

        bool isDone = await CreateCommand().CreateMissingAsync([first, second]);

        Assert.False(isDone, _log.ToString());
        Assert.False(File.Exists(first.SpecFile), "The stopped ticket stores no spec.");
        Assert.True(File.Exists(second.SpecFile), _log.ToString());
        Assert.Contains(
            $"{first.Name}: No reference spec stored, a person has to look: ",
            _log.ToString(),
            StringComparison.Ordinal);
        Assert.Contains($"{second.Name}: Reference spec stored", _log.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(
            Directory.EnumerateFiles(
                Path.Combine(ResultsFolder, ReferenceSpec.StoreFolder),
                "transcript-*.jsonl",
                SearchOption.AllDirectories));
    }
}
