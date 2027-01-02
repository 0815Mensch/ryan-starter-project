using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GooseLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("goose-home");

    private readonly GooseLaunch _launch = new GooseLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_goose_gets_these_arguments_and_an_empty_home()
    {
        ProcessRequest command = Prepare();

        Assert.Equal("goose-binary-linux-x64", command.FileName);
        Assert.Equal(
            [
                "run",
                "-q",
                "-n", "bench",
                "--no-profile",
                "--with-builtin", "developer",
                "--provider", "openai",
                "--model", MockModelServer.Model,
                "--output-format", "json",
                "-i", "-",
            ],
            command.Arguments);
        Assert.Equal(HomeInside, command.Environment["HOME"]);
        Assert.Equal($"{HomeInside}/goose", command.Environment["GOOSE_PATH_ROOT"]);
        Assert.Equal("Mend the shelf", command.Input);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
    }

    [Theory]
    [InlineData("OPENAI_HOST", "http://host.docker.internal:11500")]
    [InlineData("OPENAI_BASE_PATH", "v1/responses")]
    [InlineData("OPENAI_API_KEY", "ollama")]
    [InlineData("GOOSE_CONTEXT_LIMIT", "64000")]
    [InlineData("GOOSE_MODE", "auto")]
    [InlineData("GOOSE_DISABLE_KEYRING", "1")]
    [InlineData("GOOSE_TELEMETRY_ENABLED", "false")]
    [InlineData("GOOSE_DISABLE_SESSION_NAMING", "true")]
    public void Assert_the_environment_names_the_proxy_the_responses_path_and_the_context_size(
        string variable,
        string value) =>
        Assert.Equal(value, Prepare().Environment[variable]);

    [Fact]
    public void Assert_the_final_text_is_read()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("goose.json")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal("bench", result.SessionId);
    }

    [Fact]
    public void Assert_an_error_in_the_last_answer_is_a_wrapper_error()
    {
        const string output = """
            {"messages":[{"role":"assistant","content":[{"type":"error","message":"Refused."}]}],
            "metadata":{"status":"error"}}
            """;

        Broken broken = Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

        Assert.Contains("Refused.", broken.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("""{"messages":[],"metadata":{"status":"completed"}}""")]
    [InlineData("""{"messages":[{"role":"assistant","content":[]}],"metadata":{"status":"error"}}""")]
    public void Assert_output_without_an_answer_is_a_wrapper_error(string output) =>
        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

    private ProcessRequest Prepare() => _launch.Prepare(MockWrapperSession.CreateRequest(), _home.Path);
}
