using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class LadderTests : IDisposable
{
    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private static readonly Setup Sonnet = Setup.Parse("sonnet@low");

    private static readonly Limits Limits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-ladder");

    private readonly StringWriter _output = new StringWriter();

    private readonly ResultStore _store;

    public LadderTests()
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
    public async Task Assert_tiers_run_in_order_from_1()
    {
        AddTickets("5-1-charged-twice", "5-2-reservations", "5-3-overdue");
        AddTickets("4-1-queue", "4-2-safe-save", "4-3-reminders");
        AddTickets("3-1-condition", "3-2-discount", "3-3-loan-limit");
        AddTickets("2-2-closed-days", "2-3-grace", "1-1-late-fee", "1-2-search", "1-3-return");

        LadderResult result = await ClimbAsync(MockFailing());

        Assert.Equal(new Climbed(HighestPassedTier: 5, Passed: 45, Runs: 45), result);
        string[] inOrder =
        [
            "1-1-late-fee", "1-2-search", "1-3-return",
            "2-1-sample", "2-2-closed-days", "2-3-grace",
            "3-1-condition", "3-2-discount", "3-3-loan-limit",
            "4-1-queue", "4-2-safe-save", "4-3-reminders",
            "5-1-charged-twice", "5-2-reservations", "5-3-overdue",
        ];
        Assert.Equal(
            inOrder.SelectMany(ticket => new[] { 1, 2, 3 }.Select(repeat => $"{ticket}, repeat {repeat}")),
            ListRuns());
    }

    [Fact]
    public async Task Assert_8_of_9_passes_the_tier()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return", "2-2-closed-days", "2-3-grace");
        MockSessions sessions = MockFailing(4);

        LadderResult result = await ClimbAsync(sessions);

        Assert.Equal(3, Assert.IsType<Halted>(result).Tier);
        Assert.Equal(18, sessions.Requests.Count);
        Assert.Contains("tier 1: 8 of 9 runs passed", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 0, 7, 9)]
    [InlineData(9, 1, 16, 18)]
    public async Task Assert_7_of_9_stops_after_the_tier(int firstFailed, int highestPassed, int passed, int runs)
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return", "2-2-closed-days", "2-3-grace");
        AddTickets("3-1-condition", "3-2-discount", "3-3-loan-limit");
        MockSessions sessions = MockFailing(firstFailed, firstFailed + 1);

        LadderResult result = await ClimbAsync(sessions);

        Assert.Equal(new Climbed(highestPassed, passed, runs), result);
        Assert.Equal(runs, sessions.Requests.Count);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(4, 0)]
    [InlineData(2, 1)]
    public async Task Assert_a_tier_without_3_tickets_with_references_halts(int withReference, int without)
    {
        AddTickets([.. Enumerable.Range(1, withReference).Select(number => $"1-{number}-late-fee")]);
        string[] unreferenced = [.. Enumerable.Range(1, without).Select(number => $"1-{number}-without")];
        Array.ForEach(unreferenced, _repository.AddTicketWithoutReference);
        MockSessions sessions = MockFailing();

        LadderResult result = await ClimbAsync(sessions);

        Assert.Equal(1, Assert.IsType<Halted>(result).Tier);
        Assert.Contains("3 tickets with a reference.diff", result.Summary, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_ticket_without_a_reference_is_left_out()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");
        _repository.AddTicketWithoutReference("1-4-without");

        await ClimbAsync(MockFailing(0, 1));

        Assert.Equal(9, ListRuns().Count());
        Assert.DoesNotContain("1-4-without", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_run_that_stores_nothing_interrupts_the_ladder()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("not-logged-in.jsonl"));

        LadderResult result = await ClimbAsync(sessions);

        Assert.Equal(new Interrupted(Tier: 1), result);
        Assert.Single(sessions.Requests);
    }

    [Fact]
    public async Task Assert_each_setup_climbs_on_its_own()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");
        MockSessions sessions = new MockSessions(request => MockSessions.ReadFixture(
            request.Model == Haiku.Writer ? "turn-cap.jsonl" : "session.jsonl"));

        bool isDone = await CreateSetupRuns(sessions).ClimbAsync([Haiku, Sonnet], ReadTickets(), Ladder.RunsPerTicket);

        Assert.False(isDone);
        Assert.Equal(18, sessions.Requests.Count);
        Assert.Contains("haiku@low: Highest tier passed: 0.", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("sonnet@low: Halted at tier 2", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_setups_that_end_their_climb_are_done()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");

        bool isDone = await CreateSetupRuns(MockFailing(0, 1)).ClimbAsync([Haiku], ReadTickets(), Ladder.RunsPerTicket);

        Assert.True(isDone);
    }

    [Fact]
    public async Task Assert_an_interrupted_ladder_ends_the_call()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");
        MockSessions sessions = new MockSessions(_ => MockSessions.ReadFixture("not-logged-in.jsonl"));

        bool isDone = await CreateSetupRuns(sessions).ClimbAsync([Haiku, Sonnet], ReadTickets(), Ladder.RunsPerTicket);

        Assert.False(isDone);
        Assert.Single(sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_hole_in_the_guard_ends_the_call_with_its_tier_not_judged()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");
        MockSessions sessions = new MockSessions(request =>
            MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl")));

        bool isDone = await CreateSetupRuns(sessions).ClimbAsync([Haiku, Sonnet], ReadTickets(), Ladder.RunsPerTicket);

        Assert.False(isDone);
        Assert.Single(sessions.Requests);
        Assert.Contains("haiku@low: Interrupted at tier 1.", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 6)]
    public async Task Assert_with_fewer_than_3_repeats_only_tier_1_runs_and_none_is_decided(int repeats, int runs)
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return", "2-2-closed-days", "2-3-grace");
        MockSessions sessions = MockFailing();

        LadderResult result = await ClimbAsync(sessions, repeats);

        Assert.Equal(new Undecided(), result);
        Assert.Equal(runs, sessions.Requests.Count);
        Assert.DoesNotContain("runs passed", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_tier_is_failed_by_repeats_1_to_3_with_a_further_repeat_run()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");
        MockSessions sessions = MockFailing(0, 1);

        LadderResult result = await ClimbAsync(sessions, repeats: 4);

        Assert.Equal(new Climbed(HighestPassedTier: 0, Passed: 7, Runs: 9), result);
        Assert.Equal(12, sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_further_repeats_are_run_but_do_not_decide_the_tier()
    {
        AddTickets("1-1-late-fee", "1-2-search", "1-3-return");

        LadderResult result = await ClimbAsync(MockFailing(3, 7), repeats: 4);

        Assert.Equal(2, Assert.IsType<Halted>(result).Tier);
        Assert.Contains("tier 1: 9 of 9 runs passed", _output.ToString(), StringComparison.Ordinal);
    }

    private static MockSessions MockFailing(params int[] failedCalls)
    {
        int call = 0;
        return new MockSessions(_ => MockSessions.ReadFixture(
            failedCalls.Contains(call++) ? "turn-cap.jsonl" : "session.jsonl"));
    }

    private void AddTickets(params string[] names) => Array.ForEach(names, _repository.AddTicket);

    private IReadOnlyList<Ticket> ReadTickets() => Ticket.ReadAll(_repository.Files.BenchFolder);

    private IEnumerable<string> ListRuns() =>
        _output.ToString()
            .Split('\n', StringSplitOptions.TrimEntries)
            .Where(line => line.StartsWith("haiku@low on ", StringComparison.Ordinal))
            .Select(line => line["haiku@low on ".Length..]);

    private Task<LadderResult> ClimbAsync(MockSessions sessions, int repeats = Ladder.RunsPerTicket) =>
        new Ladder(CreateRuns(sessions), ReadTickets(), _output).RunAsync(Haiku, repeats);

    private SetupRuns CreateSetupRuns(MockSessions sessions) => new SetupRuns(CreateRuns(sessions), _output);

    private RepeatedRuns CreateRuns(MockSessions sessions)
    {
        RunOptions options = new RunOptions(_store, Limits, MockBuildHost.Passing);
        TicketRun run = new TicketRun(_repository.Files, sessions, MockSessions.LoadModelAsync, options);
        return new RepeatedRuns(run, options, TimeProvider.System, _output);
    }
}
