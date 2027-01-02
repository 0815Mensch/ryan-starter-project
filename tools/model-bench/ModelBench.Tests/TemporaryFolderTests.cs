using System.Runtime.Versioning;
using ModelBench.Copies;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class TemporaryFolderTests : IDisposable
{
    private const string AnyText = "keep";

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-emptied");

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("test-outside");

    public void Dispose()
    {
        _folder.Dispose();
        _outside.Dispose();
    }

    [Fact]
    public void Assert_emptying_removes_read_only_files()
    {
        string file = Path.Combine(_folder.Path, "objects", "ab", "cdef");
        TestFile.Write(path: file, text: AnyText);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        TemporaryFolder.Empty(_folder.Path);

        AssertIsEmpty(_folder.Path);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Assert_emptying_removes_a_folder_closed_to_its_owner()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no modes of folders.");
        string closed = Path.Combine(_folder.Path, "closed");
        TestFile.Write(path: Path.Combine(closed, "large.bin"), text: AnyText);
        File.SetUnixFileMode(closed, UnixFileMode.None);

        TemporaryFolder.Empty(_folder.Path);

        AssertIsEmpty(_folder.Path);
    }

    [Fact]
    public void Assert_emptying_never_follows_a_link_out()
    {
        string survivor = WriteSurvivor(_outside.Path);
        File.SetAttributes(survivor, FileAttributes.ReadOnly);
        LinkOrSkip.CreateFolderLink(link: Path.Combine(_folder.Path, "link"), target: _outside.Path);
        LinkOrSkip.CreateFileLink(link: Path.Combine(_folder.Path, "file-link"), target: survivor);

        TemporaryFolder.Empty(_folder.Path);

        AssertIsEmpty(_folder.Path);
        Assert.True(File.GetAttributes(survivor).HasFlag(FileAttributes.ReadOnly));
    }

    [Fact]
    public void Assert_a_folder_windows_reads_as_the_link_beside_it_leads_nowhere()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows reads `x.` as `x`.");
        string survivor = WriteSurvivor(_outside.Path);
        string namesake = @"\\?\" + Path.Combine(_folder.Path, "x.");
        Directory.CreateDirectory(namesake);
        File.WriteAllText($@"{namesake}\{Path.GetFileName(survivor)}", AnyText);
        LinkOrSkip.CreateFolderLink(link: Path.Combine(_folder.Path, "x"), target: _outside.Path);

        TemporaryFolder.Empty(_folder.Path);

        AssertIsEmpty(_folder.Path);
        Assert.True(File.Exists(survivor), "The file behind the link was deleted.");
    }

    [Fact]
    public void Assert_a_link_is_not_emptied_as_a_folder()
    {
        string survivor = WriteSurvivor(_outside.Path);
        string link = Path.Combine(_folder.Path, "link");
        LinkOrSkip.CreateFolderLink(link: link, target: _outside.Path);

        AssertRefusesToEmpty(link);
        AssertRefusesToEmpty(Path.Combine(link, "below"));
        Assert.True(File.Exists(survivor));
    }

    [Fact]
    public void Assert_only_folders_of_the_runner_are_emptied()
    {
        string root = Path.Combine(_folder.Path, "modelbench");
        string survivor = WriteSurvivor(root);

        RunWithSystemTemp(_folder.Path, () =>
        {
            AssertRefusesToEmpty(_folder.Path);
            AssertRefusesToEmpty(root);
            string escape = Path.Combine(root, "run", "..", "..");
            AssertRefusesToEmpty(escape);
        });

        Assert.True(File.Exists(survivor));
    }

    [Fact]
    public void Assert_a_folder_under_bench_results_is_emptied()
    {
        string results = Path.Combine(_folder.Path, "bench-results");
        string run = Path.Combine(results, "runs");
        TestFile.Write(path: Path.Combine(run, "result.json"), text: AnyText);

        RunWithSystemTemp(_outside.Path, () =>
        {
            AssertRefusesToEmpty(results);
            TemporaryFolder.Empty(run);
        });

        AssertIsEmpty(run);
    }

    private static string WriteSurvivor(string folder)
    {
        string survivor = Path.Combine(folder, "survivor.txt");
        TestFile.Write(path: survivor, text: AnyText);
        return survivor;
    }

    private static void RunWithSystemTemp(string folder, Action action) =>
        ProcessEnvironment.RunWith(variable: ProcessEnvironment.TempVariable, value: folder, action: action);

    private static void AssertRefusesToEmpty(string path) =>
        Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(path));

    private static void AssertIsEmpty(string folder) =>
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
}
