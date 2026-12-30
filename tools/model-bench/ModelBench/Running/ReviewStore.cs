using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ReviewStore(string resultsFolder)
{
    private const string ResultFile = "result.json";

    private static readonly Dictionary<BuildPlace, string> PlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "reviews-local",
        [BuildPlace.Sandbox] = "reviews",
        [BuildPlace.Bubblewrap] = "reviews-bwrap",
    };

    public string Folder(ReviewSlot slot, BuildPlace place) =>
        Path.Combine(
            resultsFolder,
            PlaceFolders[place],
            slot.Ticket,
            slot.Case,
            slot.Setup,
            slot.Repeat.ToString(CultureInfo.InvariantCulture));

    public void Save(ReviewResult result)
    {
        ReviewSlot slot = new ReviewSlot(result.Ticket, result.Case, result.Setup, result.Repeat);
        JsonFile.Write(Path.Combine(Folder(slot, result.Place), ResultFile), result);
    }

    public static bool TryRead(string folder, [NotNullWhen(true)] out ReviewResult? result) =>
        JsonFile.TryRead(Path.Combine(folder, ResultFile), out result);

    public IReadOnlyList<ReviewResult> ReadAll() => [.. PlaceFolders.Values.SelectMany(ReadPlace)];

    private IEnumerable<ReviewResult> ReadPlace(string placeFolder)
    {
        DirectoryInfo place = new DirectoryInfo(Path.Combine(resultsFolder, placeFolder));
        IEnumerable<FileInfo> files =
            place.Exists ? place.EnumerateFiles(ResultFile, SearchOption.AllDirectories) : [];
        foreach (FileInfo file in files.OrderBy(file => file.FullName, StringComparer.Ordinal))
        {
            if (TryRead(Path.Combine(file.FullName, ".."), out ReviewResult? result))
            {
                yield return result;
            }
        }
    }
}

public sealed record ReviewResult(
    string Ticket,
    string Case,
    string Setup,
    int Repeat,
    RunKey Key,
    ReviewVerdict Verdict,
    string Findings,
    FailReason Reason,
    IReadOnlyList<RoleUsage> Usage,
    int ServerRequests,
    IReadOnlyList<WrapperVersion> Versions,
    BuildPlace Place);

public sealed record ReviewSlot(string Ticket, string Case, string Setup, int Repeat);
