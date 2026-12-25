namespace ModelBench.Tests;

public class ClaudeCommandTests
{
    [Fact]
    public void Assert_without_skills_no_settings_or_skills_are_loaded()
    {
        var arguments = ClaudeCommand.Arguments(new Model("haiku", "low"), hasSkills: false, turnLimit: 7);

        Assert.Equal("", After(arguments, "--setting-sources"));
        Assert.Equal("Bash,Edit,Glob,Grep,Read,Write", After(arguments, "--tools"));
        Assert.Equal("low", After(arguments, "--effort"));
        Assert.Contains("--disable-slash-commands", arguments);
        Assert.Contains("--strict-mcp-config", arguments);
        Assert.Equal("7", After(arguments, "--max-turns"));
    }

    [Fact]
    public void Assert_with_skills_only_the_copy_supplies_them()
    {
        var arguments = ClaudeCommand.Arguments(new Model("gemma4:12b", "think"), hasSkills: true, turnLimit: 7);

        Assert.Equal("project", After(arguments, "--setting-sources"));
        Assert.EndsWith(",Skill", After(arguments, "--tools"), StringComparison.Ordinal);
        Assert.DoesNotContain("--effort", arguments);
        Assert.DoesNotContain("--disable-slash-commands", arguments);
    }

    [Fact]
    public void Assert_the_session_inherits_nothing_of_the_calling_Claude_session()
    {
        var inherited = new Dictionary<string, string>
        {
            ["CLAUDE_CODE_SESSION"] = "mine",
            ["ANTHROPIC_MODEL"] = "mine",
            ["PATH"] = "programs",
        };

        var environment = ClaudeCommand.Environment(new Model("haiku", "low"), inherited, server: null);

        Assert.Equal("programs", environment["PATH"]);
        Assert.Equal("1", environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"]);
        Assert.Equal("1", environment["CLAUDE_CODE_DISABLE_BUNDLED_SKILLS"]);
        Assert.Equal("1", environment["CLAUDE_CODE_DISABLE_CLAUDE_MDS"]);
        Assert.False(environment.ContainsKey("CLAUDE_CODE_SESSION"));
        Assert.False(environment.ContainsKey("ANTHROPIC_MODEL"));
        Assert.False(environment.ContainsKey("ANTHROPIC_BASE_URL"));
    }

    [Fact]
    public void Assert_a_local_model_never_reaches_the_paid_service()
    {
        var server = new UriBuilder("http", "localhost", 5).Uri.ToString();

        var environment = ClaudeCommand.Environment(
            new Model("gemma4:12b", "nothink"),
            new Dictionary<string, string>(),
            new LocalEndpoint(server, "config"));

        Assert.Equal(server, environment["ANTHROPIC_BASE_URL"]);
        Assert.Equal("gemma4:12b", environment["ANTHROPIC_DEFAULT_OPUS_MODEL"]);
        Assert.Equal("gemma4:12b", environment["CLAUDE_CODE_SUBAGENT_MODEL"]);
        Assert.Equal("config", environment["CLAUDE_CONFIG_DIR"]);
    }

    [Fact]
    public void Assert_a_local_model_without_a_server_is_refused()
    {
        var model = new Model("gemma4:12b", "nothink");

        Assert.Throws<InvalidOperationException>(
            () => ClaudeCommand.Environment(model, new Dictionary<string, string>(), server: null));
    }

    private static string After(IReadOnlyList<string> arguments, string name) =>
        arguments[arguments.ToList().IndexOf(name) + 1];
}
