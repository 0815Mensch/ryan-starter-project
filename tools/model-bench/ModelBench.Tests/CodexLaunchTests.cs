using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class CodexLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("codex-home");

    private readonly CodexLaunch _launch = new CodexLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_codex_gets_these_arguments_and_an_empty_home()
    {
        ProcessRequest command = Prepare();

        Assert.Equal("codex", command.FileName);
        Assert.Equal(
            [
                "exec",
                "--json",
                "-m", MockModelServer.Model,
                "-C", MockWrapperSession.CopyFolder,
                "--skip-git-repo-check",
                "--ephemeral",
                "--ignore-rules",
                "--no-subagents",
                "--web-search", "disabled",
                "--dangerously-bypass-approvals-and-sandbox",
                "-",
            ],
            command.Arguments);
        Assert.Equal(HomeInside, command.Environment["HOME"]);
        Assert.Equal(HomeInside, command.Environment["CODEX_HOME"]);
        Assert.Equal("Mend the shelf", command.Input);
        Assert.Equal(["config.toml"], Directory.EnumerateFileSystemEntries(_home.Path).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("model_provider = \"bench\"")]
    [InlineData("[model_providers.bench]")]
    [InlineData("base_url = \"http://host.docker.internal:11500/v1\"")]
    [InlineData("wire_api = \"responses\"")]
    [InlineData("model_context_window = 64000")]
    public void Assert_the_config_names_the_proxy_as_responses_provider(string line) =>
        Assert.Contains(line, ReadConfig());

    [Fact]
    public void Assert_the_config_turns_bundled_skills_off()
    {
        string[] config = ReadConfig();

        Assert.Equal("enabled = false", config[Array.IndexOf(config, "[skills.bundled]") + 1]);
    }

    [Fact]
    public void Assert_the_final_text_is_read()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("codex.jsonl")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal("01a2c3f7-31a7-7562-83a8-e9a836de5c53", result.SessionId);
    }

    [Fact]
    public void Assert_a_failed_turn_is_a_wrapper_error()
    {
        const string failure = """{"type":"turn.failed","error":{"message":"Refused."}}""";
        string output = Fixture.Read("codex.jsonl") + failure;

        Broken broken = Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);

        Assert.Contains("Refused.", broken.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_notice_of_a_new_try_is_no_error()
    {
        const string notice = """{"type":"error","message":"Reconnecting... 1/5"}""";
        string output = $"{notice}\n{Fixture.Read("codex.jsonl")}";

        Assert.IsType<Completed>(_launch.Read(MockWrapperSession.End(output)).Outcome);
    }

    [Fact]
    public void Assert_output_without_a_completed_turn_is_a_wrapper_error() =>
        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End("")).Outcome);

    [Fact]
    public void Assert_a_turn_cut_off_before_its_end_is_a_wrapper_error()
    {
        string output = CutOff.Without("codex.jsonl", "\"turn.completed\"");

        Assert.IsType<Broken>(_launch.Read(MockWrapperSession.End(output)).Outcome);
    }

    private ProcessRequest Prepare() => _launch.Prepare(MockWrapperSession.CreateRequest(), _home.Path);

    private string[] ReadConfig()
    {
        Prepare();
        return File.ReadAllLines(Path.Combine(_home.Path, "config.toml"));
    }
}
