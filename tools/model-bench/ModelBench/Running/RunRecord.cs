using System.Diagnostics;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class RunRecord(string runFolder) : IDisposable
{
    public const string UnfinishedFolder = "unfinished";

    private const string RequestsFile = "requests.log";

    private const string StoppedFile = "stopped.jsonl";

    private const string KeepErrorFile = "keep-error.txt";

    private readonly long _startedAt = Stopwatch.GetTimestamp();

    private readonly List<string> _requests = [];

    private readonly List<TemporaryFolder> _folders = [];

    private readonly List<string> _transcripts = [];

    private readonly List<string> _flags = [];

    private readonly List<ReviewPass> _writerReviews = [];

    private readonly List<ReviewPass> _askedReviews = [];

    public RunOrigin? Origin { get; init; }

    public SessionTotals Totals { get; } = new SessionTotals();

    public TimeSpan Elapsed => Stopwatch.GetElapsedTime(_startedAt);

    public Spent Spent { get; } = new Spent();

    public int ReviewerSessions { get; private set; }

    public IReadOnlyList<string> Flags => [.. _flags.Distinct(StringComparer.Ordinal)];

    public TemporaryFolder CreateFolder(string label)
    {
        TemporaryFolder folder = TemporaryFolder.Create(label);
        _folders.Add(folder);
        ResultStore.RecordWorkFolder(runFolder, folder.Path);
        return folder;
    }

    public void Add(Role role, SessionRun run, IReadOnlyList<string> flags, TimeSpan wall)
    {
        Totals.Add(role, run.Transcript);
        Totals.AddTime(new SessionTime(role, wall));
        if (run is LocalRun local)
        {
            Totals.AddServerUsage(role, local.Model, local.Usage);
            Totals.AddSeenByProxy(local.Seen);
            Totals.AddLoad(new LocalLoad(
                role,
                local.Model,
                local.Loaded.ContextSize,
                local.Usage.LargestPromptTokens,
                local.Loaded.Share,
                local.Usage.IsPromptRefused));
            _requests.AddRange(local.Seen.RequestLines);
        }

        if (role == Role.Writer)
        {
            _writerReviews.AddRange(run.Reviews);
        }

        ReviewerSessions += role == Role.Reviewer ? 1 : 0;
        _transcripts.Add(run.Process.Output);
        _flags.AddRange(flags);
    }

    public void AddAskedReview(ReviewPass pass) => _askedReviews.Add(pass);

    public void ConfirmFix() => _askedReviews[^1] = _askedReviews[^1] with { IsFixConfirmed = true };

    public IReadOnlyList<ReviewPass> ReadReviews(ReviewMethod method) =>
        [.. method == ReviewMethod.Handoff ? _askedReviews : _writerReviews];

    public async Task SaveTranscriptsAsync(string folder)
    {
        foreach ((int index, string transcript) in _transcripts.Index())
        {
            string number = (index + 1).ToString(CultureInfo.InvariantCulture);
            await File.WriteAllTextAsync(Path.Combine(folder, $"transcript-{number}.jsonl"), transcript);
        }

        await SaveRequestsAsync(folder);
    }

    public async Task<string> KeepTranscriptsAsync()
    {
        string folder = Path.Combine(runFolder, UnfinishedFolder);
        Directory.CreateDirectory(folder);
        await SaveTranscriptsAsync(folder);
        return folder;
    }

    public static async Task<string> KeepChangeAsync(string folder, Workspace copy)
    {
        string diff = copy.DiffFromStart();
        await File.WriteAllTextAsync(Path.Combine(folder, ResultStore.ChangeFile), diff);
        return diff;
    }

    public async Task<string> KeepUnfinishedAsync(Workspace copy)
    {
        string folder = await KeepTranscriptsAsync();
        return await KeepChangeAsync(folder, copy);
    }

    public async Task KeepStoppedAsync(RoleSession writer)
    {
        string folder = await KeepTranscriptsAsync();
        await SaveLastTranscriptAsync(Path.Combine(folder, StoppedFile));
        try
        {
            await KeepChangeAsync(folder, writer.HandOver().Copy);
        }
        catch (Exception failure)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, KeepErrorFile), failure.ToString());
        }
    }

    public async Task<ThrownOut> KeepHoleAsync(HoleStore holes, GuardHole hole)
    {
        await holes.SaveAsync(runFolder, this, hole.Calls);
        return new ThrownOut(hole);
    }

    public async Task SaveLastTranscriptAsync(string file)
    {
        await File.WriteAllTextAsync(file, _transcripts[^1]);
        await SaveRequestsAsync(Path.GetDirectoryName(file) ?? "");
    }

    private async Task SaveRequestsAsync(string folder)
    {
        if (_requests.Count > 0)
        {
            await File.WriteAllLinesAsync(Path.Combine(folder, RequestsFile), _requests);
        }
    }

    public void Dispose()
    {
        foreach (TemporaryFolder folder in _folders)
        {
            folder.Dispose();
        }
    }
}
