using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class SetupTests
{
    [Fact]
    public void Assert_a_full_setup_is_read()
    {
        Setup setup = Setup.Parse("haiku@low/opus@high+skills");

        Assert.Equal(new ModelChoice("haiku", "low"), setup.Writer);
        Assert.Equal(new WithReviewer(new ModelChoice("opus", "high")), setup.Reviewer);
        Assert.True(setup.UsesSkills);
    }

    [Fact]
    public void Assert_a_writer_alone_has_no_reviewer_and_no_skills()
    {
        Setup setup = Setup.Parse("sonnet@medium");

        Assert.Equal(new NoReviewer(), setup.Reviewer);
        Assert.False(setup.UsesSkills);
    }

    [Fact]
    public void Assert_a_missing_level_is_low_for_claude_and_nothink_for_local()
    {
        ModelChoice claude = Setup.Parse("fable").Writer;
        ModelChoice exactClaude = Setup.Parse("claude-haiku-5-5").Writer;
        ModelChoice local = Setup.Parse("qwen3.5:9b").Writer;

        Assert.Equal("low", claude.Level);
        Assert.False(claude.IsLocal);
        Assert.Equal("low", exactClaude.Level);
        Assert.False(exactClaude.IsLocal);
        Assert.Equal("nothink", local.Level);
        Assert.True(local.IsLocal);
    }

    [Theory]
    [InlineData("haiku@think")]
    [InlineData("haiku@huge")]
    [InlineData("haiku@")]
    [InlineData("qwen3.5:9b@high")]
    [InlineData("")]
    [InlineData("haiku//opus")]
    [InlineData("haiku/")]
    [InlineData("haiku+tools")]
    [InlineData("haiku/opus/fable")]
    [InlineData("--model")]
    [InlineData("haiku\n")]
    public void Assert_a_wrong_setup_is_refused(string text)
    {
        FormatException refusal = Assert.Throws<FormatException>(() => Setup.Parse(text));

        Assert.Contains($"\"{text}\"", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_same_model_keeps_two_levels()
    {
        Setup setup = Setup.Parse("opus@low/opus@high");

        Assert.Equal("low", setup.Writer.Level);
        Assert.Equal(new WithReviewer(new ModelChoice("opus", "high")), setup.Reviewer);
    }

    [Fact]
    public void Assert_the_folder_name_is_safe_for_windows()
    {
        string name = Setup.Parse("qwen3.5:9b@think/opus@high+skills").FolderName;

        Assert.Equal(-1, name.IndexOfAny([':', '/', '\\', '<', '>', '"', '|', '?', '*']));
    }

    [Fact]
    public void Assert_every_setup_has_its_own_folder_name()
    {
        string[] setups =
        [
            "opus@low",
            "opus@high",
            "opus@low/opus@low",
            "opus@low/opus@high",
            "opus@low+skills",
            "opus@low+skills-continuous",
        ];

        Assert.Equal(setups.Length, setups.Select(text => Setup.Parse(text).FolderName).Distinct().Count());
        Assert.Equal(Setup.Parse("opus").FolderName, Setup.Parse("opus@low").FolderName);
    }

    [Theory]
    [InlineData("haiku+skills")]
    [InlineData("gpt-oss:20b+skills")]
    [InlineData("gpt-oss:20b+skills~claude")]
    public void Assert_skills_run_with_every_model_in_claude_code(string setup) =>
        Assert.Empty(Setup.Parse(setup).RefuseUnbuilt());

    [Theory]
    [InlineData("haiku/opus+skills-continuous")]
    [InlineData("haiku/gpt-oss:20b+skills-continuous")]
    [InlineData("gpt-oss:20b/haiku+skills-continuous~claude")]
    public void Assert_a_continuous_worker_with_a_separate_reviewer_is_refused(string setup) =>
        Assert.Contains(
            "a setup with a separate reviewer",
            Setup.Parse(setup).RefuseSecondReviewer(),
            StringComparison.Ordinal);

    [Theory]
    [InlineData("haiku/opus+skills")]
    [InlineData("haiku/gpt-oss:20b+skills")]
    [InlineData("gpt-oss:20b/haiku+skills~claude")]
    public void Assert_a_handoff_takes_a_separate_reviewer(string setup) =>
        Assert.Equal("", Setup.Parse(setup).RefuseUnbuilt() + Setup.Parse(setup).RefuseSecondReviewer());

    [Fact]
    public void Assert_skills_mean_handoff_unless_continuous_is_named()
    {
        Assert.Equal(ReviewMethod.Handoff, Setup.Parse("haiku+skills").Method);
        Assert.Equal(ReviewMethod.Continuous, Setup.Parse("haiku+skills-continuous").Method);
        Assert.Equal(ReviewMethod.WithoutSkills, Setup.Parse("haiku").Method);
    }

    [Fact]
    public void Assert_a_handoff_that_names_its_writer_as_reviewer_is_the_one_without()
    {
        Assert.Equal(Setup.Parse("haiku+skills"), Setup.Parse("haiku@low/haiku+skills"));
        Assert.NotEqual(Setup.Parse("haiku+skills"), Setup.Parse("haiku@low/haiku@high+skills"));
        Assert.NotEqual(Setup.Parse("haiku"), Setup.Parse("haiku/haiku"));
    }

    [Theory]
    [InlineData("haiku+skills", "skills")]
    [InlineData("gpt-oss:20b", "a local model")]
    [InlineData("haiku/gpt-oss:20b", "a local model")]
    public void Assert_a_local_model_or_skills_are_refused_with_bubblewrap(string setup, string refused)
    {
        string refusal = Setup.Parse(setup).RefusePlace(BuildPlace.Bubblewrap);

        Assert.Contains(refused, refusal, StringComparison.Ordinal);
        Assert.Contains("--builds bwrap", refusal, StringComparison.Ordinal);
        Assert.Equal("", Setup.Parse(setup).RefusePlace(BuildPlace.Sandbox));
    }

    [Fact]
    public void Assert_a_claude_reviewer_is_not_refused_with_bubblewrap() =>
        Assert.Equal("", Setup.Parse("haiku/opus").RefusePlace(BuildPlace.Bubblewrap));

    [Theory]
    [InlineData("gpt-oss:20b")]
    [InlineData("haiku/gpt-oss:20b")]
    public void Assert_builds_on_the_computer_are_refused_with_a_local_role(string setup) =>
        Assert.Contains(
            "--builds local: a setup with a local model",
            Setup.Parse(setup).RefusePlace(BuildPlace.Local),
            StringComparison.Ordinal);

    [Theory]
    [InlineData("haiku@low")]
    [InlineData("haiku@low/opus@high")]
    [InlineData("haiku@low+skills")]
    [InlineData("haiku@low+skills-continuous")]
    public void Assert_a_claude_writer_can_run_alone_with_a_reviewer_or_with_skills(string setup) =>
        Assert.Equal("", Setup.Parse(setup).RefuseUnbuilt());
}
