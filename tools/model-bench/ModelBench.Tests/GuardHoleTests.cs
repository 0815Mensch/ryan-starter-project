using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GuardHoleTests : IDisposable
{
    private const string Named = MockOutsideRead.Named;

    private const string HoleFolder = "guard-holes";

    private static readonly Setup Haiku = Setup.Parse("haiku@low");

    private static readonly Limits Limits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly Ticket _ticket;

    public GuardHoleTests()
    {
        _ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
    }

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private ResultStore Store => new ResultStore(ResultsFolder);

    private string RunName => $"runs-local/{_ticket.Name}/{Haiku.FolderName}/1";

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    [Fact]
    public async Task Assert_a_refused_call_leaves_the_grade_to_decide_and_is_named_in_the_report()
    {
        RunResult result = Assert.Single(await RunAsync(Reading(MockOutsideRead.Refused), Haiku));

        Assert.True(result.IsPassed);
        Assert.Equal(FailReason.None, result.Reason);
        Assert.Equal([Named], result.Flags);
        string report = WriteReport();
        Assert.Contains($"{RunName}: {Named}", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Holes in the guard", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_call_that_got_through_stores_no_result_and_ends_the_call()
    {
        MockSessions sessions = Reading(MockOutsideRead.GotThrough);

        Setup reviewed = Setup.FromFolderName("haiku@low,sonnet@low");

        IReadOnlyList<RunResult> results = await RunAsync(sessions, reviewed, repeats: 3);

        Assert.Empty(results);
        Assert.Single(sessions.Requests);
        Assert.Empty(Store.ReadAll());
        Assert.Contains("hole in the guard", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains(Named, _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Nothing stored", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_hole_is_kept_and_named_until_deleted_and_the_run_is_made_again()
    {
        await RunAsync(Reading(MockOutsideRead.GotThrough), Haiku);
        Assert.True(File.Exists(Path.Combine(ResultsFolder, RunName, RunRecord.UnfinishedFolder, "change.diff")));
        RunResult again = Assert.Single(await RunAsync(Reading((_, session) => session), Haiku));

        Assert.True(again.IsPassed);
        string hole = Path.Combine(ResultsFolder, HoleFolder, RunName);
        Assert.True(File.Exists(Path.Combine(hole, "1", "transcript-1.jsonl")));
        string report = WriteReport();
        Assert.Contains("## Holes in the guard, to fix", report, StringComparison.Ordinal);
        Assert.Contains($"{RunName}: {Named}", report, StringComparison.Ordinal);
        Directory.Delete(hole, recursive: true);
        Assert.DoesNotContain("Holes in the guard", WriteReport(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_refused_call_of_a_reference_run_does_not_reject_it()
    {
        using MockReference reference = new MockReference { Alter = MockOutsideRead.Refused };

        Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());

        string report = reference.WriteReport();
        Assert.Contains("references/runs-local/", report, StringComparison.Ordinal);
        Assert.Contains(Named, report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_hole_in_a_reference_run_judges_nothing_and_the_next_call_solves_again()
    {
        using MockReference reference = new MockReference { Alter = MockOutsideRead.GotThrough };
        await File.WriteAllTextAsync(
            reference.ReferenceFile,
            "the old reference",
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(reference.CreateOrDeleteAsync);

        Assert.Equal("the old reference", reference.ReadReference());
        Assert.True(Directory.Exists(Path.Combine(reference.ResultsFolder, HoleFolder)));
        Assert.Contains("## Holes in the guard, to fix", reference.WriteReport(), StringComparison.Ordinal);
        reference.Alter = (_, session) => session;
        Assert.IsType<Accepted>(await reference.CreateOrDeleteAsync());
    }

    [Fact]
    public async Task Assert_a_hole_in_a_review_of_the_review_test_stops_it_and_stores_no_review()
    {
        MockSessions sessions = Reviewing(MockOutsideRead.GotThrough);

        ReviewTestResult result = await ReviewAsync(sessions);

        Assert.Contains(Named, Assert.IsType<ReviewTestResult.Stopped>(result).Reason, StringComparison.Ordinal);
        Assert.Single(sessions.Requests);
        Assert.Empty(new ReviewStore(ResultsFolder).ReadAll());
        Assert.Contains("## Holes in the guard, to fix", WriteReport(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_refused_call_of_a_review_is_named_in_the_report()
    {
        ReviewTestResult result = await ReviewAsync(Reviewing(MockOutsideRead.Refused));

        Assert.IsType<ReviewTestResult.Done>(result);
        string report = WriteReport();
        Assert.Contains("reviews-local/", report, StringComparison.Ordinal);
        Assert.Contains(Named, report, StringComparison.Ordinal);
    }

    private static MockSessions Reading(Func<SessionRequest, Finished, Finished> alter) =>
        new MockSessions(request => alter(request, MockSessions.ReadFixture("session.jsonl")));

    private static MockSessions Reviewing(Func<SessionRequest, Finished, Finished> alter) =>
        new MockSessions(request => alter(
            request,
            MockReviewedRun.Finish(
                session: "review",
                model: MockSessions.ExactModel,
                reply: MockReviewedRun.FindsNothing)));

    private string WriteReport() => Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

    private Task<IReadOnlyList<RunResult>> RunAsync(MockSessions sessions, Setup setup, int repeats = 1)
    {
        RunOptions options = new RunOptions(Store, Limits, MockBuildHost.Passing);
        TicketRun run = new TicketRun(_repository.Files, sessions, MockSessions.LoadModelAsync, options);
        MockTime time = new MockTime(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds));
        return new RepeatedRuns(run, options, time, _output).RunAsync(_ticket, setup, repeats);
    }

    private Task<ReviewTestResult> ReviewAsync(MockSessions sessions) =>
        new ReviewTest(new ReviewBench(
                _repository.Files,
                sessions,
                MockSessions.LoadModelAsync,
                new RunOptions(Store, Limits, MockBuildHost.Passing),
                ResultsFolder,
                new MockTime(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds)),
                _output))
            .RunAsync([ModelChoice.Parse("haiku")]);
}
