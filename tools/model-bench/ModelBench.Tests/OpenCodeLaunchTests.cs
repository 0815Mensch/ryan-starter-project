using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class OpenCodeLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("opencode-home");

    private readonly OpenCodeLaunch _launch = new OpenCodeLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_opencode_gets_these_arguments_and_config()
    {
        ProcessRequest command = Prepare();

        Assert.Equal("opencode", command.FileName);
        Assert.Equal(
            [
                "run",
                "--format", "json",
                "--auto",
                "--title", "bench",
                "-m", $"bench/{MockModelServer.Model}",
            ],
            command.Arguments);
        Assert.Equal($"{HomeInside}/opencode.json", command.Environment["OPENCODE_CONFIG"]);
        Assert.Equal(HomeInside, command.Environment["HOME"]);
        Assert.Equal("Mend the shelf", command.Input);
        Assert.Equal(MockWrapperSession.CopyFolder, command.Folder);
    }

    [Theory]
    [InlineData("OPENCODE_DISABLE_AUTOUPDATE")]
    [InlineData("OPENCODE_DISABLE_MODELS_FETCH")]
    [InlineData("OPENCODE_DISABLE_LSP_DOWNLOAD")]
    [InlineData("OPENCODE_DISABLE_DEFAULT_PLUGINS")]
    [InlineData("OPENCODE_DISABLE_CLAUDE_CODE")]
    public void Assert_opencode_fetches_and_loads_nothing_of_its_own(string variable) =>
        Assert.Equal("1", Prepare().Environment[variable]);

    [Fact]
    public void Assert_the_config_uses_the_messages_api_and_the_context_size()
    {
        JsonElement config = ReadConfig();

        JsonElement provider = config.GetProperty("provider").GetProperty("bench");
        Assert.Equal("@ai-sdk/anthropic", provider.GetProperty("npm").ToString());
        Assert.Equal(
            "http://host.docker.internal:11500/v1",
            provider.GetProperty("options").GetProperty("baseURL").ToString());
        JsonElement limit = provider.GetProperty("models").GetProperty(MockModelServer.Model).GetProperty("limit");
        Assert.Equal(MockModelServer.ContextSize, limit.GetProperty("context").GetInt32());
        Assert.Equal(16_384, limit.GetProperty("output").GetInt32());
        Assert.Equal($"bench/{MockModelServer.Model}", config.GetProperty("small_model").ToString());
        Assert.False(config.GetProperty("autoupdate").GetBoolean());
    }

    [Theory]
    [InlineData("webfetch")]
    [InlineData("websearch")]
    [InlineData("task")]
    [InlineData("skill")]
    public void Assert_web_task_and_skill_tools_are_off(string tool) =>
        Assert.False(ReadConfig().GetProperty("tools").GetProperty(tool).GetBoolean());

    [Fact]
    public void Assert_opencode_gets_a_limit_of_server_errors_in_a_row() =>
        Assert.Equal(
            new AtMost(7) { ErrorsInARow = 5 },
            _launch.LimitRequests(MockWrapperSession.CreateRequest()));

    [Fact]
    public void Assert_the_final_text_is_read()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("opencode.jsonl")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal("ses_d3c057a67ffesJgW9B79359Uzv", result.SessionId);
    }

    [Fact]
    public void Assert_an_error_event_is_a_wrapper_error()
    {
        const string error = """{"type":"error","error":{"name":"APIError","data":{"message":"Refused."}}}""";
        string output = Fixture.Read("opencode.jsonl") + error;

        Broken broken = Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

        Assert.Contains("Refused.", broken.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_output_without_an_ended_step_is_a_wrapper_error() =>
        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End("")).Outcome);

    [Fact]
    public void Assert_a_run_cut_off_before_its_last_step_ends_is_a_wrapper_error()
    {
        string output = CutOff.Without("opencode.jsonl", "\"step_finish\"");

        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);
    }

    [Fact]
    public void Assert_a_last_step_that_ends_for_tool_calls_is_a_wrapper_error()
    {
        string output = CutOff.Without("opencode.jsonl", "\"reason\":\"stop\"");

        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);
    }

    private ProcessRequest Prepare() => _launch.Prepare(MockWrapperSession.CreateRequest(), _home.Path);

    private JsonElement ReadConfig()
    {
        Prepare();
        return JsonElement.Parse(File.ReadAllText(Path.Combine(_home.Path, "opencode.json")));
    }
}
