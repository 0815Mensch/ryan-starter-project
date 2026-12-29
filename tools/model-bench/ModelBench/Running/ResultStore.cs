using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ResultStore(string resultsFolder)
{
    public const string FolderName = "bench-results";

    public const string ChangeFile = "change.diff";

    public const string CheckLogFile = "check.log";

    private const string ResultFile = "result.json";

    private const string WorkFoldersSuffix = ".work-folders";

    private static readonly Dictionary<BuildPlace, string> PlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "runs-local",
        [BuildPlace.Sandbox] = "runs",
        [BuildPlace.Bubblewrap] = "runs-bwrap",
    };

    public static bool TryRead(string folder, [NotNullWhen(true)] out RunResult? result) =>
        JsonFile.TryRead(Path.Combine(folder, ResultFile), out result);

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

    public void Save(RunResult result) =>
        JsonFile.Write(Path.Combine(LocateRun(result), ResultFile), result);

    public string ReadChange(RunResult result) => File.ReadAllText(Path.Combine(LocateRun(result), ChangeFile));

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

    private string LocateRun(RunResult result) =>
        LocateRun(result.Ticket, result.Setup, result.Repeat, result.Place);

    private string LocateRun(string ticket, string setup, int repeat, BuildPlace place) =>
        Path.Combine(
            resultsFolder,
            PlaceFolders[place],
            ticket,
            setup,
            repeat.ToString(CultureInfo.InvariantCulture));
}
