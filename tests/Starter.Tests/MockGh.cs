using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Starter.Tests;

internal sealed class MockGh
{
    public const int PageSize = 100;

    private const string ProgramName = "gh";

    private static readonly JsonSerializerOptions GitHubNames =
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private const string Script = $"""
        #!/bin/sh
        answer="$(dirname "$0")/$(printf %s "$2" | tr -c 'A-Za-z0-9' _)"
        if [ -f "$answer" ]; then cat "$answer"; else echo "{ProgramName}: Not Found: $2" >&2; exit 1; fi

        """;

    private readonly string _folder;

    public MockGh(string folder) => _folder = folder;

    public static string BuildPagePath(string pathUpToPaging, int page) =>
        $"{pathUpToPaging}per_page={PageSize}&page={page}";

    public void CreateFolderAndWriteScript()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, ProgramName);
        File.WriteAllText(path, Script.ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
    }

    public void Answer(string apiPath, string json) => File.WriteAllText(FindAnswerFile(apiPath), json);

    public void AnswerWith<T>(string apiPath, T value) =>
        Answer(apiPath, JsonSerializer.Serialize(value, GitHubNames));

    public void RemoveAnswer(string apiPath) => File.Delete(FindAnswerFile(apiPath));

    public void PutFirstOnPath(ProcessStartInfo start) =>
        start.Environment["PATH"] = $"{_folder}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";

    private string FindAnswerFile(string apiPath) =>
        Path.Combine(_folder, Regex.Replace(apiPath, "[^A-Za-z0-9]", "_"));
}
