using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ResultStore(string resultsFolder)
{
    public const string FolderName = "bench-results";

    public const string ChangeFile = "change.diff";

    public const string CheckLogFile = "check.log";

    public const string SpecFile = "spec.md";

    private const string WorkFoldersSuffix = ".work-folders";

    private static readonly Dictionary<BuildPlace, string> PlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "runs-local",
        [BuildPlace.Sandbox] = "runs",
        [BuildPlace.Bubblewrap] = "runs-bwrap",
    };

    private static readonly Dictionary<BuildPlace, string> SpecPlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "spec-runs-local",
        [BuildPlace.Sandbox] = "spec-runs",
        [BuildPlace.Bubblewrap] = "spec-runs-bwrap",
    };

    public static IEnumerable<string> RunPlaces => PlaceFolders.Values.Concat(SpecPlaceFolders.Values);

    public static bool TryRead(string folder, [NotNullWhen(true)] out RunResult? result) =>
        JsonFile.TryRead(Path.Combine(folder, ResultFiles.ResultFile), out result);

    public static bool TryReadSpec(string folder, [NotNullWhen(true)] out SpecResult? result) =>
        JsonFile.TryRead(Path.Combine(folder, ResultFiles.ResultFile), out result);

    public static void RecordWorkFolder(string runFolder, string workFolder)
    {
        Directory.CreateDirectory(Path.Combine(runFolder, ".."));
        File.AppendAllLines(runFolder + WorkFoldersSuffix, [workFolder]);
    }

    public static async Task EmptyRunAsync(string runFolder, SandboxProgram sandbox)
    {
        Directory.CreateDirectory(runFolder);
        string list = runFolder + WorkFoldersSuffix;
        IEnumerable<string> recorded = File.Exists(list) ? await File.ReadAllLinesAsync(list) : [];
        string[] workFolders = [.. recorded.Where(Directory.Exists)];
        foreach (string workFolder in workFolders)
        {
            await SandboxRecords.RemoveSandboxesAsync(workFolder, sandbox);
        }

        foreach (string workFolder in workFolders)
        {
            TemporaryFolder.Empty(workFolder);
        }

        File.Delete(list);
        TemporaryFolder.Empty(runFolder);
    }

    public string RunFolder(string ticket, Setup setup, int repeat, BuildPlace place) =>
        LocateRun(PlaceFolders[place], ticket, setup.FolderName, repeat);

    public string SpecRunFolder(string ticket, Setup setup, int repeat, BuildPlace place) =>
        LocateRun(SpecPlaceFolders[place], ticket, setup.FolderName, repeat);

    public string NameRun(string runFolder) => Path.GetRelativePath(resultsFolder, runFolder).Replace('\\', '/');

    public static string Name(RunResult result) => string.Join(
        '/',
        PlaceFolders[result.Place],
        result.Ticket,
        result.Setup,
        result.Repeat.ToString(CultureInfo.InvariantCulture));

    public static string Name(SpecResult result) => string.Join(
        '/',
        SpecPlaceFolders[result.Place],
        result.Ticket,
        result.Setup,
        result.Repeat.ToString(CultureInfo.InvariantCulture));

    public HoleStore Holes => new HoleStore(resultsFolder);

    public string CreateEmptyRunFolder(string ticket, Setup setup, int repeat, BuildPlace place) =>
        CreateEmpty(RunFolder(ticket, setup, repeat, place));

    public string CreateEmptySpecRunFolder(string ticket, Setup setup, int repeat, BuildPlace place) =>
        CreateEmpty(SpecRunFolder(ticket, setup, repeat, place));

    public void Save(RunResult result) =>
        JsonFile.Write(Path.Combine(LocateRun(result), ResultFiles.ResultFile), result);

    public void Save(SpecResult result) =>
        JsonFile.Write(Path.Combine(LocateRun(result), ResultFiles.ResultFile), result);

    public string ReadChange(RunResult result) => File.ReadAllText(Path.Combine(LocateRun(result), ChangeFile));

    public IReadOnlyList<RunResult> ReadAll() =>
    [
        .. PlaceFolders.Values.SelectMany(place => ResultFiles.ReadPlace<RunResult>(resultsFolder, place, TryRead)),
    ];

    public string ReadSpec(SpecResult result) => File.ReadAllText(Path.Combine(LocateRun(result), SpecFile));

    public IReadOnlyList<SpecResult> ReadAllSpecs() =>
    [
        .. SpecPlaceFolders.Values.SelectMany(place =>
            ResultFiles.ReadPlace<SpecResult>(resultsFolder, place, TryReadSpec)),
    ];

    private static string CreateEmpty(string folder)
    {
        Directory.CreateDirectory(folder);
        TemporaryFolder.Empty(folder);
        return folder;
    }

    private string LocateRun(RunResult result) =>
        LocateRun(PlaceFolders[result.Place], result.Ticket, result.Setup, result.Repeat);

    private string LocateRun(SpecResult result) =>
        LocateRun(SpecPlaceFolders[result.Place], result.Ticket, result.Setup, result.Repeat);

    private string LocateRun(string placeFolder, string ticket, string setup, int repeat) =>
        Path.Combine(
            resultsFolder,
            placeFolder,
            ticket,
            setup,
            repeat.ToString(CultureInfo.InvariantCulture));
}
