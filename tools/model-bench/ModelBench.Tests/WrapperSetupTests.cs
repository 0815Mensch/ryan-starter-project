using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WrapperSetupTests
{
    [Theory]
    [InlineData("gpt-oss:20b~claude", Wrapper.ClaudeCode)]
    [InlineData("gpt-oss:20b~opencode", Wrapper.OpenCode)]
    [InlineData("gpt-oss:20b~codex", Wrapper.Codex)]
    [InlineData("gpt-oss:20b@think/opus@high+skills~pi", Wrapper.Pi)]
    [InlineData("haiku/gpt-oss:20b~qwen", Wrapper.Qwen)]
    [InlineData("gpt-oss:20b~goose", Wrapper.Goose)]
    public void Assert_a_wrapper_suffix_is_read(string text, Wrapper wrapper) =>
        Assert.Equal(new Named(wrapper), Setup.Parse(text).Wrapper);

    [Fact]
    public void Assert_a_setup_without_a_suffix_names_no_wrapper() =>
        Assert.Equal(new NotNamed(), Setup.Parse("gpt-oss:20b").Wrapper);

    [Theory]
    [InlineData("gpt-oss:20b~aider")]
    [InlineData("gpt-oss:20b~")]
    [InlineData("gpt-oss:20b~Codex")]
    [InlineData("gpt-oss:20b~codex~pi")]
    [InlineData("gpt-oss:20b~codex+skills")]
    public void Assert_a_wrong_wrapper_is_refused(string text) =>
        Assert.Throws<FormatException>(() => Setup.Parse(text));

    [Theory]
    [InlineData("haiku~codex")]
    [InlineData("haiku/opus~claude")]
    public void Assert_a_claude_only_setup_takes_no_wrapper(string text)
    {
        FormatException refusal = Assert.Throws<FormatException>(() => Setup.Parse(text));

        Assert.Contains("only for a local model", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_setup_that_names_no_wrapper_uses_the_winner_of_its_stage()
    {
        Winners winners = new Winners(WithoutSkills: Wrapper.Pi, WithSkills: Wrapper.Goose);

        Assert.Equal(new Named(Wrapper.Pi), Setup.Parse("gpt-oss:20b").Resolve(winners).Wrapper);
        Assert.Equal(new Named(Wrapper.Goose), Setup.Parse("gpt-oss:20b+skills").Resolve(winners).Wrapper);
        Assert.Equal(new Named(Wrapper.Codex), Setup.Parse("gpt-oss:20b~codex").Resolve(winners).Wrapper);
        Assert.Equal(Setup.Parse("haiku/opus"), Setup.Parse("haiku/opus").Resolve(winners));
        Assert.Equal(
            Setup.Parse("gpt-oss:20b~claude"),
            Setup.Parse("gpt-oss:20b").Resolve(Winners.NoneRecorded));
    }

    [Fact]
    public void Assert_two_wrappers_are_two_result_folders()
    {
        string[] names =
        [
            .. new[] { "gpt-oss:20b~claude", "gpt-oss:20b~codex", "gpt-oss:20b~pi" }
                .Select(text => Setup.Parse(text).FolderName),
        ];

        Assert.Equal(["gpt-oss=20b@nothink", "gpt-oss=20b@nothink~codex", "gpt-oss=20b@nothink~pi"], names);
    }

    [Theory]
    [InlineData("gpt-oss:20b~claude")]
    [InlineData("gpt-oss:20b@think/opus@high+skills~pi")]
    [InlineData("haiku@low/sonnet@low")]
    [InlineData("haiku@low+skills-continuous")]
    [InlineData("gpt-oss:20b+skills-continuous~pi")]
    public void Assert_a_folder_name_is_read_back_as_its_setup(string text)
    {
        Setup setup = Setup.Parse(text);

        Assert.Equal(setup, Setup.FromFolderName(setup.FolderName));
    }

    [Theory]
    [InlineData("gpt-oss:20b")]
    [InlineData("gpt-oss:20b/opus@high")]
    [InlineData("haiku/gpt-oss:20b~claude")]
    [InlineData("gpt-oss:20b~opencode")]
    [InlineData("gpt-oss:20b~codex")]
    [InlineData("haiku/gpt-oss:20b~pi")]
    [InlineData("gpt-oss:20b~qwen")]
    [InlineData("gpt-oss:20b~goose")]
    public void Assert_a_local_role_runs_in_every_wrapper(string setup) =>
        Assert.Equal("", Setup.Parse(setup).RefuseUnbuilt());

    [Theory]
    [InlineData("gpt-oss:20b+skills~qwen")]
    [InlineData("haiku/gpt-oss:20b+skills~qwen")]
    public void Assert_skills_with_a_local_role_outside_claude_code_are_refused(string setup) =>
        Assert.Contains(
            "skills in the wrapper qwen",
            Setup.Parse(setup).RefuseUnbuilt(MockSkillsLaunches.WithoutQwen),
            StringComparison.Ordinal);

    [Theory]
    [InlineData("opencode")]
    [InlineData("codex")]
    [InlineData("pi")]
    [InlineData("qwen")]
    [InlineData("goose")]
    public void Assert_a_continuous_worker_is_refused_while_subagents_are_not_built(string wrapper) =>
        Assert.Contains(
            $"a continuous worker in the wrapper {wrapper}",
            Setup.Parse($"gpt-oss:20b+skills-continuous~{wrapper}").RefuseUnbuilt(),
            StringComparison.Ordinal);

    [Theory]
    [InlineData("gpt-oss:20b+skills-continuous~claude")]
    [InlineData("haiku+skills-continuous")]
    public void Assert_a_continuous_worker_in_claude_code_is_not_refused(string setup) =>
        Assert.Equal("", Setup.Parse(setup).RefuseUnbuilt());

    [Fact]
    public void Assert_a_reviewer_for_a_local_writer_outside_claude_code_is_refused()
    {
        const string reason = "whose session cannot be resumed";

        Assert.Contains(reason, Setup.Parse("gpt-oss:20b/opus~pi").RefuseUnbuilt(), StringComparison.Ordinal);
        Assert.DoesNotContain(reason, Setup.Parse("haiku/gpt-oss:20b~pi").RefuseUnbuilt(), StringComparison.Ordinal);
    }
}
