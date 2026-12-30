using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GooseSkillsLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("goose-skills-home");

    private readonly GooseSkillsLaunch _launch = new GooseSkillsLaunch();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_goose_with_skills_gets_these_arguments()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);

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
        Assert.Equal(_home.Path, command.Environment["HOME"]);
        Assert.Equal($"{_home.Path}/goose", command.Environment["GOOSE_PATH_ROOT"]);
    }

    [Fact]
    public void Assert_instruction_files_and_skills_are_on_and_web_and_extras_off()
    {
        ProcessRequest skilled = Prepare(SkillSet.WithoutSubagents);

        ProcessRequest bare = new GooseLaunch().Prepare(
            MockWrapperSession.CreateRequest() with { Wrapper = Wrapper.Goose },
            _home.Path);

        // Goose reads the copy's AGENTS.md and .claude/skills by itself, and --no-profile keeps every extension off.
        Assert.Equal(bare.Environment, skilled.Environment);
        Assert.Equal(bare.Arguments, skilled.Arguments);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
    }

    [Fact]
    public void Assert_goose_in_a_handoff_has_skills_and_no_subagent_tool()
    {
        ProcessRequest command = Prepare(Setup.Parse("gpt-oss:20b+skills~goose").WriterSkills);

        Assert.Contains("--no-profile", command.Arguments);
        Assert.Equal("developer", Assert.Single(ReadBuiltins(command)));
        Assert.DoesNotContain("--with-extension", command.Arguments);
    }

    [Fact]
    public void Assert_a_continuous_session_does_not_start_without_subagents() =>
        Assert.Throws<NotSupportedException>(() => Prepare(SkillSet.Full));

    [Fact]
    public void Assert_skills_in_this_wrapper_are_no_longer_refused() =>
        Assert.Equal("", Setup.Parse("gpt-oss:20b+skills~goose").RefuseUnbuilt());

    [Fact]
    public void Assert_a_session_with_skills_keeps_the_limits_and_the_reading_of_one_without()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("goose.json")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal(new AtMost(7), _launch.LimitRequests(MockWrapperSession.CreateRequest()));
    }

    private static IEnumerable<string> ReadBuiltins(ProcessRequest command) => command.Arguments
        .Index()
        .Where(argument => argument.Item == "--with-builtin")
        .Select(argument => command.Arguments[argument.Index + 1]);

    private ProcessRequest Prepare(SkillSet skills) => _launch.Prepare(
        MockWrapperSession.CreateRequest() with { Skills = skills, Wrapper = Wrapper.Goose },
        _home.Path);
}
