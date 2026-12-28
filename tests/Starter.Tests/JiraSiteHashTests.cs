namespace Starter.Tests;

public sealed class JiraSiteHashTests
{
    [Fact]
    public void Assert_the_script_carries_the_hash_of_its_site_file()
    {
        string jiraFolder = Path.Combine(Repository.FindRoot(), "tools", "jira");
        string siteText = File.ReadAllText(Path.Combine(jiraFolder, "JiraSite.cs"));
        string hashLine = $"#:property SharedHash={ContentHash.OfText(siteText)}";

        string[] scriptLines = File.ReadAllLines(Path.Combine(jiraFolder, "Jira.cs"));

        Assert.True(scriptLines.Contains(hashLine), $"tools/jira/Jira.cs needs the line: {hashLine}");
    }
}
