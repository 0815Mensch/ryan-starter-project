using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class QwenLaunchTests : IDisposable
{
    private const string ExcludedTools =
        "agent,skill,web_fetch,cron_create,cron_delete,cron_list,enter_worktree,exit_worktree,loop_wakeup," +
        "manage_memory,search_memory,read_mcp_resource,send_message,list_agents,task_stop,record_artifact," +
        "report_findings";

    private readonly TemporaryFolder _home = TemporaryFolder.Create("qwen-home");

    private readonly QwenLaunch _launch = new QwenLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_qwen_gets_these_arguments_and_an_empty_home()
    {
        ProcessRequest command = Prepare();

        Assert.Equal("qwen", command.FileName);
        Assert.Equal(
            [
                "--auth-type", "openai-responses",
                "--openai-base-url", "http://host.docker.internal:11500/v1",
                "-m", MockModelServer.Model,
                "--approval-mode", "yolo",
                "-o", "json",
                "--exclude-tools", ExcludedTools,
            ],
            command.Arguments);
        Assert.Equal(HomeInside, command.Environment["HOME"]);
        Assert.Equal($"{HomeInside}/.qwen", command.Environment["QWEN_HOME"]);
        Assert.Equal("Mend the shelf", command.Input);
        Assert.Equal(
            [Path.Combine(_home.Path, ".qwen", "settings.json")],
            Directory.EnumerateFiles(_home.Path, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("OPENAI_API_KEY", "ollama")]
    [InlineData("QWEN_CODE_MODELS_DEV", "off")]
    [InlineData("QWEN_USAGE_STATISTICS_ENABLED", "false")]
    [InlineData("QWEN_CODE_SUPPRESS_YOLO_WARNING", "1")]
    public void Assert_qwen_asks_no_service_of_its_own(string variable, string value) =>
        Assert.Equal(value, Prepare().Environment[variable]);

    [Fact]
    public void Assert_the_settings_turn_memory_and_updates_off_and_give_the_context_size()
    {
        Prepare();

        JsonElement settings = JsonElement.Parse(File.ReadAllText(Path.Combine(_home.Path, ".qwen/settings.json")));

        JsonElement memory = settings.GetProperty("memory");
        Assert.False(memory.GetProperty("enableManagedAutoMemory").GetBoolean());
        Assert.False(memory.GetProperty("enableManagedAutoDream").GetBoolean());
        Assert.False(memory.GetProperty("enableAutoSkill").GetBoolean());
        Assert.False(settings.GetProperty("general").GetProperty("enableAutoUpdate").GetBoolean());
        JsonElement config = settings.GetProperty("model").GetProperty("generationConfig");
        Assert.Equal(MockModelServer.ContextSize, config.GetProperty("contextWindowSize").GetInt32());
    }

    [Fact]
    public void Assert_the_final_text_is_read()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("qwen.json")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal("a56abc17-33e3-4447-8158-8b962ba643f7", result.SessionId);
    }

    [Fact]
    public void Assert_a_result_with_an_error_is_a_wrapper_error()
    {
        const string output =
            """[{"type":"result","is_error":true,"session_id":"s","error":{"message":"Refused."}}]""";

        Broken broken = Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

        Assert.Contains("Refused.", broken.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("[{\"type\":\"result\",")]
    public void Assert_output_without_a_result_element_is_a_wrapper_error(string output) =>
        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

    private ProcessRequest Prepare() => _launch.Prepare(MockWrapperSession.CreateRequest(), _home.Path);
}
