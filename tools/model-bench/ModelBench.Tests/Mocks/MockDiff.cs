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

    public static string DeleteFile(string name, params string[] lines) => string.Join(
        '\n',
        [
            $"diff --git a/{name} b/{name}",
            "deleted file mode 100644",
            $"--- a/{name}",
            "+++ /dev/null",
            $"@@ -1,{lines.Length} +0,0 @@",
            .. lines.Select(line => "-" + line),
            "",
        ]);

    public static string AddLink(string name, string target) => string.Join(
        '\n',
        $"diff --git a/{name} b/{name}",
        "new file mode 120000",
        "--- /dev/null",
        $"+++ b/{name}",
        "@@ -0,0 +1 @@",
        $"+{target}",
        "\\ No newline at end of file",
        "");
}
