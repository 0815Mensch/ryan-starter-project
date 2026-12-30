namespace ModelBench.Tests;

// A fixture without the lines that hold a text: the output of a run cut off before those lines.
internal static class CutOff
{
    public static string Without(string fixture, string text) =>
        string.Join(
            '\n',
            Fixture.Read(fixture).Split('\n').Where(line => !line.Contains(text, StringComparison.Ordinal)));
}
