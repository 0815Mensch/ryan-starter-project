using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.Mocks.MockReviewTest;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    [Fact]
    public async Task Assert_reusing_checks_leaves_the_run_keys_and_sandbox_rules_as_they_are()
    {
        SandboxBuildHost host = new SandboxBuildHost(
            _reviews.Files,
            MockSandbox.EndingWith(exitCode: 0, output: "built"),
            new Template(Name: "bench", BuildId: "1a2b"));
        RunKeys keys = new RunKeys(_reviews.Files, MockSessions.LoadModelAsync, ReviewLimits);
        ModelChoice model = ModelChoice.Parse(Haiku);
        Setup setup = new Setup(model, new WithReviewer(model), ReviewMethod.WithoutSkills);
        RunKey ofTheSetup = await keys.CreateAsync(_reviews.Ticket, setup, host.Place, SandboxRules.Of(host));

        await _reviews.RunAsync(Reviewing(MockReviewedRun.FindsNothing), host, Haiku);
        await _reviews.RunAsync(Reviewing(MockReviewedRun.FindsNothing), host, Haiku);

        ReviewResult[] without = [.. _reviews.Store.ReadAll().Where(review => !IsWithSkills(review))];
        Assert.Equal(ReviewsOfAModel, without.Length);
        Assert.All(without, stored => Assert.Equal(
            RunKey.ForCase(ofTheSetup, ReviewCases.Of(_reviews.Ticket).Single(found => found.Name == stored.Case)),
            stored.Key));
    }
}
