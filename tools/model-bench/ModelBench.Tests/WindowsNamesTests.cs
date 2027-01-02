using ModelBench.Copies;

namespace ModelBench.Tests;

public sealed class WindowsNamesTests
{
    [Theory]
    [InlineData(@"C:\bench\run-1", @"\\?\C:\bench\run-1")]
    [InlineData(@"\\shed\bench\run-1", @"\\?\UNC\shed\bench\run-1")]
    [InlineData(@"\\?\C:\bench\run-1", @"\\?\C:\bench\run-1")]
    [InlineData("/tmp/modelbench/run-1", "/tmp/modelbench/run-1")]
    public void Assert_windows_gets_a_path_it_takes_literally(string path, string literal) =>
        Assert.Equal(literal, WindowsNames.TakeLiterally(path));
}
