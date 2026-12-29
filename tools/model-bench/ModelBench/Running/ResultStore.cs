using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ResultStore(string resultsFolder)
{
    public const string FolderName = "bench-results";

    public const string ChangeFile = "change.diff";

    public const string CheckLogFile = "check.log";

    private const string ResultFile = "result.json";

    private const string UnwrittenSuffix = ".tmp";

    private const string WorkFoldersSuffix = ".work-folders";

    private static readonly Dictionary<BuildPlace, string> PlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "runs-local",
        [BuildPlace.Sandbox] = "runs",
        [BuildPlace.Bubblewrap] = "runs-bwrap",
    };

    private static readonly JsonSerializerOptions Format = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static bool TryRead(string folder, [NotNullWhen(true)] out RunResult? result)
    {
        string file = Path.Combine(folder, ResultFile);
        result = null;
        if (!File.Exists(file))
        {
            return false;
        }

        try
        {
            result = JsonSerializer.Deserialize<RunResult>(File.ReadAllText(file), Format);
            return result is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static void RecordWorkFolder(string runFolder, string workFolder)
    {
        Directory.CreateDirectory(Path.Combine(runFolder, ".."));
        File.AppendAllLines(runFolder + WorkFoldersSuffix, [workFolder]);
    }

    public static void EmptyRun(string runFolder)
    {
        Directory.CreateDirectory(runFolder);
        string list = runFolder + WorkFoldersSuffix;
        IEnumerable<string> workFolders = File.Exists(list) ? File.ReadAllLines(list) : [];
        foreach (string workFolder in workFolders.Where(Directory.Exists))
        {
            TemporaryFolder.Empty(workFolder);
        }

        File.Delete(list);
        TemporaryFolder.Empty(runFolder);
    }

    public string RunFolder(string ticket, Setup setup, int repeat, BuildPlace place) =>
        LocateRun(ticket, setup.FolderName, repeat, place);

    public string NameRun(string runFolder) => Path.GetRelativePath(resultsFolder, runFolder).Replace('\\', '/');

    public string CreateEmptyRunFolder(string ticket, Setup setup, int repeat, BuildPlace place)
    {
        string folder = RunFolder(ticket, setup, repeat, place);
        Directory.CreateDirectory(folder);
        TemporaryFolder.Empty(folder);
        return folder;
    }

    public void Save(RunResult result)
    {
        string folder = LocateRun(result.Ticket, result.Setup, result.Repeat, result.Place);
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, ResultFile);
        File.WriteAllText(file + UnwrittenSuffix, JsonSerializer.Serialize(result, Format));
        File.Move(file + UnwrittenSuffix, file, overwrite: true);
    }

    public IReadOnlyList<RunResult> ReadAll() => [.. PlaceFolders.Values.SelectMany(ReadPlace)];

    private IEnumerable<RunResult> ReadPlace(string placeFolder)
    {
        DirectoryInfo place = new DirectoryInfo(Path.Combine(resultsFolder, placeFolder));
        IEnumerable<FileInfo> files =
            place.Exists ? place.EnumerateFiles(ResultFile, SearchOption.AllDirectories) : [];
        foreach (FileInfo file in files.OrderBy(file => file.FullName, StringComparer.Ordinal))
        {
            if (TryRead(Path.Combine(file.FullName, ".."), out RunResult? result))
            {
                yield return result;
            }
        }
    }

    private string LocateRun(string ticket, string setup, int repeat, BuildPlace place) =>
        Path.Combine(
            resultsFolder,
            PlaceFolders[place],
            ticket,
            setup,
            repeat.ToString(CultureInfo.InvariantCulture));
}
