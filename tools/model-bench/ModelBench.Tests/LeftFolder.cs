using ModelBench.Copies;

namespace ModelBench.Tests;

internal static class LeftFolder
{
    public static void Remove(string path)
    {
        File.Delete(path + TemporaryFolder.LeftSuffix);
        TemporaryFolder.Empty(path);
        Directory.Delete(path);
    }
}
