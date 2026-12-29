using System.Diagnostics.CodeAnalysis;
using ModelBench.Running;

namespace ModelBench.Judging;

public sealed class ScoreStore(string resultsFolder)
{
    public const string FolderName = "scores";

    public bool Exists => Directory.Exists(Path.Combine(resultsFolder, FolderName));

    public bool TryFind(ScoringBasis basis, CodeChange change, [NotNullWhen(true)] out Score? score)
    {
        if (JsonFile.TryRead(Locate(basis.Ticket, change.Hash), out score) && basis.Covers(score, change))
        {
            return true;
        }

        score = null;
        return false;
    }

    public void Save(Score score) => JsonFile.Write(Locate(score.Ticket, score.DiffHash), score);

    private string Locate(string ticket, string diffHash) =>
        Path.Combine(resultsFolder, FolderName, ticket, diffHash + ".json");
}
