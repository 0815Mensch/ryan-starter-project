using System.Text.Json.Nodes;
using ModelBench.Machines;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class RunOriginTests
{
    private const string Local = MockModelServer.Model;

    private const string Claude = "haiku@low";

    private static readonly LocalModelFacts LocalModel =
        new LocalModelFacts(Local, MockModelServer.Digest, MockCatalog.Quantization);

    [Fact]
    public async Task Assert_a_writing_run_stores_its_start_in_utc_and_the_machine()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(Claude);

        RunResult result = await run.RunToResultAsync();

        AssertStartAndMachine(result.Origin);
    }

    [Fact]
    public async Task Assert_a_spec_run_stores_its_start_in_utc_and_the_machine()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync($"{Claude}+skills");

        TicketRunOutcome outcome = await run.RunSpecAsync();

        AssertStartAndMachine(Assert.IsType<SpecStored>(outcome).Result.Origin);
    }

    [Fact]
    public async Task Assert_a_review_stores_its_start_in_utc_the_machine_and_its_local_model()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(Local);

        ReviewTestResult test = await run.RunReviewTestAsync();

        IReadOnlyList<ReviewResult> reviews = Assert.IsType<ReviewTestResult.Done>(test).Results;
        Assert.NotEmpty(reviews);
        Assert.All(reviews, review =>
        {
            AssertStartAndMachine(review.Origin);
            Assert.Equal([LocalModel], review.Origin?.LocalModels);
            Assert.Equal(MockModelServer.ContextSize, Assert.Single(review.LocalLoads).ContextSize);
        });
    }

    [Fact]
    public async Task Assert_a_local_run_stores_the_settings_and_the_models()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(Local);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal([MockMachine.Setting], result.Origin?.OllamaSettings);
        Assert.Equal([LocalModel], result.Origin?.LocalModels);
        Assert.Equal(MockModelServer.ContextSize, Assert.Single(result.LocalLoads).ContextSize);
    }

    [Fact]
    public async Task Assert_a_run_of_claude_models_stores_no_settings_and_no_models()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(Claude);

        RunResult result = await run.RunToResultAsync();

        Assert.NotNull(result.Origin);
        Assert.Null(result.Origin.OllamaSettings);
        Assert.Empty(result.Origin.LocalModels);
    }

    [Fact]
    public async Task Assert_the_machine_is_read_once_for_all_runs_of_a_call()
    {
        MockMachine machine = new MockMachine();
        RunOrigins origins = new RunOrigins(machine, new MockCatalog(), new MockTime(MockLocalRun.Start));

        await origins.StartAsync(Setup.Parse(Local));
        await origins.StartAsync(Setup.Parse($"{Claude}/{Local}"));

        Assert.Equal(1, machine.FactReads);
        Assert.Equal(1, machine.SettingReads);
    }

    [Fact]
    public async Task Assert_a_local_reviewer_of_a_claude_writer_is_named()
    {
        RunOrigins origins = new RunOrigins(new MockMachine(), new MockCatalog(), TimeProvider.System);

        RunOrigin origin = await origins.StartAsync(Setup.Parse($"{Claude}/{Local}"));

        Assert.Equal([LocalModel], origin.LocalModels);
    }

    [Fact]
    public async Task Assert_a_command_stores_the_facts_of_its_machine()
    {
        using MockRepository repository = MockRepository.Create("\n");
        using StringWriter output = new StringWriter();
        MockSkills.Write(repository.Files);
        MockSkills.WriteStory(repository.ReadTicket());
        MockSessions sessions =
            new MockSessions(request => MockReviewedRun.Finish("session", request.ExactModel, "READY"));
        Dictionary<string, string> environment = UserEnvironment.Read();
        CommandLine command = new CommandLine(sessions, MockSessions.ResolveModelAsync, environment, output)
        {
            StartCheck = new MockStartCheck(),
            Machine = new MockMachine(),
        };
        string setup = $"{Claude}+skills-continuous";
        string[] arguments = [setup, "--ticket", MockRepository.TicketName, "--repeats", "1", "--builds", "local"];

        await command.RunAsync(arguments, repository.Files.ProjectFolder);

        RunResult result = Assert.Single(ReadResults(repository));
        Assert.Equivalent(MockMachine.Facts, result.Origin?.Machine, strict: true);
    }

    [Fact]
    public async Task Assert_a_result_stored_earlier_still_reads()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(Claude);
        await run.RunToResultAsync();
        string file = Path.Combine(run.RunFolder, ResultFiles.ResultFile);
        string text = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        JsonObject stored = Assert.IsType<JsonObject>(JsonNode.Parse(text));
        Assert.True(stored.Remove(nameof(RunResult.Origin)));
        await File.WriteAllTextAsync(file, stored.ToJsonString(), TestContext.Current.CancellationToken);

        Assert.True(ResultStore.TryRead(run.RunFolder, out RunResult? result));
        Assert.Null(result.Origin);
    }

    private static IEnumerable<RunResult> ReadResults(MockRepository repository) =>
        new ResultStore(Path.Combine(repository.Files.Root, ResultStore.FolderName)).ReadAll();

    private static void AssertStartAndMachine(RunOrigin? origin)
    {
        Assert.NotNull(origin);
        Assert.Equal(MockLocalRun.Start, origin.StartedAt);
        Assert.Equal(TimeSpan.Zero, origin.StartedAt.Offset);
        Assert.Equivalent(MockMachine.Facts, origin.Machine, strict: true);
    }
}
