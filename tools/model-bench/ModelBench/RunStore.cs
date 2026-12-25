using System.Globalization;
using System.Text.Json;

namespace ModelBench;

public sealed class RunStore(string resultsFolder)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public string FolderOf(RunKey key) => Path.Combine(
        resultsFolder,
        "runs",
        key.Ticket,
        key.Setup.FolderName,
        key.Repeat.ToString(CultureInfo.InvariantCulture));

    public RunResult? Load(RunKey key)
    {
        var file = ResultFile(key);
        return File.Exists(file) ? JsonSerializer.Deserialize<RunResult>(File.ReadAllText(file)) : null;
    }

    public void Save(RunKey key, RunResult result)
    {
        Directory.CreateDirectory(FolderOf(key));
        var partial = ResultFile(key) + ".part";
        File.WriteAllText(partial, JsonSerializer.Serialize(result, Indented));
        File.Move(partial, ResultFile(key), overwrite: true);
    }

    private string ResultFile(RunKey key) => Path.Combine(FolderOf(key), "result.json");
}
