using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using BuildRun = ModelBench.Grading.BuildRun;
using Ran = ModelBench.Grading.Ran;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    [Fact]
    public async Task Assert_identical_files_are_checked_once_for_all_repeats_and_models()
    {
        int builds = 0;
        MockBuildHost host = new MockBuildHost(_ =>
        {
            builds++;
            Finished finished = new Finished(ExitCode: 0, Output: $"build {builds}.", Errors: "");
            return Task.FromResult<BuildRun>(new Ran(finished));
        });
        List<string> results = [];
        MockSessions sessions = Watching(request => results.Add(ReadCheckResult(request)));

        await RunAsync(sessions, host, Haiku, "sonnet");

        Assert.Equal(SetsOfCheckedFiles, builds);
        Assert.Equal(Models * ReviewsOfAModel, results.Count);
        Assert.Equal(SetsOfCheckedFiles, results.Distinct().Count());
        Assert.All(
            results.GroupBy(result => result),
            sameResult => Assert.Equal(Models * RepeatsOfAReview, sameResult.Count()));
    }

    [Fact]
    public async Task Assert_reusing_checks_leaves_the_run_keys_and_sandbox_rules_as_they_are()
    {
        SandboxBuildHost host = new SandboxBuildHost(
            _repository.Files,
            MockSandbox.EndingWith(exitCode: 0, output: "built"),
            new Template(Name: "bench", BuildId: "1a2b"));
        RunKeys keys = new RunKeys(_repository.Files, MockSessions.LoadModelAsync, Limits);
        ModelChoice model = ModelChoice.Parse(Haiku);
        Setup setup = new Setup(model, new WithReviewer(model), ReviewMethod.WithoutSkills);
        RunKey ofTheSetup = await keys.CreateAsync(_ticket, setup, host.Place, SandboxRules.Of(host));

        await RunAsync(Reviewing(MockReviewedRun.FindsNothing), host, Haiku);

        ReviewResult[] without = [.. Store.ReadAll().Where(review => !IsWithSkills(review))];
        Assert.Equal(ReviewsOfASetup, without.Length);
        Assert.All(without, stored => Assert.Equal(
            RunKey.ForCase(ofTheSetup, ReviewCases.Of(_ticket).Single(found => found.Name == stored.Case)),
            stored.Key));
    }

    private static string ReadCheckResult(SessionRequest request)
    {
        string file = Path.Combine(request.TempFolder, "check.txt");
        string given = request.Skills == SkillSet.None ? request.Prompt : File.ReadAllText(file);
        return Regex.Match(given, @"build \d+\.", RegexOptions.None, Regex.InfiniteMatchTimeout).Value;
    }
}
