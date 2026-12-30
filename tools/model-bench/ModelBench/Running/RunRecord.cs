using System.Globalization;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class RunRecord(string runFolder) : IDisposable
{
    private readonly List<TemporaryFolder> _folders = [];

    private readonly List<string> _transcripts = [];

    private readonly List<string> _flags = [];

    public SessionTotals Totals { get; } = new SessionTotals();

    public Spent Spent { get; } = new Spent();

    public int WriterReviews { get; private set; }

    public int ReviewerSessions { get; private set; }

    public IReadOnlyList<string> Flags => [.. _flags.Distinct(StringComparer.Ordinal)];

    public TemporaryFolder CreateFolder(string label)
    {
        TemporaryFolder folder = TemporaryFolder.Create(label);
        _folders.Add(folder);
        ResultStore.RecordWorkFolder(runFolder, folder.Path);
        return folder;
    }

    public void Add(Role role, SessionRun run, IReadOnlyList<string> flags)
    {
        Totals.Add(role, run.Transcript);
        if (run is LocalRun local)
        {
            Totals.AddServerUsage(role, local.Model, local.Usage);
        }

        WriterReviews += role == Role.Writer ? run.Reviews : 0;
        ReviewerSessions += role == Role.Reviewer ? 1 : 0;
        _transcripts.Add(run.Process.Output);
        _flags.AddRange(flags);
    }

    public async Task SaveTranscriptsAsync(string folder)
    {
        foreach ((int index, string transcript) in _transcripts.Index())
        {
            string number = (index + 1).ToString(CultureInfo.InvariantCulture);
            await File.WriteAllTextAsync(Path.Combine(folder, $"transcript-{number}.jsonl"), transcript);
        }
    }

    public Task SaveLastTranscriptAsync(string file) => File.WriteAllTextAsync(file, _transcripts[^1]);

    public void Dispose()
    {
        foreach (TemporaryFolder folder in _folders)
        {
            folder.Dispose();
        }
    }
}
