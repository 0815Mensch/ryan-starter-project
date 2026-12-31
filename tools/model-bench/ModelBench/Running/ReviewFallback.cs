using ModelBench.Copies;
using ModelBench.Judging;

namespace ModelBench.Running;

public sealed class ReviewFallback(RepositoryFiles files, string resultsFolder)
{
    public ReviewStanding Judge(IReadOnlyList<ReviewResult> withSkills)
    {
        JudgedReviews judged = JudgedReviews.Of(
            withSkills,
            CurrentCases.Read(files, withSkills),
            new MatchStore(resultsFolder).ReadAll(),
            CleanChecks.Read(files, resultsFolder));
        if (judged.Current.Any(review => review.IsUnjudged))
        {
            return ReviewStanding.AwaitsJudge;
        }

        JudgedReview[] planted = [.. judged.Current.Where(review => review.IsPlanted)];
        return Fallback.IsDue(planted.Count(review => review.HasFound), planted.Length)
            ? ReviewStanding.FailsNearlyEverything
            : ReviewStanding.Holds;
    }
}

public enum ReviewStanding
{
    AwaitsJudge,
    FailsNearlyEverything,
    Holds,
}
