using System.Diagnostics.CodeAnalysis;

namespace ModelBench.Running;

public static class ResultFiles
{
    public const string ResultFile = "result.json";

    public static IEnumerable<T> ReadPlace<T>(string resultsFolder, string placeFolder, TryReadFolder<T> tryRead)
    {
        DirectoryInfo place = new DirectoryInfo(Path.Combine(resultsFolder, placeFolder));
        IEnumerable<FileInfo> files =
            place.Exists ? place.EnumerateFiles(ResultFile, SearchOption.AllDirectories) : [];
        foreach (FileInfo file in files.OrderBy(file => file.FullName, StringComparer.Ordinal))
        {
            if (tryRead(Path.Combine(file.FullName, ".."), out T? result))
            {
                yield return result;
            }
        }
    }
}

public delegate bool TryReadFolder<T>(string folder, [NotNullWhen(true)] out T? result);
