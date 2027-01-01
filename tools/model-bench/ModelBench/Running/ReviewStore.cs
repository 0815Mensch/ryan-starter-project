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

    public static IEnumerable<string> RunPlaces => PlaceFolders.Values.Concat(SpecPlaceFolders.Values);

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

    public IReadOnlyList<LocalLoad> LocalLoads { get; init; } = [];

    public RunOrigin? Origin { get; init; }
}

public sealed record ReviewSlot(string Ticket, string Case, string Setup, int Repeat);

public sealed record CaseName(string Ticket, string Case);

public sealed record CurrentCase(CaseName Name, string Key, Planted Defect);

public sealed record CurrentCases(IReadOnlyList<CurrentCase> Cases)
{
    public static CurrentCases Read(RepositoryFiles files, IReadOnlyList<ReviewResult> reviews)
    {
        ILookup<string, bool> reviewedSpecs =
            reviews.ToLookup(review => review.Ticket, review => review.IsOfSpec, StringComparer.Ordinal);
        IEnumerable<Ticket> tickets =
            Ticket.ReadAll(files.BenchFolder).Where(ticket => reviewedSpecs.Contains(ticket.Name));
        return new CurrentCases(
            [.. tickets.SelectMany(ticket => ReadOfTicket(files, ticket, reviewedSpecs[ticket.Name]))]);
    }

    public bool TryFind(ReviewResult review, [NotNullWhen(true)] out CurrentCase? current)
    {
        CaseName name = new CaseName(Ticket: review.Ticket, Case: review.Case);
        current = Cases.FirstOrDefault(found => found.Name == name && found.Key == review.Key.Ticket);
        return current is not null;
    }

    private static IEnumerable<CurrentCase> ReadOfTicket(
        RepositoryFiles files,
        Ticket ticket,
        IEnumerable<bool> reviewedSpecs)
    {
        RunKey key = new RunKey(Ticket: RunKey.HashTicket(files, ticket), Shared: "");
        IEnumerable<ReviewCase> cases = reviewedSpecs
            .Distinct()
            .SelectMany(isOfSpec => isOfSpec ? SpecReviewCases.Of(ticket) : ReviewCases.Of(ticket));
        return cases.Select(reviewCase => new CurrentCase(
            new CaseName(Ticket: ticket.Name, Case: reviewCase.Name),
            RunKey.ForCase(key, reviewCase).Ticket,
            reviewCase.Defect));
    }
}
