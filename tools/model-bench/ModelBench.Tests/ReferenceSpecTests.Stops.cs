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
    [InlineData(StopKind.GuardHole)]
    [InlineData(StopKind.BrokenSession)]
    public async Task Assert_a_stopped_run_is_logged_and_the_call_goes_on_to_the_next_ticket(StopKind kind)
    {
        const string secondName = "4-1-other";
        Ticket first = Ticket;
        MockSkills.AddSkilledTicket(_repository, secondName);
        Ticket second = Ticket.Find([secondName], _repository.Files.BenchFolder)[0];
        File.Delete(second.SpecFile);
        Func<SessionRequest, Finished, Finished> stop = kind == StopKind.GuardHole
            ? MockOutsideRead.GotThrough
            : (_, _) => MockSessions.Finish("");
        int writers = 0;
        _alter = (request, session) =>
        {
            bool isFirstWriter = request.Role == Role.Writer && writers++ == 0;
            return isFirstWriter ? stop(request, session) : session;
        };

        bool isDone = await CreateCommand().CreateMissingAsync([first, second], isNamed: true);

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

    [Fact]
    public async Task Assert_without_ticket_a_stopped_run_is_kept_and_not_run_again()
    {
        _alter = (_, _) => MockSessions.Finish("");
        await CreateAsync();

        await AssertKeptRunIsNotRunAgainAsync();
    }

    [Fact]
    public async Task Assert_without_ticket_a_faulted_run_is_kept_and_not_run_again()
    {
        _answers = _answers with { Review = MockReviewedRun.FindsFault };
        await CreateAsync();

        await AssertKeptRunIsNotRunAgainAsync();
    }

    [Fact]
    public async Task Assert_the_command_without_ticket_does_not_run_a_kept_run_again()
    {
        _alter = (_, _) => MockSessions.Finish("");
        await CreateCommandLine(new MockStartCheck()).RunAsync(
            ["--reference-spec", "--ticket", Ticket.Name, "--builds", "local"],
            _repository.Files.ProjectFolder);
        string[] kept = ListStoreFiles();
        int sessions = _sessions.Requests.Count;

        ExitCode exitCode = await CreateCommandLine(new MockStartCheck()).RunAsync(
            ["--reference-spec", "--builds", "local"],
            _repository.Files.ProjectFolder);

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Equal(sessions, _sessions.Requests.Count);
        Assert.Equal(kept, ListStoreFiles());
    }

    [Fact]
    public async Task Assert_with_ticket_a_kept_run_is_run_again()
    {
        _alter = (_, _) => MockSessions.Finish("");
        await CreateAsync();
        Assert.False(File.Exists(Ticket.SpecFile), "The stopped run stores no spec.");
        int sessions = _sessions.Requests.Count;
        _alter = (_, session) => session;

        bool isDone = await CreateAsync();

        Assert.True(isDone, _log.ToString());
        Assert.True(File.Exists(Ticket.SpecFile), _log.ToString());
        Assert.True(_sessions.Requests.Count > sessions, "The ticket is run again.");
    }

    private async Task AssertKeptRunIsNotRunAgainAsync()
    {
        string[] kept = ListStoreFiles();
        int sessions = _sessions.Requests.Count;

        bool isDone = await CreateCommand().CreateMissingAsync([Ticket], isNamed: false);

        Assert.False(isDone, _log.ToString());
        Assert.Equal(sessions, _sessions.Requests.Count);
        Assert.Equal(kept, ListStoreFiles());
        Assert.Contains("kept and not run again without --ticket", _log.ToString(), StringComparison.Ordinal);
    }

    private string[] ListStoreFiles() =>
        Directory.GetFiles(Path.Combine(ResultsFolder, ReferenceSpec.StoreFolder), "*", SearchOption.AllDirectories)
            .Order()
            .ToArray();
}

public enum StopKind
{
    GuardHole,
    BrokenSession,
}
