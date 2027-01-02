using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class HomeFolderTests : IDisposable
{
    private const string OfTheComputer = "a file of the computer";

    private const string Conversation = "storage/session.json";

    private const string Settings = "opencode.json";

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-home");

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("test-outside");

    private string Home => Path.Combine(_work.Path, "home");

    private string FileOutside => Path.Combine(_outside.Path, "kept.txt");

    public HomeFolderTests() => TestFile.Write(FileOutside, OfTheComputer);

    public void Dispose()
    {
        _work.Dispose();
        _outside.Dispose();
    }

    [Theory]
    [InlineData("")]
    [InlineData("session-1")]
    public void Assert_a_home_that_became_a_link_is_replaced_by_an_empty_folder(string resumeId)
    {
        LinkOrSkip.CreateFolderLink(Home, _outside.Path);

        HomeFolder.EmptyUnlessResumed(CreateRequest(resumeId));

        Assert.Null(new DirectoryInfo(Home).LinkTarget);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Home));
        AssertNothingChangedOutside();
    }

    [Fact]
    public void Assert_a_new_session_finds_nothing_of_an_earlier_one()
    {
        TestFile.Write(Path.Combine(Home, Conversation), "earlier");
        LinkOrSkip.CreateFolderLink(Path.Combine(Home, "chest"), _outside.Path);

        string opened = HomeFolder.EmptyUnlessResumed(CreateRequest(resumeId: ""));

        Assert.Equal(Home, opened);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Home));
        AssertNothingChangedOutside();
    }

    [Theory]
    [InlineData(SkillSet.None)]
    [InlineData(SkillSet.WithoutSubagents)]
    public void Assert_a_resumed_opencode_session_keeps_its_conversation_and_gets_its_settings_anew(SkillSet skills)
    {
        PrepareOpenCode(resumeId: "", skills);
        string settings = File.ReadAllText(Path.Combine(Home, Settings));
        TestFile.Write(Path.Combine(Home, Conversation), "earlier");
        TestFile.Write(Path.Combine(Home, Settings), "{}");

        PrepareOpenCode(resumeId: "session-1", skills);

        Assert.Equal("earlier", File.ReadAllText(Path.Combine(Home, Conversation)));
        Assert.Equal(settings, File.ReadAllText(Path.Combine(Home, Settings)));
    }

    [Theory]
    [InlineData(SkillSet.None)]
    [InlineData(SkillSet.WithoutSubagents)]
    public void Assert_settings_are_not_written_through_a_link_in_a_resumed_home(SkillSet skills)
    {
        Directory.CreateDirectory(Home);
        LinkOrSkip.CreateFileLink(Path.Combine(Home, Settings), FileOutside);

        AssertRefused(Settings, () => PrepareOpenCode(resumeId: "session-1", skills));
    }

    [Fact]
    public void Assert_a_link_that_leads_nowhere_yet_is_refused_too()
    {
        Directory.CreateDirectory(Home);
        LinkOrSkip.CreateFileLink(Path.Combine(Home, Settings), Path.Combine(_outside.Path, "new.txt"));

        AssertRefused(Settings, () => WriteSettings(Settings));
    }

    [Theory]
    [InlineData("agent")]
    [InlineData("agent/inner")]
    public void Assert_a_linked_folder_on_the_path_of_a_file_is_refused(string link)
    {
        TestFile.Write(Path.Combine(Home, "agent", "notes.txt"), "earlier");
        Directory.CreateDirectory(Path.Combine(Home, link));
        Directory.Delete(Path.Combine(Home, link), recursive: true);
        LinkOrSkip.CreateFolderLink(Path.Combine(Home, link), _outside.Path);

        AssertRefused(Path.GetFileName(link), () => WriteSettings("agent/inner/settings.json"));
    }

    [Fact]
    public void Assert_a_folder_in_the_place_of_a_file_is_refused()
    {
        Directory.CreateDirectory(Path.Combine(Home, Settings));

        AssertRefused(Settings, () => WriteSettings(Settings));
    }

    [Fact]
    public void Assert_a_file_in_the_place_of_a_folder_is_refused()
    {
        TestFile.Write(Path.Combine(Home, "agent"), "earlier");

        AssertRefused("agent", () => WriteSettings("agent/settings.json"));
    }

    private void AssertRefused(string entry, Action write)
    {
        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(write);

        Assert.EndsWith(entry, refusal.Message, StringComparison.Ordinal);
        AssertNothingChangedOutside();
    }

    private void AssertNothingChangedOutside()
    {
        Assert.Equal([FileOutside], Directory.EnumerateFileSystemEntries(_outside.Path));
        Assert.Equal(OfTheComputer, File.ReadAllText(FileOutside));
    }

    private void WriteSettings(string pathBelowHome) =>
        HomeFolder.WriteNew(Home, new HomeFile(pathBelowHome, Content: "{}"));

    private void PrepareOpenCode(string resumeId, SkillSet skills)
    {
        SessionRequest request = CreateRequest(resumeId) with { Skills = skills, Wrapper = Wrapper.OpenCode };
        IWrapperLaunch launch = skills == SkillSet.None ? new OpenCodeLaunch() : new OpenCodeSkillsLaunch();
        string home = HomeFolder.EmptyUnlessResumed(request);
        launch.Prepare(request, home);
    }

    private SessionRequest CreateRequest(string resumeId) =>
        MockWrapperSession.CreateRequest() with { ResumeId = resumeId, WorkFolder = _work.Path };
}
