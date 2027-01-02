namespace Starter.Tests;

internal sealed class ReviewedRepository : IDisposable
{
    public const string FeeFile = "src/Fee.cs";

    public const string FeeAsReviewed = "int Fee(int amount)\n{\n    return amount * 2;\n}\n";

    public const string FeeAsFixed = "int Fee(int amount)\n{\n    return amount * 3;\n}\n";

    public static readonly string[] FeeFix =
        [$"--- {FeeFile}", " {", "-    return amount * 2;", "+    return amount * 3;", " }"];

    public ReviewedRepository()
    {
        Folder = Directory.CreateTempSubdirectory("reviewed-").FullName;
        GitProgram.Succeed(Folder, "init", "--quiet");
        GitProgram.Succeed(Folder, "config", "core.autocrlf", "false");
        Write(FeeFile, FeeAsReviewed);
        Commit();
    }

    public string Folder { get; }

    public static string Review(params string[] findings) =>
        $"Findings:\n{string.Join('\n', findings)}\n\nSet aside: none\nVerdict: Not clean\n";

    public static string Finding(string severity, params string[] diffLines) =>
        $"- {severity}: {FeeFile}:3: the fee is wrong\n```diff\n{string.Join('\n', diffLines)}\n```";

    public void Write(string path, string content)
    {
        string file = Path.Combine(Folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    public void Commit()
    {
        GitProgram.Succeed(Folder, "add", "--all");
        GitProgram.Succeed(
            Folder,
            "-c",
            "user.name=Test",
            "-c",
            "user.email=test@example.invalid",
            "-c",
            "commit.gpgsign=false",
            "commit",
            "--quiet",
            "--allow-empty",
            "--message",
            "step");
    }

    public void Dispose() => TempFolder.Delete(Folder);
}
