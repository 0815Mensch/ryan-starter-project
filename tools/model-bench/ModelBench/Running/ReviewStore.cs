using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Copies;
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
        ReviewSlot slot = new ReviewSlot(
            Ticket: result.Ticket,
            Case: result.Case,
            Setup: result.Setup,
            Repeat: result.Repeat);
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

public sealed record CaseName(string Ticket, string Case);

public sealed record CurrentCase(CaseName Name, string Key, Planted Defect);

public sealed record CurrentCases(IReadOnlyList<CurrentCase> Cases)
{
    public static CurrentCases Read(RepositoryFiles files, IReadOnlyList<ReviewResult> reviews)
    {
        HashSet<string> reviewed = reviews.Select(review => review.Ticket).ToHashSet(StringComparer.Ordinal);
        IEnumerable<Ticket> tickets =
            Ticket.ReadAll(files.BenchFolder).Where(ticket => reviewed.Contains(ticket.Name));
        return new CurrentCases([.. tickets.SelectMany(ticket => ReadOfTicket(files, ticket))]);
    }

    public bool TryFind(ReviewResult review, [NotNullWhen(true)] out CurrentCase? current)
    {
        CaseName name = new CaseName(Ticket: review.Ticket, Case: review.Case);
        current = Cases.FirstOrDefault(found => found.Name == name && found.Key == review.Key.Ticket);
        return current is not null;
    }

    private static IEnumerable<CurrentCase> ReadOfTicket(RepositoryFiles files, Ticket ticket)
    {
        RunKey key = new RunKey(Ticket: RunKey.HashTicket(files, ticket), Shared: "");
        return ReviewCases.Of(ticket).Select(reviewCase => new CurrentCase(
            new CaseName(Ticket: ticket.Name, Case: reviewCase.Name),
            RunKey.ForCase(key, reviewCase).Ticket,
            reviewCase.Defect));
    }
}
