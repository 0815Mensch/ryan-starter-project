namespace ModelBench.Tests;

internal static class CutOff
{
    public static string Without(string fixture, string text) =>
        string.Join(
            '\n',
            Fixture.Read(fixture).Split('\n').Where(line => !line.Contains(text, StringComparison.Ordinal)));
}
