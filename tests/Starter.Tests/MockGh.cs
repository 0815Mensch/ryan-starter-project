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

    private const string AskedSuffix = ".asked";

    private const string HoldSuffix = ".hold";

    private const string TooEarlySuffix = ".early";

    private const int TenthsOfASecondToWait = 300;

    private const int SecondsForATooEarlyCall = 1;

    private static readonly string Script = $$"""
        #!/bin/sh
        folder="$(dirname "$0")"
        answer="$folder/$(printf %s "$2" | tr -c 'A-Za-z0-9' _)"
        : > "$answer{{AskedSuffix}}"
        if [ -f "$answer{{HoldSuffix}}" ]; then
            while read -r other; do
                tries=0
                until [ -f "$folder/$other{{AskedSuffix}}" ]; do
                    tries=$((tries+1))
                    [ $tries -lt {{TenthsOfASecondToWait}} ] || { echo "{{ProgramName}}: asked alone: $2" >&2; exit 1; }
                    sleep 0.1
                done
            done < "$answer{{HoldSuffix}}"
        fi
        if [ -f "$answer{{TooEarlySuffix}}" ]; then
            sleep {{SecondsForATooEarlyCall}}
            if [ -f "$folder/$(cat "$answer{{TooEarlySuffix}}"){{AskedSuffix}}" ]; then
                echo "{{ProgramName}}: asked too early: $2" >&2
                exit 1
            fi
        fi
        if [ -f "$answer" ]; then cat "$answer"; else echo "{{ProgramName}}: Not Found: $2" >&2; exit 1; fi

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

    public void Answer(string apiPath, string json) => File.WriteAllText(BuildAnswerPath(apiPath), json);

    public void AnswerWith<T>(string apiPath, T value) =>
        Answer(apiPath, JsonSerializer.Serialize(value, GitHubNames));

    public void RemoveAnswer(string apiPath) => File.Delete(BuildAnswerPath(apiPath));

    public void HoldUntilAsked(string apiPath, params string[] otherApiPaths) =>
        File.WriteAllText(
            BuildAnswerPath(apiPath) + HoldSuffix,
            string.Concat(otherApiPaths.Select(other => BuildAnswerName(other) + "\n")));

    public void FailIfAlsoAsked(string apiPath, string otherApiPath) =>
        File.WriteAllText(BuildAnswerPath(apiPath) + TooEarlySuffix, BuildAnswerName(otherApiPath));

    public void PutFirstOnPath(ProcessStartInfo start) =>
        start.Environment["PATH"] = $"{_folder}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";

    private static string BuildAnswerName(string apiPath) => Regex.Replace(apiPath, "[^A-Za-z0-9]", "_");

    private string BuildAnswerPath(string apiPath) => Path.Combine(_folder, BuildAnswerName(apiPath));
}
