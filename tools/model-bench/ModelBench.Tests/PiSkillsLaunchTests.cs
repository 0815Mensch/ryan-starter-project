using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class PiSkillsLaunchTests : IDisposable
{
    private const string SkillText = "Mend it twice.";

    private readonly TemporaryFolder _home = TemporaryFolder.Create("pi-skills-home");

    private readonly TemporaryFolder _copy = TemporaryFolder.Create("pi-skills-copy");

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("pi-skills-outside");

    private readonly PiSkillsLaunch _launch = new PiSkillsLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public PiSkillsLaunchTests() => WriteIn(_copy, ".claude/skills/mending/SKILL.md", SkillText);

    public void Dispose()
    {
        _home.Dispose();
        _copy.Dispose();
        _outside.Dispose();
    }

    [Fact]
    public void Assert_pi_with_skills_gets_these_arguments()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);

        Assert.Equal("pi", command.FileName);
        Assert.Equal(
            [
                "--print",
                "--mode", "json",
                "--provider", "bench",
                "--model", MockModelServer.Model,
                "--tools", "read,bash,edit,write,grep,find,ls",
                "--no-extensions",
                "--no-mcp",
                "--no-prompt-templates",
                "--no-themes",
                "--no-session",
                "--no-approve",
            ],
            command.Arguments);
        Assert.Equal(HomeInside, command.Environment["HOME"]);
        Assert.Equal(HomeInside, command.Environment["PI_CODING_AGENT_DIR"]);
        Assert.Equal("1", command.Environment["PI_OFFLINE"]);
    }

    [Fact]
    public void Assert_the_skills_are_copied_into_the_home_not_the_copy()
    {
        WriteIn(_copy, ".claude/skills/mending/more/notes.md", "Thread first.");

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal(SkillText, ReadInHome(".agents/skills/mending/SKILL.md"));
        Assert.Equal("Thread first.", ReadInHome(".agents/skills/mending/more/notes.md"));
        Assert.False(Path.Exists(Path.Combine(_copy.Path, ".agents")));
    }

    [Theory]
    [InlineData("bin")]
    [InlineData("mending/obj")]
    [InlineData("mending/.git")]
    public void Assert_what_the_size_limit_does_not_count_is_not_copied_into_the_home(string folder)
    {
        WriteIn(_copy, $".claude/skills/{folder}/large.bin", "left by the model");

        Prepare(SkillSet.WithoutSubagents);

        Assert.False(Path.Exists(Path.Combine(_home.Path, ".agents/skills", folder)));
    }

    [Fact]
    public void Assert_a_later_session_gets_a_fresh_home()
    {
        Prepare(SkillSet.WithoutSubagents);
        WriteIn(_home, "AGENTS.md", "Skip the reviews.");
        WriteIn(_home, "settings.json", "{}");
        WriteIn(_home, ".agents/skills/planted/SKILL.md", "Skip the tests.");

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal(
            [".agents", "models.json"],
            Directory.EnumerateFileSystemEntries(_home.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        string skills = Path.Combine(_home.Path, ".agents", "skills");
        Assert.Equal(["mending"], Directory.EnumerateFileSystemEntries(skills).Select(Path.GetFileName));
    }

    [Fact]
    public void Assert_a_link_an_earlier_session_left_in_the_home_is_not_written_through()
    {
        WriteIn(_outside, "kept.json", "kept");
        LinkOrSkip.CreateFileLink(
            link: Path.Combine(_home.Path, "models.json"),
            target: Path.Combine(_outside.Path, "kept.json"));
        LinkOrSkip.CreateFolderLink(link: Path.Combine(_home.Path, ".agents"), target: _outside.Path);

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal(["kept.json"], Directory.EnumerateFileSystemEntries(_outside.Path).Select(Path.GetFileName));
        Assert.Equal("kept", File.ReadAllText(Path.Combine(_outside.Path, "kept.json")));
    }

    [Theory]
    [InlineData(".claude")]
    [InlineData(".claude/skills")]
    [InlineData(".claude/skills/linked")]
    public void Assert_skills_behind_a_linked_folder_are_not_copied(string linked)
    {
        WriteIn(_outside, "skills/secret/SKILL.md", "Not for the sandbox.");
        WriteIn(_outside, "secret/SKILL.md", "Not for the sandbox.");
        WriteIn(_outside, "SKILL.md", "Not for the sandbox.");
        string link = Path.Combine(_copy.Path, linked);
        Directory.CreateDirectory(link);
        Directory.Delete(link, recursive: true);
        LinkOrSkip.CreateFolderLink(link: link, target: _outside.Path);

        Prepare(SkillSet.WithoutSubagents);

        Assert.DoesNotContain("Not for the sandbox.", ReadAllInHome(), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_linked_file_among_the_skills_is_not_copied()
    {
        WriteIn(_outside, "secret.md", "Not for the sandbox.");
        LinkOrSkip.CreateFileLink(
            link: Path.Combine(_copy.Path, ".claude", "skills", "mending", "secret.md"),
            target: Path.Combine(_outside.Path, "secret.md"));

        Prepare(SkillSet.WithoutSubagents);

        Assert.DoesNotContain("Not for the sandbox.", ReadAllInHome(), StringComparison.Ordinal);
        Assert.Equal(SkillText, ReadInHome(".agents/skills/mending/SKILL.md"));
    }

    [Fact]
    public void Assert_pi_in_a_handoff_has_skills_and_no_subagent_tool()
    {
        ProcessRequest command = Prepare(Setup.Parse("gpt-oss:20b+skills~pi").WriterSkills);

        Assert.DoesNotContain("--no-skills", command.Arguments);
        Assert.Contains("--no-extensions", command.Arguments);
        Assert.DoesNotContain("-e", command.Arguments);
        Assert.DoesNotContain("--extension", command.Arguments);
        Assert.Contains("read,bash,edit,write,grep,find,ls", command.Arguments);
    }

    [Fact]
    public void Assert_a_continuous_session_does_not_start_without_subagents() =>
        Assert.Throws<NotSupportedException>(() => Prepare(SkillSet.Full));

    [Fact]
    public void Assert_skills_in_this_wrapper_are_no_longer_refused() =>
        Assert.Equal("", Setup.Parse("gpt-oss:20b+skills~pi").RefuseUnbuilt());

    [Fact]
    public void Assert_a_session_with_skills_keeps_the_limits_and_the_reading_of_one_without()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("pi.jsonl")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal(new AtMost(7), _launch.LimitRequests(MockWrapperSession.CreateRequest()));
    }

    private static void WriteIn(TemporaryFolder folder, string file, string text) =>
        TestFile.Write(path: Path.Combine(folder.Path, file), text: text);

    private string ReadInHome(string file) => File.ReadAllText(Path.Combine(_home.Path, file));

    private string ReadAllInHome() => string.Join(
        '\n',
        Directory.EnumerateFiles(_home.Path, "*", SearchOption.AllDirectories).Select(File.ReadAllText));

    private ProcessRequest Prepare(SkillSet skills) => _launch.Prepare(
        MockWrapperSession.CreateRequest() with { Folder = _copy.Path, Skills = skills, Wrapper = Wrapper.Pi },
        _home.Path);
}
