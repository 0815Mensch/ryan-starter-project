namespace ModelBench;

public static class Printable
{
    private const char Replacement = '?';

    public static string Clean(string text)
    {
        string lines = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        return new string([.. lines.Select(character => IsControlCode(character) ? Replacement : character)]);
    }

    private static bool IsControlCode(char character) =>
        char.IsControl(character) && character is not ('\n' or '\t');
}
