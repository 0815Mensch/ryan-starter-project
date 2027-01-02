namespace Starter.Tests;

internal sealed class ReviewedRepository : IDisposable
{
    public const string FeeFile = "src/Fee.cs";

    public const string FeeAsReviewed = "int Fee(int amount)\n{\n    return amount * 2;\n}\n";

    public const string FeeAsFixed = "int Fee(int amount)\n{\n    return amount * 3;\n}\n";

    public static readonly string[] FeeFix =
        [$"--- {FeeFile}", " {", "-    return amount * 2;", "+    return amount * 3;", " }"];

    private ReviewedRepository(string folder) => Folder = folder;

    public string Folder { get; }

    public static ReviewedRepository Create()
    {
        string folder = Directory.CreateTempSubdirectory("reviewed-").FullName;
        GitProgram.Succeed(folder, "init", "--quiet");
        GitProgram.Succeed(folder, "config", "core.autocrlf", "false");
        ReviewedRepository repository = new ReviewedRepository(folder);
        repository.Write(FeeFile, FeeAsReviewed);
        repository.Commit();
        return repository;
    }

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
