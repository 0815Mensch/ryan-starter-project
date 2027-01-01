using System.IO.Compression;
using ModelBench.Judging;

namespace ModelBench.Running;

public sealed class ResultPack(string resultsFolder)
{
    public const string FileName = "results.zip";

    private static readonly string[] Reports = ["report.md", "screen.md", "finals.md"];

    public Packed Write()
    {
        string[] files = [.. ListFiles().Order(StringComparer.Ordinal)];
        string zipFile = Path.Combine(resultsFolder, FileName);
        if (files.Length == 0)
        {
            return new Packed(zipFile, 0);
        }

        string unfinished = zipFile + ".tmp";
        File.Delete(unfinished);
        using (ZipArchive zip = ZipFile.Open(unfinished, ZipArchiveMode.Create))
        {
            foreach (string file in files)
            {
                zip.CreateEntryFromFile(Path.Combine(resultsFolder, file), file);
            }
        }

        File.Move(unfinished, zipFile, overwrite: true);
        return new Packed(zipFile, files.Length);
    }

    private IEnumerable<string> ListFiles()
    {
        IEnumerable<string> runs = ResultStore.RunPlaces.Concat(ReviewStore.RunPlaces).SelectMany(ListRunFiles);
        IEnumerable<string> scores = ListBelow(ScoreStore.FolderName);
        return runs.Concat(scores).Concat(Reports.Where(Exists));
    }

    // A run folder is <place>/<ticket>/[<case>/]<setup>/<repeat>: only one that holds a result is a stored run,
    // so the folders inside it, such as unfinished/, stay out.
    private IEnumerable<string> ListRunFiles(string place)
    {
        string[] results =
        [
            .. ListBelow(place).Where(file => Path.GetFileName(file) == ResultFiles.ResultFile),
        ];
        string[] stored = [ResultFiles.ResultFile, ResultStore.ChangeFile, ResultStore.SpecFile];
        return results
            .SelectMany(result => stored.Select(name => $"{result[..^ResultFiles.ResultFile.Length]}{name}"))
            .Where(Exists);
    }

    private IEnumerable<string> ListBelow(string folder)
    {
        string path = Path.Combine(resultsFolder, folder);
        return Directory.Exists(path)
            ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(resultsFolder, file).Replace('\\', '/'))
            : [];
    }

    private bool Exists(string file) => File.Exists(Path.Combine(resultsFolder, file));
}
