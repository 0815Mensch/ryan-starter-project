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
        WriteFile(file);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        TemporaryFolder.Empty(_folder.Path);

        Assert.Empty(Directory.EnumerateFileSystemEntries(_folder.Path));
    }

    [Fact]
    public void Assert_emptying_never_follows_a_link_out()
    {
        string survivor = Path.Combine(_outside.Path, "survivor.txt");
        WriteFile(survivor);
        CreateLinkOrSkip(Path.Combine(_folder.Path, "link"), _outside.Path);

        TemporaryFolder.Empty(_folder.Path);

        Assert.Empty(Directory.EnumerateFileSystemEntries(_folder.Path));
        Assert.True(File.Exists(survivor));
    }

    [Fact]
    public void Assert_a_link_is_not_emptied_as_a_folder()
    {
        string survivor = Path.Combine(_outside.Path, "survivor.txt");
        WriteFile(survivor);
        string link = Path.Combine(_folder.Path, "link");
        CreateLinkOrSkip(link, _outside.Path);

        Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(link));
        Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(Path.Combine(link, "below")));
        Assert.True(File.Exists(survivor));
    }

    [Fact]
    public void Assert_only_folders_of_the_runner_are_emptied()
    {
        string root = Path.Combine(_folder.Path, "modelbench");
        string survivor = Path.Combine(root, "survivor.txt");
        WriteFile(survivor);

        ProcessEnvironment.With(ProcessEnvironment.TempVariable, _folder.Path, () =>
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
        WriteFile(Path.Combine(run, "result.json"));

        ProcessEnvironment.With(ProcessEnvironment.TempVariable, _outside.Path, () =>
        {
            Assert.Throws<InvalidOperationException>(() => TemporaryFolder.Empty(results));
            TemporaryFolder.Empty(run);
        });

        Assert.Empty(Directory.EnumerateFileSystemEntries(run));
    }

    private static void CreateLinkOrSkip(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (IOException exception)
        {
            Assert.Skip($"This computer cannot create links: {exception.Message}");
        }
    }

    private static void WriteFile(string path)
    {
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, "keep");
    }
}
