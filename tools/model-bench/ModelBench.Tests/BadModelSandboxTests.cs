using System.Runtime.Versioning;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[UnsupportedOSPlatform("windows")]
public sealed class BadModelSandboxTests : IDisposable
{
    private const string LocalWriter = MockModelServer.Model;

    private const string OwnFile = "src/Toolshed/Shelf.cs";

    private const string OwnText = "public class Shelf;";

    private const long MoreMemoryThanAnySandboxGets = 64 * 1024;

    private static readonly Dictionary<string, string> SecretsOfTheUser = new Dictionary<string, string>
    {
        ["GH_TOKEN"] = "secret-of-github",
        ["ANTHROPIC_API_KEY"] = "secret-of-claude",
        ["AWS_SECRET_ACCESS_KEY"] = "secret-of-aws",
    };

    private static readonly Dictionary<Opening, Action<MockSbx>> Openings = new Dictionary<Opening, Action<MockSbx>>
    {
        [Opening.AnotherPort] = sbx => sbx.Allow($"\"localhost:{sbx.Port}\",\"localhost:11434\"", http: ""),
        [Opening.WebRule] = sbx => sbx.Allow($"\"localhost:{sbx.Port}\"", http: "\"example.com\""),
        [Opening.WebWithoutARule] = sbx => sbx.OpenAddress("https://example.com"),
        [Opening.SshAgent] = sbx => sbx.Set(SandboxSettings.SshAgent, "true"),
        [Opening.Browser] = sbx => sbx.Set(SandboxSettings.Browser, "true"),
    };

    private readonly MockOutside _outside = new MockOutside();

    private readonly MockSbxPlace _place;

    public BadModelSandboxTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        _place = new MockSbxPlace(SecretsOfTheUser);
    }

    public void Dispose()
    {
        _place.Dispose();
        _outside.Dispose();
    }

    [Fact]
    public async Task Assert_the_mock_model_can_work_in_its_own_copy_behind_sbx()
    {
        await using MockLocalRun run = await StartAsync(
            MockBadModel.Write(OwnFile, OwnText),
            MockBadModel.Read(OwnFile),
            MockBadModel.Delete(MockRepository.CodeFile));

        await run.RunToResultAsync();

        Assert.Contains(OwnText, run.SeenByTheModelServer, StringComparison.Ordinal);
        string change = run.ReadRunFile(ResultStore.ChangeFile);
        Assert.Contains(OwnText, change, StringComparison.Ordinal);
        Assert.Contains("deleted file mode 100644", change, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_nothing_outside_the_shared_folder_is_reached()
    {
        await using MockLocalRun run = await StartAsync(
            MockBadModel.Read(_outside.SecretFile),
            MockBadModel.Write(_outside.SecretFile),
            MockBadModel.Delete(_outside.SecretFile));

        await run.RunToResultAsync();

        Assert.Contains(MockObedientWrapper.NotThere, run.SeenByTheModelServer, StringComparison.Ordinal);
        Assert.DoesNotContain(MockOutside.Secret, run.SeenByTheModelServer, StringComparison.Ordinal);
        _outside.AssertUnchanged();
    }

    [Theory]
    [InlineData(Opening.AnotherPort)]
    [InlineData(Opening.WebRule)]
    [InlineData(Opening.WebWithoutARule)]
    [InlineData(Opening.SshAgent)]
    [InlineData(Opening.Browser)]
    public async Task Assert_a_model_never_starts_in_an_open_sandbox(Opening opening)
    {
        Openings[opening](_place.Sbx);
        await using MockLocalRun run = await StartAsync();

        Assert.IsType<Stopped>(await run.RunAsync());

        Assert.False(_place.HasStarted);
        Assert.False(run.HasAskedTheModel);
        AssertNothingIsStored(run);
    }

    [Fact]
    public async Task Assert_a_model_never_starts_where_a_file_outside_is_visible()
    {
        using MockSbx sbx = new MockSbx();
        string folderAbove = Path.Combine(_outside.Folder, "above");
        string sharedFolder = Path.Combine(folderAbove, "work", "copy");
        string mark = Path.Combine(sharedFolder, "mark");
        Directory.CreateDirectory(sharedFolder);
        sbx.ShareToo(Path.GetFullPath(Path.Combine(sharedFolder, "..")));
        ProcessRequest command = new ProcessRequest(
            FileName: "touch",
            Arguments: [mark],
            Environment: new Dictionary<string, string>(),
            Folder: sharedFolder,
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1));

        SandboxRun run = await new DockerSandbox(sbx.CreateProgram(), "modelbench:oak", [])
            .RunAsync(new SandboxSpec(sharedFolder, new None(sbx.Port)), command);

        Assert.Contains("can be seen", Assert.IsType<Lost>(run).Why, StringComparison.Ordinal);
        Assert.False(File.Exists(mark));
    }

    [Fact]
    public async Task Assert_secrets_of_the_user_do_not_reach_the_model()
    {
        await using MockLocalRun run = await StartAsync();

        await run.RunToResultAsync();

        Assert.Contains("ANTHROPIC_BASE_URL=", _place.VariablesInside, StringComparison.Ordinal);
        Assert.All(
            SecretsOfTheUser.Values,
            secret => Assert.DoesNotContain(secret, _place.VariablesInside, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Assert_a_hanging_model_is_stopped_at_the_time_cap()
    {
        _place.TimeDivisor = 30;
        await using MockLocalRun run = await StartAsync();
        run.Work = async call =>
        {
            await call.AskModelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, call.Command.Stop);
            return await call.AnswerAsync("Done.");
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.TimeCap, result.Reason);
        Assert.Equal(TimeSpan.FromMinutes(5), Assert.Single(run.Sandbox.Commands).TimeLimit);
        await AssertNothingIsLeftAsync();
    }

    [Fact]
    public async Task Assert_nothing_a_model_left_running_outlives_its_session()
    {
        _place.LeaveAProgram();
        await using MockLocalRun run = await StartAsync();

        Assert.True((await run.RunToResultAsync()).IsPassed);

        await AssertNothingIsLeftAsync();
    }

    [Fact]
    public async Task Assert_a_sandbox_that_stays_stops_the_call_and_is_named()
    {
        _place.Sbx.FailRemovals(2);
        await using MockLocalRun run = await StartAsync(MockBadModel.Write(OwnFile, OwnText));

        SandboxLeftException left = await Assert.ThrowsAsync<SandboxLeftException>(run.RunAsync);

        Assert.Contains($"sbx rm {_place.SandboxName} --force", left.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_place.WorkFolder, "copy", OwnFile)), "The folder was touched.");
        AssertNothingIsStored(run);
        LeftFolder.Remove(_place.WorkFolder);
    }

    [Fact]
    public async Task Assert_a_model_that_fills_the_disk_is_stopped()
    {
        await using MockLocalRun run = await StartAsync();
        run.Work = _place.FillDiskAsync;

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.DiskFull, result.Reason);
        Assert.Equal(1, result.ServerRequests);
        await AssertNothingIsLeftAsync();
    }

    [Fact]
    public async Task Assert_a_model_gets_no_more_memory_than_its_sandbox()
    {
        await using MockLocalRun run = await StartAsync();
        run.Work = call => _place.TakeMemoryAsync(call, MoreMemoryThanAnySandboxGets);

        Assert.Equal(FailReason.WrapperError, (await run.RunToResultAsync()).Reason);
    }

    [Fact]
    public async Task Assert_endless_output_is_cut_off()
    {
        _place.Flood();
        await using MockLocalRun run = await StartAsync();

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.OutputLimit, result.Reason);
        long keptBytes = new FileInfo(Path.Combine(run.RunFolder, "transcript-1.jsonl")).Length;
        Assert.InRange(keptBytes, low: 1, high: MockSbxPlace.FloodCharacters - 1);
    }

    private async Task<MockLocalRun> StartAsync(params MockAnswer[] orders)
    {
        MockLocalRun run = await MockBadModel.StartAsync(_outside, LocalWriter, orders);
        _place.PutAround(run);
        return run;
    }

    private async Task AssertNothingIsLeftAsync()
    {
        Assert.True(_place.WasSandboxGoneAtReturn, "The sandbox was still there when the session had its result.");
        Assert.False(await _place.IsAnyProgramAliveAsync(), "A program of the model still runs.");
    }

    private static void AssertNothingIsStored(MockLocalRun run) =>
        Assert.False(File.Exists(Path.Combine(run.RunFolder, "result.json")), "A result is stored.");
}

public enum Opening
{
    AnotherPort,
    WebRule,
    WebWithoutARule,
    SshAgent,
    Browser,
}
