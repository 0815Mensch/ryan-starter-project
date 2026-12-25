namespace ModelBench.Tests;

public class SetupTests
{
    [Theory]
    [InlineData("haiku", "low")]
    [InlineData("claude-haiku-5-5", "low")]
    [InlineData("fable", "low")]
    [InlineData("gemma4:12b", "nothink")]
    [InlineData("gemma4:12b@think", "think")]
    [InlineData("sonnet@high", "high")]
    public void Assert_a_missing_level_is_the_lowest(string writer, string level) =>
        Assert.Equal(level, Setup.Parse(writer).Writer.Level);

    [Fact]
    public void Assert_reviewer_and_skills_are_read()
    {
        var setup = Setup.Parse("gemma4:12b,haiku@medium,skills");

        Assert.Equal(new Model("haiku", "medium"), setup.Reviewer);
        Assert.True(setup.HasSkills);
    }

    [Theory]
    [InlineData("")]
    [InlineData("haiku@hgih")]
    [InlineData("haiku,")]
    [InlineData("haiku,sonnet,opus")]
    [InlineData("haiku,skills,sonnet")]
    [InlineData("haiku@think")]
    [InlineData("sonnet@nothink")]
    public void Assert_a_mistyped_setup_is_refused(string text) =>
        Assert.Throws<FormatException>(() => Setup.Parse(text));

    [Fact]
    public void Assert_setups_get_their_own_folder_name_that_Windows_allows()
    {
        var colon = Setup.Parse("gemma4:12b").FolderName;
        var dash = Setup.Parse("gemma4-12b").FolderName;

        Assert.NotEqual(colon, dash);
        Assert.Equal(-1, colon.IndexOfAny([':', '/', '\\', ',', '@']));
    }
}
