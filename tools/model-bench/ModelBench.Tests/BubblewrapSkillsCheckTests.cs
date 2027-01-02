using ModelBench.Bubblewrap;
using ModelBench.Copies;

namespace ModelBench.Tests;

public sealed class BubblewrapSkillsCheckTests : IAsyncLifetime
{
    private const int FilterWord = 3;

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture(CopyKind.WithSkills);

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("copy/.claude")]
    [InlineData("copy/.githooks")]
    [InlineData("copy/tools")]
    [InlineData("copy/.git/hooks")]
    [InlineData("copy/.git/commondir")]
    [InlineData("origin.git/config")]
    [InlineData("origin.git/hooks")]
    [InlineData("origin.git/commondir")]
    public async Task Assert_the_check_before_a_session_covers_the_skills_folders(string path)
    {
        string opened = Path.Combine(_fixture.Workspace.WorkFolder, path);

        string found = await FindOpeningAsync(_fixture.InsertBeforeRemounts("--bind", opened, opened));

        Assert.Equal($"Bubblewrap is not closed: {opened} can be written", found);
    }

    [Theory]
    [InlineData("copy/.git")]
    [InlineData("origin.git")]
    [InlineData("tmp")]
    public async Task Assert_the_check_before_a_session_finds_a_folder_that_cannot_be_written(string path)
    {
        string closed = Path.Combine(_fixture.Workspace.WorkFolder, path);

        string found = await FindOpeningAsync(_fixture.InsertBeforeRemounts("--ro-bind", closed, closed));

        Assert.Contains($"{closed} cannot be written", found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_check_before_a_session_finds_that_the_git_folder_is_not_the_sessions_own()
    {
        string outside = Path.Combine(_fixture.Copy, ".git");

        string found = await FindOpeningAsync(_fixture.InsertBeforeRemounts("--bind", outside, outside));

        Assert.Contains($"{outside} is not the session's own", found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_check_before_a_session_finds_that_links_can_be_made()
    {
        string[] words = [.. _fixture.Words];
        words[FilterWord] = SystemCallFilter.FormatForPrintf(SymbolicLinks.Allowed);

        string found = await FindOpeningAsync(words);

        Assert.Equal("Bubblewrap is not closed: a symbolic link can be made", found);
        Assert.Empty(Directory.GetFileSystemEntries(_fixture.Workspace.TempFolder));
    }

    [Fact]
    public async Task Assert_the_words_with_skills_have_no_opening() =>
        Assert.Equal("", await FindOpeningAsync(_fixture.Words));

    private Task<string> FindOpeningAsync(IReadOnlyList<string> words) =>
        _fixture.CreateCheck().FindOpeningAsync(words, _fixture.Folders);
}
