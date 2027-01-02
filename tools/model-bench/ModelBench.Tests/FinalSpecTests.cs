using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed class FinalSpecTests : IDisposable
{
    private static readonly RepositoryFiles Real = new RepositoryFiles(Fixture.Locate("../../../.."));

    private readonly MockReviewTest _reviews = new MockReviewTest();

    private string SpecInCopy => Ticket.LocateSpecInCopy(_reviews.Ticket.Name);

    public void Dispose() => _reviews.Dispose();

    [Fact]
    public async Task Assert_each_case_of_the_review_test_shows_the_finalized_spec()
    {
        List<string> seen = [];

        await _reviews.RunAsync(WatchingSpec(seen), Haiku);

        Assert.Equal(ReviewsOfAModel, seen.Count);
        Assert.All(seen, spec => Assert.Equal(MockRepository.FinalSpecText, spec));
    }

    [Fact]
    public async Task Assert_a_finalized_spec_with_CRLF_line_ends_reaches_the_reviewer_with_LF()
    {
        await File.WriteAllTextAsync(
            _reviews.Ticket.FinalSpecFile,
            "# Late fee\r\n## Description\r\nWindows lines.\r\n## Acceptance criteria\r\n",
            TestContext.Current.CancellationToken);
        List<string> seen = [];

        await _reviews.RunAsync(WatchingSpec(seen), Haiku);

        Assert.NotEmpty(seen);
        Assert.All(seen, spec => Assert.Equal(
            "# Late fee\n## Description\nWindows lines.\n## Acceptance criteria\n",
            spec));
    }

    [Theory]
    [InlineData("haiku@low+skills")]
    [InlineData("haiku@low+skills-continuous")]
    [InlineData("--spec-test", "haiku@low+skills-continuous")]
    public Task Assert_no_writer_session_can_read_the_finalized_spec(params string[] call) =>
        AssertNoSessionReadsTheFinalizedSpecAsync([.. call, "--ticket", _reviews.Ticket.Name, "--repeats", "1"]);

    [Fact]
    public Task Assert_no_spec_reviewer_can_read_the_finalized_spec() =>
        AssertNoSessionReadsTheFinalizedSpecAsync("--spec-review-test", "haiku");

    [Fact]
    public Task Assert_no_session_writing_a_reference_spec_can_read_the_finalized_spec()
    {
        File.Delete(_reviews.Ticket.SpecFile);
        return AssertNoSessionReadsTheFinalizedSpecAsync("--reference-spec");
    }

    [Fact]
    public async Task Assert_a_changed_finalized_spec_outdates_a_review_of_code_and_not_of_a_spec()
    {
        MockPlantedSpecs.Write(_reviews.Ticket);
        string[] specCall = ["--spec-review-test", Haiku, "--builds", "local"];
        await _reviews.RunAsync(Watching(_ => { }), Haiku);
        await _reviews.CallAsync(Watching(_ => { }), specCall);
        await File.AppendAllTextAsync(
            _reviews.Ticket.FinalSpecFile,
            "- [x] 2. One more criterion.\n",
            TestContext.Current.CancellationToken);
        MockSessions ofCode = Watching(_ => { });
        MockSessions ofSpecs = Watching(_ => { });

        await _reviews.RunAsync(ofCode, Haiku);
        await _reviews.CallAsync(ofSpecs, specCall);

        Assert.Equal(ReviewsOfAModel, ofCode.Requests.Count);
        Assert.All(_reviews.Store.ReadAll(), review => Assert.True(IsWithSkills(review)));
        Assert.Empty(ofSpecs.Requests);
    }

    [Fact]
    public async Task Assert_the_review_test_refuses_a_ticket_without_a_finalized_spec()
    {
        File.Delete(_reviews.Ticket.FinalSpecFile);
        MockSessions sessions = Watching(_ => { });

        ExitCode exit = await _reviews.CallAsync(sessions, "--review-test", Haiku, "--builds", "local");

        Assert.Equal(ExitCode.Stopped, exit);
        Assert.Contains("final-spec.md", _reviews.Output, StringComparison.Ordinal);
        Assert.Contains(_reviews.Ticket.Name, _reviews.Output, StringComparison.Ordinal);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public void Assert_every_ticket_has_a_finalized_spec_that_keeps_the_approved_criteria()
    {
        Ticket[] tickets = [.. Ticket.ReadAll(Real.BenchFolder)];

        Assert.All(tickets, ticket => Assert.Equal(
            $"{ticket.Name}: ",
            $"{ticket.Name}: {FinalSpec.FindFaultOf(ticket)}"));
    }

    private async Task AssertNoSessionReadsTheFinalizedSpecAsync(params string[] call)
    {
        MockWriterPrompt.Write(_reviews.Files);
        MockSkills.WriteStory(_reviews.Ticket);
        MockPlantedSpecs.Write(_reviews.Ticket);
        List<string> seen = [];
        MockSessions sessions = Watching(request => seen.Add(SessionSight.ReadAll(request)));

        await _reviews.CallAsync(sessions, [.. call, "--builds", "local"]);

        Assert.True(seen.Count > 0, _reviews.Output);
        Assert.All(seen, sight => Assert.DoesNotContain(
            MockRepository.FinalSpecMark,
            sight,
            StringComparison.Ordinal));
    }

    private MockSessions WatchingSpec(List<string> seen) => Watching(request =>
        seen.Add(File.ReadAllText(Path.Combine(request.Folder, SpecInCopy))));
}
