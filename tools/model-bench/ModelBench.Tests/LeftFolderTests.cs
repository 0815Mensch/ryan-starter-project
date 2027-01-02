using ModelBench.Copies;

namespace ModelBench.Tests;

public sealed class LeftFolderTests : IDisposable
{
    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-left");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Assert_a_folder_with_a_read_only_file_is_removed()
    {
        string copy = Path.Combine(_folder.Path, "copy");
        string file = Path.Combine(copy, "object");
        TestFile.Write(file, "kept by git");
        File.SetAttributes(file, FileAttributes.ReadOnly);

        LeftFolder.Remove(copy);

        Assert.False(Directory.Exists(copy));
    }
}
