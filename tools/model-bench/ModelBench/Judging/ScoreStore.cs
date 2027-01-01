using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Running;

namespace ModelBench.Judging;

public sealed class ScoreStore(string resultsFolder)
{
    public const string FolderName = "scores";

    public const string SpecFolderName = "spec-test";

    public bool Exists => Directory.Exists(Path.Combine(resultsFolder, FolderName));

    public bool HasScores(string ticket) => Directory.Exists(Locate(ticket));

    public bool TryFind(ScoringBasis basis, CodeChange change, [NotNullWhen(true)] out JudgedScore? score)
    {
        score = Pool(ReadCurrent(basis, change).Select(stored => (stored.JudgeModel, stored.Points)));
        return score is not null;
    }

    public bool TryFind(SpecScoringBasis basis, ShownSpec spec, [NotNullWhen(true)] out JudgedScore? score)
    {
        score = Pool(ReadCurrent(basis, spec).Select(stored => (stored.JudgeModel, stored.Points)));
        return score is not null;
    }

    public int Count(ScoringBasis basis, CodeChange change, string judgeModel) =>
        ReadCurrent(basis, change).Count(stored => stored.JudgeModel == judgeModel);

    public int Count(SpecScoringBasis basis, ShownSpec spec, string judgeModel) =>
        ReadCurrent(basis, spec).Count(stored => stored.JudgeModel == judgeModel);

    public void Save(Score score)
    {
        string file = FindSlot<Score>(
            Locate(score.Ticket),
            score.DiffHash,
            stored => stored with
            {
                JudgeSession = score.JudgeSession,
                Points = score.Points,
                LaunchSurface = score.LaunchSurface,
            } == score);
        JsonFile.Write(file, score);
    }

    public void Save(SpecScore score)
    {
        string file = FindSlot<SpecScore>(
            LocateSpecScores(score.Ticket),
            score.SpecHash,
            stored => stored with
            {
                JudgeSession = score.JudgeSession,
                Points = score.Points,
                LaunchSurface = score.LaunchSurface,
            } == score);
        JsonFile.Write(file, score);
    }

    private IEnumerable<Score> ReadCurrent(ScoringBasis basis, CodeChange change) =>
        ReadSlots<Score>(Locate(basis.Ticket), change.Hash).Where(stored => basis.Covers(stored, change));

    private IEnumerable<SpecScore> ReadCurrent(SpecScoringBasis basis, ShownSpec spec) =>
        ReadSlots<SpecScore>(LocateSpecScores(basis.Ticket), spec.Hash).Where(stored => basis.Covers(stored, spec));

    private string Locate(string ticket) => Path.Combine(resultsFolder, FolderName, ticket);

    private string LocateSpecScores(string ticket) =>
        Path.Combine(resultsFolder, FolderName, SpecFolderName, ticket);

    // Each score of a hash has a file of its own: <hash>.json, <hash>.2.json and on.
    private static IEnumerable<string> ListSlots(string folder, string hash) =>
        Enumerable.Range(1, int.MaxValue).Select(number => Path.Combine(
            folder,
            number == 1 ? $"{hash}.json" : string.Create(CultureInfo.InvariantCulture, $"{hash}.{number}.json")));

    private static IEnumerable<T> ReadSlots<T>(string folder, string hash)
        where T : class
    {
        foreach (string file in ListSlots(folder, hash).TakeWhile(File.Exists))
        {
            if (JsonFile.TryRead(file, out T? stored))
            {
                yield return stored;
            }
        }
    }

    private static string FindSlot<T>(string folder, string hash, Func<T, bool> isKept)
        where T : class =>
        ListSlots(folder, hash).First(file => !(JsonFile.TryRead(file, out T? stored) && isKept(stored)));

    // A save writes over the first file of another judge model first, so that file's model is the one that counts.
    private static JudgedScore? Pool(IEnumerable<(string Model, int Points)> stored)
    {
        IGrouping<string, int>? newest = stored.GroupBy(score => score.Model, score => score.Points).FirstOrDefault();
        return newest is not null && newest.Count() >= JudgedScore.Needed
            ? new JudgedScore(newest.Key, [.. newest])
            : null;
    }
}
