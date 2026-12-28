using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class GitVersionTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-work");

    private readonly TemporaryFolder _programs = TemporaryFolder.Create("test-programs");

    public void Dispose()
    {
        _repository.Dispose();
        _work.Dispose();
        _programs.Dispose();
    }

    [Theory]
    [InlineData("git version 2.40.1")]
    [InlineData("git version 2.9.5")]
    [InlineData("git version 1.99.0")]
    [InlineData("git version 2.39.5 (Apple Git-154)")]
    [InlineData("git says hello")]
    [InlineData("git version 2")]
    [InlineData("git version")]
    [InlineData("")]
    public void Assert_an_old_or_unreadable_git_version_is_refused_by_name(string reported)
    {
        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => Git.ThrowIfTooOld(reported));

        Assert.Contains("2.41 or newer", refusal.Message, StringComparison.Ordinal);
        Assert.Contains(reported, refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("git version 2.41.0\n")]
    [InlineData("git version 2.41.0.windows.1")]
    [InlineData("git version 2.41.0 (Apple Git-154)")]
    [InlineData("git version 2.41.0.rc1")]
    [InlineData("git version 3.0.0")]
    public void Assert_a_git_from_2_41_on_is_accepted(string reported)
    {
        Exception? refusal = Record.Exception(() => Git.ThrowIfTooOld(reported));

        Assert.Null(refusal);
    }

    [Fact]
    public void Assert_no_copy_is_made_with_a_git_that_is_too_old()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock git is a shell script.");
        WriteMockGit(reported: "git version 2.40.1");
        InvalidOperationException? refusal = null;

        ProcessEnvironment.RunWith(variable: "PATH", value: _programs.Path, action: () =>
            refusal = Assert.Throws<InvalidOperationException>(
                () => Workspace.Create(_repository.Files, _repository.ReadTicket(), _work)));

        Assert.NotNull(refusal);
        Assert.Contains("2.41 or newer, found: git version 2.40.1", refusal.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_work.Path, "copy")));
    }

    private void WriteMockGit(string reported)
    {
        string path = Path.Combine(_programs.Path, "git");
        TestFile.Write(path: path, text: $"#!/bin/sh\necho '{reported}'\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
    }
}
