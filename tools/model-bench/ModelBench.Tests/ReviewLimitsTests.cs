using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReviewLimitsTests
{
    private const string Fault = "/src/Toolshed/Fee.cs(4,1): error CS0029";

    [Fact]
    public async Task Assert_a_writer_without_time_left_is_not_asked()
    {
        using MockReviewedRun run = new MockReviewedRun()
        {
            Limits = MockReviewedRun.UsualLimits with { SessionMinutes = 0 },
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Empty(run.Sessions.Requests);
        Assert.Equal(FailReason.TimeCap, result.Reason);
    }

    [Fact]
    public async Task Assert_a_fix_whose_time_ends_before_its_first_message_is_a_time_cap()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Fix = _ => new TimedOut(Output: "", Errors: ""),
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.TimeCap, result.Reason);
    }

    [Fact]
    public async Task Assert_a_usage_limit_in_a_fix_that_timed_out_still_waits()
    {
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsFault)
        {
            Fix = _ => new TimedOut(Output: MockSessions.FormatRateLimit(MockSessions.UsedUp), Errors: ""),
        };

        Assert.IsType<Waiting>(await run.RunAsync());
    }

    [Fact]
    public async Task Assert_a_review_without_any_message_stops_the_run()
    {
        using MockReviewedRun run = new MockReviewedRun();
        run.AddReview(new TimedOut(Output: "", Errors: ""));

        Assert.IsType<Stopped>(await run.RunAsync());
    }

    [Fact]
    public async Task Assert_paths_of_the_builds_copy_are_relative_for_the_reviewer()
    {
        List<string> buildFolders = [];
        using MockReviewedRun run = new MockReviewedRun(MockReviewedRun.FindsNothing)
        {
            Host = new MockBuildHost(command =>
            {
                buildFolders.Add(command.Folder);
                string output = $"{command.Folder}{Fault} [{command.Folder}]";
                return Task.FromResult<BuildRun>(new Ran(new Finished(ExitCode: 1, Output: output, Errors: "")));
            }),
        };

        await run.RunToResultAsync();

        string prompt = Assert.Single(run.ReviewerCalls).Prompt;
        Assert.Contains($".{Fault} [.]", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(buildFolders[0], prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(TemporaryFolder.RunnerTemp, prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_paths_of_the_reviewers_copy_are_relative_for_the_writer()
    {
        using MockReviewedRun run = new MockReviewedRun();
        run.Review = request =>
        {
            string review = $"- Critical: {request.Folder}{Fault}\nVerdict: Not clean";
            run.AddReview(MockReviewedRun.FinishReview("review-1", review));
            run.AddReview(MockReviewedRun.FinishReview("review-2", MockReviewedRun.FindsNothing));
        };

        await run.RunToResultAsync();

        string prompt = run.WriterCalls.Last().Prompt;
        Assert.Contains($"- Critical: .{Fault}", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(TemporaryFolder.RunnerTemp, prompt, StringComparison.Ordinal);
    }
}
