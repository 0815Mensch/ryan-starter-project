using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class CampaignTests : IDisposable
{
    private const string ChangedNote = "The worktree has changes";

    private const string Skipped = "Stopped, nothing stored:";

    private static readonly ModelChoice[] Models = [ModelChoice.Parse("gpt-oss:20b")];

    private static readonly Wrapper[] Wrappers = [Wrapper.ClaudeCode];

    private static readonly Wrapper[] FinalsWrappers = [Wrapper.ClaudeCode, Wrapper.OpenCode];

    private static readonly DateTimeOffset Start =
        DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds) - TimeSpan.FromMinutes(10);

    private static readonly TimeSpan[] TryTimes =
        [.. new[] { 0, 5, 10, 15 }.Select(minutes => TimeSpan.FromMinutes(minutes))];

    private readonly MockRepository _repository = MockStageRepository.Create();

    private readonly StringWriter _output = new StringWriter();

    private readonly MockTime _time = new MockTime(Start);

    private readonly List<TimeSpan> _calls = [];

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_a_stopped_stage_run_is_tried_3_more_times_5_minutes_apart()
    {
        StageReportResult report = await RunStageAsync(StopTheFirst(3));

        Assert.Equal(TryTimes, _calls.Take(TryTimes.Length));
        Assert.True(report.HasEveryRun);
    }

    [Fact]
    public async Task Assert_a_run_thrown_out_for_a_hole_is_tried_again_like_a_stop()
    {
        MockSessions sessions = new MockSessions(request => Record(_calls.Count < 3
            ? MockOutsideRead.GotThrough(request, MockSessions.ReadFixture("session.jsonl"))
            : MockSessions.ReadFixture("session.jsonl")));

        StageReportResult report = await RunStageAsync(sessions);

        Assert.Equal(TryTimes, _calls.Take(TryTimes.Length));
        Assert.True(report.HasEveryRun);
    }

    [Fact]
    public async Task Assert_a_run_still_stopped_is_skipped_and_the_call_goes_on()
    {
        await RunStageAsync(StopTheFirst(4));

        Assert.Equal(7, _calls.Count);
        Assert.Equal(
            ScreenTickets.Names.Skip(1),
            new ResultStore(ResultsFolder).ReadAll().Select(result => result.Ticket).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Assert_skipped_runs_are_listed_and_the_call_exits_with_1()
    {
        (TicketRun run, RepeatedRuns repeated) = CreateRuns(StopTheFirst(int.MaxValue));
        StageCommand command = new StageCommand(repeated, run, _repository.Files, ResultsFolder, _output);

        ExitCode exitCode = await command.RunAsync(
            new ScreenStage(new StageCall(Wrappers, Models), CommandArguments: []));

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Equal(16, _calls.Count);
        string report = ReadReport(StageReport.FileName);
        Assert.All(ScreenTickets.Names, ticket => Assert.Contains(
            $"- gpt-oss=20b@nothink+skills on {ticket}, repeat 1: {Skipped}",
            report,
            StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_usage_limit_counts_as_no_try()
    {
        Queue<Finished> outcomes = new Queue<Finished>(
        [
            MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp),
            .. Enumerable.Repeat(MockSessions.Finish(""), 3),
            .. Enumerable.Repeat(MockSessions.ReadFixture("session.jsonl"), ScreenTickets.Names.Count),
        ]);
        MockSessions sessions = new MockSessions(_ => Record(outcomes.Dequeue()));

        StageReportResult report = await RunStageAsync(sessions);

        Assert.Equal(8, _calls.Count);
        Assert.True(report.HasEveryRun);
    }

    [Fact]
    public async Task Assert_a_ladder_call_still_stops_at_once()
    {
        (_, RepeatedRuns repeated) = CreateRuns(StopTheFirst(int.MaxValue));
        SetupRuns runs = new SetupRuns(repeated, _output);

        bool isDone = await runs.ClimbAsync(
            [Setup.Parse("haiku@low")],
            Ticket.ReadAll(_repository.Files.BenchFolder),
            Ladder.RunsPerTicket);

        Assert.False(isDone);
        Assert.Equal([TimeSpan.Zero], _calls);
        Assert.Equal(Start, _time.GetUtcNow());
    }

    [Fact]
    public async Task Assert_every_report_prints_the_commit_and_the_ticket_and_skills_hashes()
    {
        using MockFinals finals = new MockFinals(Models);
        string commit = finals.CommitAll();
        string[] expected = ListExpectedLines(finals.Files, commit);

        await finals.ScreenFollowedAsync(FinalsWrappers);
        Assert.IsType<FinalsDone>(await finals.RunAsync(FinalsWrappers, Wrapper.OpenCode));
        Assert.Equal(ExitCode.Done, await finals.RunReportAsync());

        string[] reports =
            [StageReport.FileName, FinalsReport.FileName, Report.FileName];
        Assert.All(reports, file =>
        {
            string report = finals.ReadRecord(file);
            Assert.All(expected, line => Assert.Contains(line, report, StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task Assert_a_changed_worktree_is_noted()
    {
        using TemporaryFolder elsewhere = TemporaryFolder.Create("test-campaign");
        string results = Path.Combine(elsewhere.Path, ResultStore.FolderName);
        _repository.CommitAll();

        string clean = await ReportIntoAsync(results);
        TestFile.Write(Path.Combine(_repository.Files.Root, "added.txt"), "added");
        string changed = await ReportIntoAsync(results);

        Assert.DoesNotContain(ChangedNote, clean, StringComparison.Ordinal);
        Assert.Contains(ChangedNote, changed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_report_of_only_reviews_prints_the_hashes_of_their_tickets()
    {
        Ticket ticket = _repository.AddPlantedChanges(ScreenTickets.Names[0]);
        new ReviewStore(ResultsFolder).Save(
            MockReviewResults.Create(_repository.Files, ticket, caseName: "clean", findings: ""));

        string report = await ReportIntoAsync(ResultsFolder);

        Assert.Contains(
            $"- {ticket.Name}: {RunKey.HashTicket(_repository.Files, ticket)}",
            report,
            StringComparison.Ordinal);
    }

    private static string[] ListExpectedLines(RepositoryFiles files, string commit)
    {
        string wrappers = string.Join(", ", Enum.GetValues<Wrapper>().Select(WrapperNames.NameOf));
        return
        [
            $"Runner commit: {commit}",
            .. Ticket.ReadAll(files.BenchFolder)
                .Where(ticket => ScreenTickets.Names.Contains(ticket.Name))
                .Select(ticket => $"- {ticket.Name}: {RunKey.HashTicket(files, ticket)}"),
            $"- {RunKey.HashSkills(files)}: {wrappers}",
        ];
    }

    private async Task<string> ReportIntoAsync(string results)
    {
        ExitCode exitCode = await MockCommandLine.Create(StopTheFirst(0), _output)
            .RunAsync(["--report", "--results", results], _repository.Files.Root);
        Assert.Equal(ExitCode.Done, exitCode);
        return await File.ReadAllTextAsync(Path.Combine(results, Report.FileName));
    }

    private MockSessions StopTheFirst(int stops) => new MockSessions(_ => Record(_calls.Count < stops
        ? MockSessions.Finish("")
        : MockSessions.ReadFixture("session.jsonl")));

    private Finished Record(Finished outcome)
    {
        _calls.Add(_time.GetUtcNow() - Start);
        return outcome;
    }

    private (TicketRun Run, RepeatedRuns Repeated) CreateRuns(MockSessions sessions) =>
        MockStageRuns.Create(_repository.Files, sessions, _time, _output, MockSessions.LoadModelAsync);

    private Task<StageReportResult> RunStageAsync(MockSessions sessions)
    {
        (TicketRun run, RepeatedRuns repeated) = CreateRuns(sessions);
        return new StageRuns(repeated, run, _repository.Files, ResultsFolder)
            .RunAsync(new StageCall(Wrappers, Models));
    }

    private string ReadReport(string file) => File.ReadAllText(Path.Combine(ResultsFolder, file));
}
