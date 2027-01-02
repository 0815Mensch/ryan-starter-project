using ModelBench.Copies;

namespace ModelBench.Tests;

internal static class LeftFolder
{
    private static readonly EnumerationOptions EveryPlainFile = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
    };

    public static void Remove(string path)
    {
        foreach (FileInfo file in new DirectoryInfo(path).EnumerateFiles("*", EveryPlainFile))
        {
            file.Attributes = FileAttributes.Normal; // git writes its objects read-only
        }

        Directory.Delete(path, recursive: true);
        File.Delete(path + TemporaryFolder.LeftSuffix);
    }
}
