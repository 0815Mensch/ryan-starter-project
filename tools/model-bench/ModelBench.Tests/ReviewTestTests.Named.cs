using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    private const string Second = "1-2-second";

    private const string Third = "1-3-third";

    [Fact]
    public async Task Assert_only_the_named_tickets_are_reviewed_as_often_as_repeats_says()
    {
        AddThreeMoreTickets();
        AddTicketWithPlantedChanges("1-5-without-spec");
        File.Delete(Ticket.ReadAll(_reviews.Files.BenchFolder).Single(ticket => ticket.Name == "1-5-without-spec")
            .SpecFile);
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        ExitCode exit = await CallAsync(
            sessions, "--ticket", Second, "--ticket", Third, "--ticket", Second, "--repeats", "2");

        Assert.Equal(ExitCode.Done, exit);
        Assert.Equal(2 * 2 * Cases, sessions.Requests.Count);
        IReadOnlyList<ReviewResult> stored = _reviews.Store.ReadAll();
        Assert.Equal([Second, Third], stored.Select(review => review.Ticket).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal([1, 2], stored.Select(review => review.Repeat).Distinct().Order());
        Assert.DoesNotContain("Not run again", _reviews.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--ticket", Second, ReviewsOfAModel)]
    [InlineData("--repeats", "3", 4 * ReviewsOfAModel)]
    public async Task Assert_a_case_is_reviewed_3_times_with_only_one_of_the_options(
        string name,
        string value,
        int reviews)
    {
        AddThreeMoreTickets();
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);

        ExitCode exit = await CallAsync(sessions, name, value);

        Assert.Equal(ExitCode.Done, exit);
        Assert.Equal(reviews, sessions.Requests.Count);
    }

    [Theory]
    [InlineData("--repeats needs --ticket", "--repeats", "2")]
    [InlineData("--ticket needs one of:", "--ticket", "9-9-unknown")]
    [InlineData("no case of this test: 1-2-second", "--ticket", Second)]
    public async Task Assert_a_review_test_that_cannot_be_made_is_refused_before_any_session(
        string refusal,
        string name,
        string value)
    {
        _reviews.Repository.AddTicket(Second);
        MockSessions sessions = Reviewing(MockReviewedRun.FindsNothing);
        MockStartCheck check = new MockStartCheck();
        using StringWriter output = new StringWriter();
        CommandLine commandLine =
            new CommandLine(sessions, MockSessions.ResolveModelAsync, UserEnvironment.Read(), output)
            {
                StartCheck = check,
            };

        ExitCode exit = await commandLine.RunAsync(
            ["--review-test", Haiku, "--builds", "local", name, value], _reviews.Files.Root);

        Assert.Equal(ExitCode.WrongCall, exit);
        Assert.Contains(refusal, output.ToString(), StringComparison.Ordinal);
        Assert.Empty(check.Requests);
        Assert.Empty(sessions.Requests);
    }

    [Fact]
    public async Task Assert_a_call_with_named_tickets_reviews_nothing_without_skills_and_says_nothing_of_it()
    {
        AddThreeMoreTickets();
        await CallAsync(FindingFaults());
        Judge(named: 4);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);
        string[] everyTicket =
            [.. Ticket.ReadAll(_reviews.Files.BenchFolder).SelectMany(ticket => new[] { "--ticket", ticket.Name })];

        ExitCode exit = await CallAsync(next, everyTicket);

        Assert.Equal(ExitCode.Done, exit);
        Assert.Empty(next.Requests);
        Assert.DoesNotContain("Fails nearly everything", _reviews.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_call_without_named_tickets_reviews_a_model_that_fails_without_skills_too()
    {
        AddThreeMoreTickets();
        await CallAsync(FindingFaults());
        Judge(named: 4);
        MockSessions next = Reviewing(MockReviewedRun.FindsNothing);

        ExitCode exit = await CallAsync(next);

        Assert.Equal(ExitCode.Done, exit);
        Assert.Equal(4 * ReviewsOfAModel, next.Requests.Count);
    }

    private Task<ExitCode> CallAsync(MockSessions sessions, params string[] options) =>
        _reviews.CallAsync(sessions, ["--review-test", Haiku, "--builds", "local", .. options]);
}
