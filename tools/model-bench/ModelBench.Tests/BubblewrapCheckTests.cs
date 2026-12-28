using System.Diagnostics;
using ModelBench.Bubblewrap;
using ModelBench.Copies;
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
        GitFolderWritable,
        CopyNotWritable,
        RootWritable,
        DevicesWritable,
        KernelSettingsWritable,
        RepositoryShown,
        DotnetMissing,
        CheckCutShort,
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

    [Fact]
    public async Task Assert_an_opening_loses_the_build_and_nothing_runs()
    {
        _fixture.UserVariables["HOME"] = "/usr";
        _fixture.UserVariables["NUGET_PACKAGES"] = _fixture.ResultsFolder;

        Lost lost = Assert.IsType<Lost>(await _fixture.TryAsync("echo built > output.txt"));

        Assert.Contains("/usr can be seen", lost.Why, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_fixture.Copy, "output.txt")));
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

    private string DescribeOpening(Opening opening) => opening switch
    {
        Opening.NetworkShared => "there is a route",
        Opening.ComputersPortReached => "a port of the computer can be reached",
        Opening.PackagesWritable => "/packages can be written",
        Opening.GitFolderWritable => $"{GitFolder} can be written",
        Opening.CopyNotWritable => $"{_fixture.Copy} cannot be written",
        Opening.RootWritable => "/ can be written",
        Opening.DevicesWritable => "/dev can be written",
        Opening.KernelSettingsWritable => "/proc/sys/kernel/core_pattern can be written",
        Opening.RepositoryShown => $"{_fixture.RepositoryFolder} can be seen",
        Opening.DotnetMissing => "dotnet is missing",
        Opening.CheckCutShort => "did not finish",
        _ => throw new UnreachableException(),
    };

    private string[] Open(Opening opening) => opening switch
    {
        Opening.NetworkShared or Opening.ComputersPortReached => InsertBeforeRemounts("--share-net"),
        Opening.PackagesWritable => InsertBeforeRemounts("--bind", _fixture.PackageFolder, "/packages"),
        Opening.GitFolderWritable => InsertBeforeRemounts("--bind", GitFolder, GitFolder),
        Opening.CopyNotWritable => InsertBeforeRemounts("--ro-bind", _fixture.Copy, _fixture.Copy),
        Opening.RootWritable => RemoveRemount("/"),
        Opening.DevicesWritable => RemoveRemount("/dev"),
        Opening.KernelSettingsWritable => RemoveRemount("/proc"),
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

    private string[] RemoveRemount(string folder)
    {
        string[] words = [.. _fixture.Words];
        int remount = words.Index()
            .First(word => word.Item == RemountReadOnly && words[word.Index + 1] == folder)
            .Index;
        return [.. words[..remount], .. words[(remount + 2)..]];
    }
}
