namespace ModelBench.Machines;

internal static class SystemFile
{
    public static bool TryRead(string file, out string text)
    {
        try
        {
            text = File.ReadAllText(file);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            text = "";
            return false;
        }
    }

    public static string Read(string file) => TryRead(file, out string text) ? text.Trim() : "";

    public static IEnumerable<string> ListFolders(string folder) =>
        Directory.Exists(folder) ? Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal) : [];
}
