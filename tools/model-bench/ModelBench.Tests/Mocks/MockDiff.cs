namespace ModelBench.Tests.Mocks;

internal static class MockDiff
{
    public static string[] ChangeCents(string from, string lineAfter, params string[] to) =>
    [
        $"--- a/{MockRepository.CodeFile}",
        $"+++ b/{MockRepository.CodeFile}",
        $"@@ -3,3 +3,{to.Length + 2} @@",
        " {",
        "-" + from,
        .. to.Select(line => "+" + line),
        " " + lineAfter,
    ];
}
