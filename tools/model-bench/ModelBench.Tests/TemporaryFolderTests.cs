using ModelBench.Copies;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class TemporaryFolderTests : IDisposable
{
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
        TestFile.Write(path: file, text: "keep");
        File.SetAttributes(file, FileAttributes.ReadOnly);

        TemporaryFolder.Empty(_folder.Path);

        Assert.Empty(Directory.EnumerateFileSystemEntries(_folder.Path));
    }

    [Fact]
    public void Assert_emptying_never_follows_a_link_out()
    {
        string survivor = Path.Combine(_outside.Path, "survivor.txt");
        TestFile.Write(path: survivor, text: "keep");
        File.SetAttributes(survivor, FileAttributes.ReadOnly);
        LinkOrSkip.CreateFolderLink(link: Path.Combine(_folder.Path, "link"), target: _outside.Path);
        LinkOrSkip.CreateFileLink(link: Path.Combine(_folder.Path, "file-link"), target: survivor);

        TemporaryFolder.Empty(_folder.Path);

        Assert.Empty(Directory.EnumerateFileSystemEntries(_folder.Path));
        Assert.True(File.GetAttributes(survivor).HasFlag(FileAttributes.ReadOnly));
    }

    [Fact]
    public void Assert_a_link_is_not_emptied_as_a_folder()
    {
        string survivor = Path.Combine(_outside.Path, "survivor.txt");
        TestFile.Write(path: survivor, text: "keep");
        string link = Path.Combine(_folder.Path, "link");
        LinkOrSkip.CreateFolderLink(link: link, target: _outside.Path);

        Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(link));
        Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(Path.Combine(link, "below")));
        Assert.True(File.Exists(survivor));
    }

    [Fact]
    public void Assert_only_folders_of_the_runner_are_emptied()
    {
        string root = Path.Combine(_folder.Path, "modelbench");
        string survivor = Path.Combine(root, "survivor.txt");
        TestFile.Write(path: survivor, text: "keep");

        ProcessEnvironment.RunWith(variable: ProcessEnvironment.TempVariable, value: _folder.Path, action: () =>
        {
            Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(_folder.Path));
            Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(root));
            string escape = Path.Combine(root, "run", "..", "..");
            Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(escape));
        });

        Assert.True(File.Exists(survivor));
    }

    [Fact]
    public void Assert_a_folder_under_bench_results_is_emptied()
    {
        string results = Path.Combine(_folder.Path, "bench-results");
        string run = Path.Combine(results, "runs");
        TestFile.Write(path: Path.Combine(run, "result.json"), text: "keep");

        ProcessEnvironment.RunWith(variable: ProcessEnvironment.TempVariable, value: _outside.Path, action: () =>
        {
            Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(results));
            TemporaryFolder.Empty(run);
        });

        Assert.Empty(Directory.EnumerateFileSystemEntries(run));
    }

}
