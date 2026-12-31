using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockReviewTest : IDisposable
{
    public const string Haiku = "haiku";

    public const int Cases = 3;

    public const int RepeatsOfAReview = 3;

    public const int SkillSets = 2;

    public const int ReviewsOfASetup = Cases * RepeatsOfAReview;

    public const int ReviewsOfAModel = SkillSets * ReviewsOfASetup;

    public static readonly Limits ReviewLimits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly StringWriter _output = new StringWriter();

    public MockReviewTest()
    {
        Ticket = Repository.AddPlantedChanges(MockRepository.TicketName);
        MockReviewPrompt.Write(Files);
        MockSkills.Write(Files);
    }

    public MockRepository Repository { get; } = MockRepository.Create("\n");

    public RepositoryFiles Files => Repository.Files;

    public Ticket Ticket { get; }

    public MockTime Time { get; } =
        new MockTime(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds).AddMinutes(-10));

    public string Output => _output.ToString();

    public string ResultsFolder => Path.Combine(Files.Root, ResultStore.FolderName);

    public ReviewStore Store => new ReviewStore(ResultsFolder);

    public static Finished Reply(string review) =>
        MockReviewedRun.Finish(session: "review", model: MockSessions.ExactModel, reply: review);

    public static MockSessions Watching(Action<SessionRequest> watch) => new MockSessions(request =>
    {
        watch(request);
        return Reply(MockReviewedRun.FindsNothing);
    });

    public static bool IsWithSkills(ReviewResult review) =>
        review.Setup.EndsWith("+skills", StringComparison.Ordinal);

    public void Dispose()
    {
        Repository.Dispose();
        _output.Dispose();
    }

    public Task<ExitCode> CallAsync(ISessionRunner sessions, params string[] arguments) =>
        MockCommandLine.Create(sessions, _output).RunAsync(arguments, Files.Root);

    public Task<ReviewTestResult> RunAsync(ISessionRunner sessions, params string[] reviewers) =>
        RunAsync(sessions, MockBuildHost.Passing, reviewers);

    public Task<ReviewTestResult> RunAsync(ISessionRunner sessions, IBuildHost host, params string[] reviewers) =>
        new ReviewTest(new ReviewBench(
                Files,
                sessions,
                MockSessions.LoadModelAsync,
                new RunOptions(new ResultStore(ResultsFolder), ReviewLimits, host),
                ResultsFolder,
                Time,
                _output))
            .RunAsync([.. reviewers.Select(ModelChoice.Parse)]);
}
