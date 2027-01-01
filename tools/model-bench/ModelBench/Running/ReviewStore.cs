using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ReviewStore(string resultsFolder)
{
    private static readonly Dictionary<BuildPlace, string> PlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "reviews-local",
        [BuildPlace.Sandbox] = "reviews",
        [BuildPlace.Bubblewrap] = "reviews-bwrap",
    };

    private static readonly Dictionary<BuildPlace, string> SpecPlaceFolders = new Dictionary<BuildPlace, string>
    {
        [BuildPlace.Local] = "spec-reviews-local",
        [BuildPlace.Sandbox] = "spec-reviews",
        [BuildPlace.Bubblewrap] = "spec-reviews-bwrap",
    };

    private Dictionary<BuildPlace, string> Folders { get; init; } = PlaceFolders;

    public static ReviewStore OfSpecReviews(string resultsFolder) =>
        new ReviewStore(resultsFolder) { Folders = SpecPlaceFolders };

    public string Folder(ReviewSlot slot, BuildPlace place) =>
        Path.Combine(
            resultsFolder,
            Folders[place],
            slot.Ticket,
            slot.Case,
            slot.Setup,
            slot.Repeat.ToString(CultureInfo.InvariantCulture));

    public static string Name(ReviewResult result) => string.Join(
        '/',
        (result.IsOfSpec ? SpecPlaceFolders : PlaceFolders)[result.Place],
        result.Ticket,
        result.Case,
        result.Setup,
        result.Repeat.ToString(CultureInfo.InvariantCulture));

    public void Save(ReviewResult result)
    {
        ReviewSlot slot = new ReviewSlot(
            Ticket: result.Ticket,
            Case: result.Case,
            Setup: result.Setup,
            Repeat: result.Repeat);
        JsonFile.Write(
            Path.Combine(Folder(slot, result.Place), ResultFiles.ResultFile),
            result with { IsOfSpec = Folders == SpecPlaceFolders });
    }

    public static bool TryRead(string folder, [NotNullWhen(true)] out ReviewResult? result) =>
        JsonFile.TryRead(Path.Combine(folder, ResultFiles.ResultFile), out result);

    public IReadOnlyList<ReviewResult> ReadAll() =>
    [
        .. Folders.Values.SelectMany(place => ResultFiles.ReadPlace<ReviewResult>(resultsFolder, place, TryRead)),
    ];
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
    BuildPlace Place)
{
    public bool IsOfSpec { get; init; }

    public TimeSpan WallTime { get; init; }

    public IReadOnlyList<SessionTime> SessionTimes { get; init; } = [];

    public IReadOnlyList<string> OllamaVersions { get; init; } = [];

    public FirstRequest? FirstRequest { get; init; }

    public IReadOnlyList<RoleSurface> LaunchSurfaces { get; init; } = [];

    public IReadOnlyList<string> Flags { get; init; } = [];

    public string JudgedBy { get; init; } = "";
}

public sealed record ReviewSlot(string Ticket, string Case, string Setup, int Repeat);

public sealed record CaseName(string Ticket, string Case);

public sealed record CurrentCase(CaseName Name, string Key, Planted Defect);

public sealed record CurrentCases(IReadOnlyList<CurrentCase> Cases)
{
    public static CurrentCases Read(RepositoryFiles files, IReadOnlyList<ReviewResult> reviews) =>
        Read(files, reviews, ReviewCases.Of);

    public static CurrentCases ReadOfSpecs(RepositoryFiles files, IReadOnlyList<ReviewResult> reviews) =>
        Read(files, reviews, SpecReviewCases.Of);

    public bool TryFind(ReviewResult review, [NotNullWhen(true)] out CurrentCase? current)
    {
        CaseName name = new CaseName(Ticket: review.Ticket, Case: review.Case);
        current = Cases.FirstOrDefault(found => found.Name == name && found.Key == review.Key.Ticket);
        return current is not null;
    }

    private static CurrentCases Read(
        RepositoryFiles files,
        IReadOnlyList<ReviewResult> reviews,
        Func<Ticket, IReadOnlyList<ReviewCase>> casesOf)
    {
        HashSet<string> reviewed = reviews.Select(review => review.Ticket).ToHashSet(StringComparer.Ordinal);
        IEnumerable<Ticket> tickets =
            Ticket.ReadAll(files.BenchFolder).Where(ticket => reviewed.Contains(ticket.Name));
        return new CurrentCases([.. tickets.SelectMany(ticket => ReadOfTicket(files, ticket, casesOf(ticket)))]);
    }

    private static IEnumerable<CurrentCase> ReadOfTicket(
        RepositoryFiles files,
        Ticket ticket,
        IReadOnlyList<ReviewCase> cases)
    {
        RunKey key = new RunKey(Ticket: RunKey.HashTicket(files, ticket), Shared: "");
        return cases.Select(reviewCase => new CurrentCase(
            new CaseName(Ticket: ticket.Name, Case: reviewCase.Name),
            RunKey.ForCase(key, reviewCase).Ticket,
            reviewCase.Defect));
    }
}
