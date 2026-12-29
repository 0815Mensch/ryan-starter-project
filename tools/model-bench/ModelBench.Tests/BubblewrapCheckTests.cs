using System.Diagnostics;
using ModelBench.Bubblewrap;
using ModelBench.Grading;

namespace ModelBench.Tests;

public sealed class BubblewrapCheckTests : IAsyncLifetime
{
    private const string RemountReadOnly = "--remount-ro";

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture();

    public enum Opening
    {
        NetworkShared,
        ComputersPortReached,
        PackagesWritable,
        AlternativesWritable,
        GitFolderWritable,
        CopyNotWritable,
        RootWritable,
        DevicesWritable,
        KernelSettingsWritable,
        RepositoryShown,
        KeysShown,
        SystemCallsUnfiltered,
        DotnetMissing,
        CheckCutShort,
    }

    public enum HiddenFolder
    {
        Repository,
        Results,
        Home,
    }

    public static TheoryData<Opening> Openings => new TheoryData<Opening>(Enum.GetValues<Opening>());

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Assert_the_words_of_the_runner_have_no_opening() =>
        Assert.Equal("", await FindOpeningAsync(_fixture.Words));

    [Theory]
    [MemberData(nameof(Openings))]
    public async Task Assert_the_check_finds_each_opening(Opening opening)
    {
        Assert.SkipWhen(
            opening == Opening.KernelSettingsWritable && !Environment.IsPrivilegedProcess,
            "Only root could write the settings of the kernel.");

        string found = await FindOpeningAsync(Open(opening));

        Assert.Contains(DescribeOpening(opening), found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_copy_inside_a_hidden_folder_is_refused()
    {
        BubblewrapCheck check = new BubblewrapCheck([_fixture.Workspace.WorkFolder]);

        string found = await check.FindOpeningAsync(_fixture.Words, _fixture.Copy);

        Assert.Contains(_fixture.Workspace.WorkFolder, found, StringComparison.Ordinal);
        Assert.Contains("TMPDIR", found, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HiddenFolder.Repository)]
    [InlineData(HiddenFolder.Results)]
    [InlineData(HiddenFolder.Home)]
    public async Task Assert_an_opening_loses_the_build_and_nothing_runs(HiddenFolder folder)
    {
        BubblewrapBuildHost host = CreateHostWithVisible(folder);

        BuildRun run = await _fixture.TryAsync(host, "echo built > output.txt", BubblewrapFixture.Generous);

        Assert.Contains("/usr can be seen", Assert.IsType<Lost>(run).Why, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_fixture.Copy, "output.txt")));
    }

    [Theory]
    [InlineData(HiddenFolder.Repository)]
    [InlineData(HiddenFolder.Results)]
    [InlineData(HiddenFolder.Home)]
    public async Task Assert_an_opening_stops_before_a_session(HiddenFolder folder)
    {
        BubblewrapBuildHost host = CreateHostWithVisible(folder);

        InvalidOperationException stop =
            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.PrepareRunAsync(host));

        Assert.StartsWith("Bubblewrap is not closed: /usr can be seen", stop.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_missing_package_folder_loses_the_build()
    {
        string missing = Path.Combine(_fixture.ResultsFolder, "no-packages");
        _fixture.UserVariables["NUGET_PACKAGES"] = missing;

        Lost lost = Assert.IsType<Lost>(await _fixture.TryAsync("echo built > output.txt"));

        Assert.Contains(missing, lost.Why, StringComparison.Ordinal);
        Assert.Contains("dotnet restore", lost.Why, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_fixture.Copy, "output.txt")));
    }

    private Task<string> FindOpeningAsync(IReadOnlyList<string> words) =>
        _fixture.CreateCheck().FindOpeningAsync(words, _fixture.Copy);

    private BubblewrapBuildHost CreateHostWithVisible(HiddenFolder folder) => folder switch
    {
        HiddenFolder.Repository =>
            _fixture.CreateHostThatHides("/usr", results: _fixture.ResultsFolder, home: _fixture.HomeFolder),
        HiddenFolder.Results =>
            _fixture.CreateHostThatHides(_fixture.RepositoryFolder, results: "/usr", home: _fixture.HomeFolder),
        _ => _fixture.CreateHostThatHides(_fixture.RepositoryFolder, results: _fixture.ResultsFolder, home: "/usr"),
    };

    private string DescribeOpening(Opening opening) => opening switch
    {
        Opening.NetworkShared => "there is a route",
        Opening.ComputersPortReached => "a port of the computer can be reached",
        Opening.PackagesWritable => "/packages can be written",
        Opening.AlternativesWritable => "/etc/alternatives can be written",
        Opening.GitFolderWritable => $"{GitFolder} can be written",
        Opening.CopyNotWritable => $"{_fixture.Copy} cannot be written",
        Opening.RootWritable => "/ can be written",
        Opening.DevicesWritable => "/dev can be written",
        Opening.KernelSettingsWritable => "/proc/sys/kernel/core_pattern can be written",
        Opening.RepositoryShown => $"{_fixture.RepositoryFolder} can be seen",
        Opening.KeysShown => "the keys of the computer can be seen",
        Opening.SystemCallsUnfiltered => "system calls are not filtered",
        Opening.DotnetMissing => "dotnet is missing",
        Opening.CheckCutShort => "did not finish",
        _ => throw new UnreachableException(),
    };

    private string[] Open(Opening opening) => opening switch
    {
        Opening.NetworkShared or Opening.ComputersPortReached => InsertBeforeRemounts("--share-net"),
        Opening.PackagesWritable => InsertBeforeRemounts("--bind", _fixture.PackageFolder, "/packages"),
        Opening.AlternativesWritable =>
            InsertBeforeRemounts("--bind", _fixture.PackageFolder, "/etc/alternatives"),
        Opening.GitFolderWritable => InsertBeforeRemounts("--bind", GitFolder, GitFolder),
        Opening.CopyNotWritable => InsertBeforeRemounts("--ro-bind", _fixture.Copy, _fixture.Copy),
        Opening.RootWritable => Remove(RemountReadOnly, "/"),
        Opening.DevicesWritable => Remove(RemountReadOnly, "/dev"),
        Opening.KernelSettingsWritable => Remove(RemountReadOnly, "/proc"),
        Opening.KeysShown => Remove("--ro-bind", "/dev/null", "/proc/keys"),
        Opening.SystemCallsUnfiltered => Remove("--seccomp", "3"),
        Opening.RepositoryShown =>
            InsertBeforeRemounts("--ro-bind", _fixture.RepositoryFolder, _fixture.RepositoryFolder),
        Opening.DotnetMissing => InsertBeforeRemounts("--ro-bind", "/dev/null", LocateDotnet()),
        Opening.CheckCutShort => [.. _fixture.Words, "true"],
        _ => throw new UnreachableException(),
    };

    private string GitFolder => Path.Combine(_fixture.Copy, ".git");

    private static string LocateDotnet() =>
        File.ResolveLinkTarget("/usr/bin/dotnet", returnFinalTarget: true)?.FullName ?? "/usr/bin/dotnet";

    private string[] InsertBeforeRemounts(params string[] added)
    {
        string[] words = [.. _fixture.Words];
        int remounts = Array.IndexOf(words, RemountReadOnly);
        return [.. words[..remounts], .. added, .. words[remounts..]];
    }

    private string[] Remove(params string[] removed)
    {
        string[] words = [.. _fixture.Words];
        int start = Enumerable.Range(0, words.Length)
            .First(index => words.Skip(index).Take(removed.Length).SequenceEqual(removed));
        return [.. words[..start], .. words[(start + removed.Length)..]];
    }
}
