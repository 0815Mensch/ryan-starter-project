using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class OpenCodeSkillsLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("opencode-skills-home");

    private readonly OpenCodeSkillsLaunch _launch = new OpenCodeSkillsLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_opencode_with_skills_gets_these_arguments()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);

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
    }

    [Fact]
    public void Assert_instruction_files_and_skills_are_on_and_web_and_extras_off()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);
        JsonElement config = ReadConfig();

        Assert.DoesNotContain("OPENCODE_DISABLE_CLAUDE_CODE", command.Environment.Keys);
        Assert.Equal("1", command.Environment["OPENCODE_DISABLE_DEFAULT_PLUGINS"]);
        Assert.Equal("allow", config.GetProperty("permission").GetProperty("skill").GetProperty("*").ToString());
        JsonElement tools = config.GetProperty("tools");
        Assert.False(tools.TryGetProperty("skill", out _));
        Assert.False(tools.GetProperty("webfetch").GetBoolean());
        Assert.False(tools.GetProperty("websearch").GetBoolean());
        Assert.True(config.GetProperty("provider").TryGetProperty("bench", out _));
    }

    [Fact]
    public void Assert_the_skill_that_comes_with_opencode_is_off()
    {
        Prepare(SkillSet.WithoutSubagents);

        JsonElement skills = ReadConfig().GetProperty("permission").GetProperty("skill");

        Assert.Equal("deny", skills.GetProperty("customize-opencode").ToString());
    }

    [Fact]
    public void Assert_opencode_in_a_handoff_has_skills_and_no_subagent_tool()
    {
        Prepare(Setup.Parse("gpt-oss:20b+skills~opencode").WriterSkills);

        JsonElement config = ReadConfig();

        Assert.False(config.GetProperty("tools").GetProperty("task").GetBoolean());
        Assert.True(config.GetProperty("permission").TryGetProperty("skill", out _));
    }

    [Fact]
    public void Assert_a_continuous_session_does_not_start_without_subagents() =>
        Assert.Throws<NotSupportedException>(() => Prepare(SkillSet.Full));

    [Fact]
    public void Assert_skills_in_this_wrapper_are_no_longer_refused() =>
        Assert.Equal("", Setup.Parse("gpt-oss:20b+skills~opencode").RefuseUnbuilt());

    [Fact]
    public void Assert_a_session_with_skills_keeps_the_limits_and_the_reading_of_one_without()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("opencode.jsonl")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal(
            new AtMost(7) { ErrorsInARow = 5 },
            _launch.LimitRequests(MockWrapperSession.CreateRequest()));
    }

    private ProcessRequest Prepare(SkillSet skills) => _launch.Prepare(
        MockWrapperSession.CreateRequest() with { Skills = skills, Wrapper = Wrapper.OpenCode },
        _home.Path);

    private JsonElement ReadConfig() =>
        JsonElement.Parse(File.ReadAllText(Path.Combine(_home.Path, "opencode.json")));
}
