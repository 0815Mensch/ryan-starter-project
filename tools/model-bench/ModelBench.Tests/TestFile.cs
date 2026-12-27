namespace ModelBench.Tests;

internal static class TestFile
{
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, text);
    }
}
