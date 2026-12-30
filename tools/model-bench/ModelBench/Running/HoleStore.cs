using System.Globalization;

namespace ModelBench.Running;

public sealed class HoleStore(string resultsFolder)
{
    private const string FolderName = "guard-holes";

    private const string HoleFile = "hole.json";

    public async Task SaveAsync(string runFolder, RunRecord record, IReadOnlyList<string> calls)
    {
        string run = Path.GetRelativePath(resultsFolder, runFolder).Replace('\\', '/');
        string folder = CreateNextFolder(Path.Combine(resultsFolder, FolderName, run));
        await record.SaveTranscriptsAsync(folder);
        JsonFile.Write(Path.Combine(folder, HoleFile), new RunCalls(run, calls));
    }

    public IReadOnlyList<RunCalls> ReadAll()
    {
        DirectoryInfo holes = new DirectoryInfo(Path.Combine(resultsFolder, FolderName));
        IEnumerable<FileInfo> files =
            holes.Exists ? holes.EnumerateFiles(HoleFile, SearchOption.AllDirectories) : [];
        List<RunCalls> found = [];
        foreach (FileInfo file in files.OrderBy(file => file.FullName, StringComparer.Ordinal))
        {
            if (JsonFile.TryRead(file.FullName, out RunCalls? hole))
            {
                found.Add(hole);
            }
        }

        return found;
    }

    private static string CreateNextFolder(string run)
    {
        int number = 1;
        while (Directory.Exists(Path.Combine(run, number.ToString(CultureInfo.InvariantCulture))))
        {
            number++;
        }

        return Directory.CreateDirectory(Path.Combine(run, number.ToString(CultureInfo.InvariantCulture))).FullName;
    }
}

public sealed record RunCalls(string Run, IReadOnlyList<string> Calls);
