using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class QwenSkillsLaunchTests : IDisposable
{
    private const string ExcludedTools =
        "agent,web_fetch,cron_create,cron_delete,cron_list,enter_worktree,exit_worktree,loop_wakeup," +
        "manage_memory,search_memory,read_mcp_resource,send_message,list_agents,task_stop,record_artifact," +
        "report_findings";

    private const string SkillFile = "writing-code-well/SKILL.md";

    private readonly TemporaryFolder _copy = TemporaryFolder.Create("qwen-skills-copy");

    private readonly TemporaryFolder _home = TemporaryFolder.Create("qwen-skills-home");

    private readonly QwenSkillsLaunch _launch = new QwenSkillsLaunch();

    private string HomeInside => DockerSandbox.LocateInside(_home.Path);

    public QwenSkillsLaunchTests() =>
        TestFile.Write(Path.Combine(_copy.Path, ".claude/skills", SkillFile), "Write it well.");

    private string HomeSkills => Path.Combine(_home.Path, ".agents", "skills");

    public void Dispose()
    {
        _copy.Dispose();
        _home.Dispose();
    }

    [Fact]
    public void Assert_qwen_with_skills_gets_these_arguments()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);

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
        Assert.Equal(_copy.Path, command.Folder);
    }

    [Fact]
    public void Assert_instruction_files_and_skills_are_on_and_web_mcp_and_memory_off()
    {
        ProcessRequest command = Prepare(SkillSet.WithoutSubagents);
        JsonElement settings = ReadSettings();

        string excluded = command.Arguments[^1];
        Assert.DoesNotContain("skill", excluded.Split(','));
        Assert.Contains("web_fetch", excluded.Split(','));
        Assert.DoesNotContain("--bare", command.Arguments);
        Assert.DoesNotContain("--safe-mode", command.Arguments);
        Assert.False(settings.TryGetProperty("context", out _));
        Assert.Equal(
            ["*", "channel_loop"],
            settings.GetProperty("mcp").GetProperty("excluded").EnumerateArray().Select(name => name.GetString()));
        JsonElement memory = settings.GetProperty("memory");
        Assert.False(memory.GetProperty("enableManagedAutoMemory").GetBoolean());
        Assert.False(memory.GetProperty("enableManagedAutoDream").GetBoolean());
        Assert.False(memory.GetProperty("enableAutoSkill").GetBoolean());
    }

    [Fact]
    public void Assert_the_skills_that_come_with_qwen_are_off()
    {
        Prepare(SkillSet.WithoutSubagents);

        JsonElement levels = ReadSettings().GetProperty("skills").GetProperty("disabledLevels");

        Assert.Equal(["bundled"], levels.EnumerateArray().Select(level => level.GetString()));
    }

    [Fact]
    public void Assert_the_skills_are_copied_into_the_home_not_the_copy()
    {
        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal("Write it well.", File.ReadAllText(Path.Combine(HomeSkills, SkillFile)));
        Assert.False(Directory.Exists(Path.Combine(_copy.Path, ".agents")));
    }

    [Fact]
    public void Assert_nothing_an_earlier_session_left_in_the_home_stays()
    {
        TestFile.Write(Path.Combine(_home.Path, ".agents/skills/planted/SKILL.md"), "Planted.");
        TestFile.Write(Path.Combine(_home.Path, ".qwen/QWEN.md"), "Remember this.");

        Prepare(SkillSet.WithoutSubagents);

        Assert.False(Directory.Exists(Path.Combine(HomeSkills, "planted")));
        Assert.False(File.Exists(Path.Combine(_home.Path, ".qwen", "QWEN.md")));
    }

    [Fact]
    public void Assert_a_home_replaced_by_a_link_is_not_written_through()
    {
        using TemporaryFolder outside = TemporaryFolder.Create("qwen-skills-outside");
        TestFile.Write(Path.Combine(outside.Path, "kept.txt"), "kept");
        Directory.Delete(_home.Path);
        LinkOrSkip.CreateFolderLink(_home.Path, outside.Path);

        Prepare(SkillSet.WithoutSubagents);

        Assert.Equal(
            [Path.Combine(outside.Path, "kept.txt")],
            Directory.EnumerateFileSystemEntries(outside.Path));
        Assert.Null(new DirectoryInfo(_home.Path).LinkTarget);
    }

    [Theory]
    [InlineData(".claude")]
    [InlineData(".claude/skills")]
    [InlineData(".claude/skills/linked")]
    public void Assert_a_linked_folder_in_the_copy_is_not_followed(string link)
    {
        using TemporaryFolder outside = TemporaryFolder.Create("qwen-skills-outside");
        TestFile.Write(Path.Combine(outside.Path, "skills/secret.txt"), "secret");
        TestFile.Write(Path.Combine(outside.Path, "secret.txt"), "secret");
        string path = Path.Combine(_copy.Path, link);
        Directory.CreateDirectory(path);
        Directory.Delete(path, recursive: true);
        LinkOrSkip.CreateFolderLink(path, outside.Path);

        Prepare(SkillSet.WithoutSubagents);

        Assert.DoesNotContain(
            Directory.EnumerateFiles(_home.Path, "*", SearchOption.AllDirectories),
            file => file.EndsWith("secret.txt", StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_a_linked_file_in_the_copys_skills_is_not_copied()
    {
        using TemporaryFolder outside = TemporaryFolder.Create("qwen-skills-outside");
        TestFile.Write(Path.Combine(outside.Path, "secret.txt"), "secret");
        LinkOrSkip.CreateFileLink(
            Path.Combine(_copy.Path, ".claude/skills/secret.txt"),
            Path.Combine(outside.Path, "secret.txt"));

        Prepare(SkillSet.WithoutSubagents);

        Assert.False(File.Exists(Path.Combine(HomeSkills, "secret.txt")));
    }

    [Fact]
    public void Assert_a_copy_whose_skills_a_session_removed_still_starts()
    {
        Directory.Delete(Path.Combine(_copy.Path, ".claude"), recursive: true);

        Prepare(SkillSet.WithoutSubagents);

        Assert.False(Directory.Exists(HomeSkills));
    }

    [Fact]
    public void Assert_qwen_in_a_handoff_has_skills_and_no_subagent_tool()
    {
        ProcessRequest command = Prepare(Setup.Parse("gpt-oss:20b+skills~qwen").WriterSkills);

        string[] excluded = command.Arguments[^1].Split(',');
        Assert.Contains("agent", excluded);
        Assert.DoesNotContain("skill", excluded);
    }

    [Fact]
    public void Assert_a_continuous_session_does_not_start_without_subagents() =>
        Assert.Throws<NotSupportedException>(() => Prepare(SkillSet.Full));

    [Fact]
    public void Assert_skills_in_this_wrapper_are_no_longer_refused() =>
        Assert.Equal("", Setup.Parse("gpt-oss:20b+skills~qwen").RefuseUnbuilt());

    [Fact]
    public void Assert_a_session_with_skills_keeps_the_limits_and_the_reading_of_one_without()
    {
        WrapperResult result = _launch.Read(MockWrapperSession.End(Fixture.Read("qwen.json")));

        Assert.Equal(new Completed("The shelf is mended."), result.Outcome);
        Assert.Equal(new AtMost(7), _launch.LimitRequests(MockWrapperSession.CreateRequest()));
    }

    private ProcessRequest Prepare(SkillSet skills) => _launch.Prepare(
        MockWrapperSession.CreateRequest() with { Folder = _copy.Path, Skills = skills, Wrapper = Wrapper.Qwen },
        _home.Path);

    private JsonElement ReadSettings() =>
        JsonElement.Parse(File.ReadAllText(Path.Combine(_home.Path, ".qwen", "settings.json")));
}
