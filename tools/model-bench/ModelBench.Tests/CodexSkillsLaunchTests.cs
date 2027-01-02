using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class CodexSkillsLaunchTests : IDisposable
{
    private static readonly string Skill = Path.Combine("tidying", "SKILL.md");

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("codex-skills");

    private readonly CodexSkillsLaunch _launch = new CodexSkillsLaunch();

    private string Copy => Path.Combine(_folder.Path, "copy");

    private string Home => Path.Combine(_folder.Path, "home");

    private string HomeInside => DockerSandbox.LocateInside(Home);

    private string SkillsOfTheCopy => Path.Combine(Copy, ".claude", "skills");

    private string SkillsOfTheHome => Path.Combine(Home, ".agents", "skills");

    public CodexSkillsLaunchTests()
    {
        TestFile.Write(Path.Combine(SkillsOfTheCopy, Skill), "Tidy the shed.");
        Directory.CreateDirectory(Home);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Assert_codex_with_skills_gets_these_arguments()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);

        Assert.Equal("codex", command.FileName);
        Assert.Equal(
            [
                "exec",
                "--json",
                "-m", MockModelServer.Model,
                "-C", DockerSandbox.LocateInside(Copy),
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
    }

    [Fact]
    public void Assert_instruction_files_are_on_and_bundled_skills_and_mcp_off()
    {
        Prepare(SkillSet.WithoutSubagents);

        string[] config = File.ReadAllLines(Path.Combine(Home, "config.toml"));

        Assert.Equal("enabled = false", config[Array.IndexOf(config, "[skills.bundled]") + 1]);
        Assert.DoesNotContain(config, line => line.StartsWith("project_doc", StringComparison.Ordinal));
        Assert.DoesNotContain(config, line => line.StartsWith("[mcp_servers", StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_the_skills_are_copied_into_the_home_not_the_copy()
    {
        TestFile.Write(Path.Combine(SkillsOfTheCopy, "tidying", "shelves", ".order"), "Top first.");

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal("Tidy the shed.", File.ReadAllText(Path.Combine(SkillsOfTheHome, Skill)));
        Assert.Equal("Top first.", File.ReadAllText(Path.Combine(SkillsOfTheHome, "tidying", "shelves", ".order")));
        Assert.False(Directory.Exists(Path.Combine(Copy, ".agents")));
    }

    [Fact]
    public void Assert_a_link_among_the_skills_is_not_followed()
    {
        string outside = Path.Combine(_folder.Path, "outside");
        TestFile.Write(Path.Combine(outside, "key.txt"), "secret");
        string link = Path.Combine(SkillsOfTheCopy, "tidying", "key.txt");
        LinkOrSkip.CreateFileLink(link, Path.Combine(outside, "key.txt"));
        LinkOrSkip.CreateFolderLink(Path.Combine(SkillsOfTheCopy, "chest"), outside);

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal(
            [Path.Combine(SkillsOfTheHome, Skill)],
            Directory.EnumerateFiles(SkillsOfTheHome, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData(".claude")]
    [InlineData(".claude/skills")]
    public void Assert_skills_behind_a_linked_folder_are_not_copied(string linked)
    {
        string path = Path.Combine(Copy, linked);
        string moved = Path.Combine(_folder.Path, "moved");
        Directory.Move(path, moved);
        LinkOrSkip.CreateFolderLink(path, moved);

        Prepare(SkillSet.WithoutSubagents);

        Assert.False(Directory.Exists(SkillsOfTheHome));
    }

    [Fact]
    public void Assert_nothing_of_an_earlier_session_stays_in_the_home_or_leads_out_of_it()
    {
        string outside = Path.Combine(_folder.Path, "outside");
        TestFile.Write(Path.Combine(outside, "config.toml"), "mine");
        TestFile.Write(Path.Combine(Home, "memories.sqlite"), "earlier");
        File.SetAttributes(Path.Combine(Home, "memories.sqlite"), FileAttributes.ReadOnly);
        LinkOrSkip.CreateFileLink(Path.Combine(Home, "config.toml"), Path.Combine(outside, "config.toml"));
        LinkOrSkip.CreateFolderLink(Path.Combine(Home, ".agents"), outside);

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal("mine", File.ReadAllText(Path.Combine(outside, "config.toml")));
        Assert.Equal(["config.toml"], Directory.EnumerateFileSystemEntries(outside).Select(Path.GetFileName));
        Assert.False(File.Exists(Path.Combine(Home, "memories.sqlite")));
        Assert.True(File.Exists(Path.Combine(SkillsOfTheHome, Skill)));
    }

    [Fact]
    public void Assert_codex_in_a_handoff_has_skills_and_no_subagent_tool()
    {
        ProcessRequest command = Prepare(Setup.Parse("gpt-oss:20b+skills~codex").WriterSkills);

        Assert.Contains("--no-subagents", command.Arguments);
        Assert.True(File.Exists(Path.Combine(SkillsOfTheHome, Skill)));
    }

    [Fact]
    public void Assert_a_continuous_session_does_not_start_without_subagents() =>
        Assert.Throws<NotSupportedException>(() => Prepare(SkillSet.Full));

    [Fact]
    public void Assert_skills_in_this_wrapper_are_no_longer_refused() =>
        Assert.Equal("", Setup.Parse("gpt-oss:20b+skills~codex").RefuseUnbuilt());

    [Fact]
    public void Assert_a_session_with_skills_keeps_the_limits_and_the_reading_of_one_without()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("codex.jsonl")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal(new AtMost(7), _launch.LimitRequests(MockWrapperSession.CreateRequest()));
    }

    private ProcessRequest Prepare(SkillSet skills) => _launch.Prepare(
        MockWrapperSession.CreateRequest() with { Folder = Copy, Skills = skills, Wrapper = Wrapper.Codex },
        Home);
}
