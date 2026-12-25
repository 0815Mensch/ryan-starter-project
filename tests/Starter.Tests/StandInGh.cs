using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Starter.Tests;

internal sealed class StandInGh
{
    private const string Script = """
        #!/bin/sh
        answer="$(dirname "$0")/$(printf %s "$2" | tr -c 'A-Za-z0-9' _)"
        if [ -f "$answer" ]; then cat "$answer"; else echo "gh: Not Found: $2" >&2; exit 1; fi

        """;

    private readonly string _folder;

    public StandInGh(string folder)
    {
        _folder = Directory.CreateDirectory(folder).FullName;
        string path = Path.Combine(_folder, "gh");
        File.WriteAllText(path, Script.ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
    }

    public void Answer(string apiPath, string json) =>
        File.WriteAllText(Path.Combine(_folder, Regex.Replace(apiPath, "[^A-Za-z0-9]", "_")), json);

    public void PutFirstOnPath(ProcessStartInfo start) =>
        start.Environment["PATH"] = $"{_folder}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";
}
