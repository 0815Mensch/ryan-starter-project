namespace ModelBench.Tests;

internal static class LinkOrSkip
{
    public static void CreateFolderLink(string link, string target) =>
        CreateOrSkip(() => Directory.CreateSymbolicLink(link, target));

    public static void CreateFileLink(string link, string target) =>
        CreateOrSkip(() => System.IO.File.CreateSymbolicLink(link, target));

    private static void CreateOrSkip(Action create)
    {
        try
        {
            create();
        }
        catch (IOException exception)
        {
            Assert.Skip($"This computer cannot create links: {exception.Message}");
        }
    }
}
