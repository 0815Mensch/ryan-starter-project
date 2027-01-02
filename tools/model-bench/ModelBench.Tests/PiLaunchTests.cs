using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class PiLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("pi-home");

    private readonly PiLaunch _launch = new PiLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_pi_gets_these_arguments_and_an_empty_home()
    {
        ProcessRequest command = Prepare();

        Assert.Equal("pi", command.FileName);
        Assert.Equal(
            [
                "--print",
                "--mode", "json",
                "--provider", "bench",
                "--model", MockModelServer.Model,
                "--tools", "read,bash,edit,write,grep,find,ls",
                "--no-extensions",
                "--no-skills",
                "--no-context-files",
                "--no-mcp",
                "--no-prompt-templates",
                "--no-themes",
                "--no-session",
            ],
            command.Arguments);
        Assert.Equal(HomeInside, command.Environment["HOME"]);
        Assert.Equal(HomeInside, command.Environment["PI_CODING_AGENT_DIR"]);
        Assert.Equal("1", command.Environment["PI_OFFLINE"]);
        Assert.Equal("Mend the shelf", command.Input);
        Assert.Equal(["models.json"], Directory.EnumerateFileSystemEntries(_home.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void Assert_the_models_file_points_at_the_proxy_with_the_context_size()
    {
        Prepare();

        JsonElement models = JsonElement.Parse(File.ReadAllText(Path.Combine(_home.Path, "models.json")));

        JsonElement provider = models.GetProperty("providers").GetProperty("bench");
        Assert.Equal("http://host.docker.internal:11500", provider.GetProperty("baseUrl").ToString());
        Assert.Equal("anthropic-messages", provider.GetProperty("api").ToString());
        JsonElement model = provider.GetProperty("models")[0];
        Assert.Equal(MockModelServer.Model, model.GetProperty("id").ToString());
        Assert.Equal(MockModelServer.ContextSize, model.GetProperty("contextWindow").GetInt32());
    }

    [Fact]
    public void Assert_the_final_text_is_read()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("pi.jsonl")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal("01a2c3f6-094e-7702-a1a4-406fbcfa32c6", result.SessionId);
    }

    [Theory]
    [InlineData("error")]
    [InlineData("aborted")]
    public void Assert_an_answer_that_stopped_on_an_error_is_a_wrapper_error(string stopReason)
    {
        string failure = $$$"""
            {"type":"message_end","message":{"role":"assistant","stopReason":"{{{stopReason}}}","errorMessage":"No."}}
            """;
        string output = Fixture.Read("pi.jsonl") + failure;

        Broken broken = Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

        Assert.Contains("No.", broken.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_output_without_a_settled_agent_is_a_wrapper_error()
    {
        string output = Fixture.Read("pi.jsonl").Replace("agent_settled", "agent_busy", StringComparison.Ordinal);

        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);
    }

    private ProcessRequest Prepare() => _launch.Prepare(MockWrapperSession.CreateRequest(), _home.Path);
}
