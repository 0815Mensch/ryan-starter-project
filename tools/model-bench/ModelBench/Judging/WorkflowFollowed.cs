using System.Text.RegularExpressions;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static partial class WorkflowFollowed
{
    private const int LargerChangeLines = 200;

    private const int PassLimit = 5;

    private static readonly Dictionary<string, Stage> Stages = new Dictionary<string, Stage>(StringComparer.Ordinal)
    {
        [NameOf(ReviewKind.Spec)] = Stage.Spec,
        [NameOf(ReviewKind.Plan)] = Stage.Plan,
        [NameOf(ReviewKind.Code)] = Stage.Code,
        [NameOf(ReviewKind.Security)] = Stage.Code,
        [NameOf(ReviewKind.Combined)] = Stage.Code,
    };

    public static bool Of(Reply? reply, string diff, IReadOnlyList<ReviewPass> reviews, SpecVersions spec)
    {
        ChangedFile[] files = [.. ReadFiles(diff)];
        int countedLines = files.Where(file => file.CountsForSize).Sum(file => file.ChangedLines);
        List<Review> made = JoinPasses(reviews);
        Review? stoppedAt = reply is Blocked && made is [.., { IsStopped: true } last] ? last : null;
        return (reply is Ready || stoppedAt is not null)
            && SpecCriteria.AreKept(spec.Approved, spec.Written)
            && HasReviews(made, countedLines >= LargerChangeLines, stoppedAt);
    }

    public static bool HasFinishedSpecReview(IReadOnlyList<ReviewPass> reviews) =>
        HasFinished(JoinPasses(reviews), ReviewKind.Spec);

    public static bool IsAtPassLimit(IReadOnlyList<ReviewPass> reviews) =>
        JoinPasses(reviews) is [.., { Passes: >= PassLimit }];

    private static List<Review> JoinPasses(IReadOnlyList<ReviewPass> passes)
    {
        List<Review> reviews = [];
        foreach (ReviewPass pass in passes)
        {
            string kind = pass.Kind.ToLowerInvariant();
            bool isClean = pass.Verdict == ReviewVerdict.Clean;
            Review? before = reviews.Count > 0 ? reviews[^1] : null;
            if (before is not null && kind == NameOf(ReviewKind.Fix))
            {
                before.Passes++;
                before.IsLeftNotClean = !isClean;
            }
            else if (before is not null && before.IsOtherHalfOfCodeReview(kind))
            {
                before.Kinds.Add(kind);
                before.Passes++;
                before.IsLeftNotClean |= !isClean;
            }
            else
            {
                reviews.Add(new Review(kind) { IsLeftNotClean = !isClean });
            }

            reviews[^1].IsLeftNotClean &= !pass.IsFixConfirmed;
        }

        return reviews;
    }

    private static bool HasReviews(List<Review> reviews, bool isLarger, Review? stoppedAt)
    {
        Stage last = stoppedAt is null ? Stage.Final : StageOf(stoppedAt);
        bool hasSmallSet = !isLarger && (last < Stage.Code || HasFinished(reviews, ReviewKind.Combined));
        return hasSmallSet || HasLargerSet(reviews, last, stoppedAt);
    }

    private static bool HasLargerSet(List<Review> reviews, Stage last, Review? stoppedAt) =>
        IsDone(Stage.Plan, last, () => HasFinished(reviews, ReviewKind.Plan))
            && IsDone(Stage.Code, last, () => HasCodeReview(reviews, stoppedAt))
            && IsDone(Stage.Final, last, () => HasFinished(reviews, ReviewKind.Final));

    private static bool IsDone(Stage stage, Stage last, Func<bool> isMet) => stage > last || isMet();

    private static bool HasCodeReview(List<Review> reviews, Review? stoppedAt)
    {
        if (reviews.Exists(review => review.Kinds.Contains(NameOf(ReviewKind.Code))))
        {
            return HasFinished(reviews, ReviewKind.Code) && HasFinished(reviews, ReviewKind.Security);
        }

        List<Review> combined = reviews.FindAll(review => review.Kinds.Contains(NameOf(ReviewKind.Combined)));
        return combined switch
        {
            [Review only] => only == stoppedAt,
            [.., { IsFinished: true }, { IsFinished: true }] => true,
            _ => false,
        };
    }

    private static bool HasFinished(List<Review> reviews, ReviewKind kind) =>
        reviews.FindLast(review => review.Kinds.Contains(NameOf(kind))) is { IsFinished: true };

    private static Stage StageOf(Review review) =>
        review.Kinds.Select(kind => Stages.GetValueOrDefault(kind, Stage.Final)).Min();

    private static string NameOf(ReviewKind kind) => ReplyLine.NameOf(kind).ToLowerInvariant();

    private static IEnumerable<ChangedFile> ReadFiles(string diff) =>
        $"\n{diff}".Split("\ndiff --git ").Skip(1).Select(ReadFile);

    private static ChangedFile ReadFile(string section)
    {
        string[] lines = section.Split('\n');
        Match moved = MovedTo().Match(section);
        Match path = moved.Success ? moved : UnmovedFile().Match(section);
        return new ChangedFile(
            path.Groups["path"].Value,
            ChangedLines: lines
                .SkipWhile(line => !line.StartsWith("@@", StringComparison.Ordinal))
                .Count(line => line is ['+' or '-', ..]));
    }

    [GeneratedRegex("""\A"?a/(?<path>[^\n]*?)"? "?b/\k<path>"?$""", RegexOptions.Multiline)]
    private static partial Regex UnmovedFile();

    [GeneratedRegex("""^(rename|copy) to "?(?<path>[^\n]*?)"?$""", RegexOptions.Multiline)]
    private static partial Regex MovedTo();

    private enum Stage
    {
        Spec,
        Plan,
        Code,
        Final,
    }

    private sealed class Review(string kind)
    {
        public HashSet<string> Kinds { get; } = new HashSet<string>(StringComparer.Ordinal) { kind };

        public int Passes { get; set; } = 1;

        public bool IsLeftNotClean { get; set; }

        public bool IsFinished => !IsLeftNotClean || Passes >= PassLimit;

        public bool IsStopped => IsLeftNotClean && Passes >= PassLimit;

        public bool IsOtherHalfOfCodeReview(string next)
        {
            string code = NameOf(ReviewKind.Code);
            string security = NameOf(ReviewKind.Security);
            return (next == code && Kinds.SetEquals([security])) || (next == security && Kinds.SetEquals([code]));
        }
    }

    private sealed record ChangedFile(string Path, int ChangedLines)
    {
        public bool CountsForSize => !IsMarkdown && !Path.StartsWith("tests/", StringComparison.Ordinal);

        private bool IsMarkdown => Path.EndsWith(".md", StringComparison.Ordinal);
    }
}

public sealed record SpecVersions(string Approved, string? Written);
