using System.Text.RegularExpressions;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public static partial class WorkflowFollowed
{
    private const int LargerChangeLines = 200;

    private const int PassLimit = 5;

    public static bool Of(Reply? reply, string diff, IReadOnlyList<ReviewPass> reviews)
    {
        ChangedFile[] files = [.. ReadFiles(diff)];
        int countedLines = files.Where(file => file.CountsForSize).Sum(file => file.ChangedLines);
        List<Review> made = JoinPasses(reviews);
        Review? stoppedAt = reply is Blocked && made is [.., { IsStopped: true } last] ? last : null;
        return (reply is Ready || stoppedAt is not null)
            && Array.Exists(files, file => file.IsSpec)
            && HasReviews(made, countedLines >= LargerChangeLines, stoppedAt);
    }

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
        }

        return reviews;
    }

    // A run that stopped at the limit needs only the reviews that come up to the one it stopped at.
    private static bool HasReviews(List<Review> reviews, bool isLarger, Review? stoppedAt)
    {
        Stage last = stoppedAt is null ? Stage.Final : StageOf(stoppedAt);
        bool hasSmallSet = !isLarger && (last < Stage.Code || HasFinished(reviews, ReviewKind.Combined));
        return HasFinished(reviews, ReviewKind.Spec)
            && (hasSmallSet || HasLargerSet(reviews, last, stoppedAt));
    }

    private static bool HasLargerSet(List<Review> reviews, Stage last, Review? stoppedAt) =>
        IsDone(Stage.Plan, last, () => HasFinished(reviews, ReviewKind.Plan))
            && IsDone(Stage.Code, last, () => HasCodeReview(reviews, stoppedAt))
            && IsDone(Stage.Final, last, () => HasFinished(reviews, ReviewKind.Final));

    private static bool IsDone(Stage stage, Stage last, Func<bool> isMet) => stage > last || isMet();

    // Without a "code" pass, a change was built in slices, each reviewed as "combined".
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

    private static Stage StageOf(Review review)
    {
        if (review.Kinds.Contains(NameOf(ReviewKind.Spec)))
        {
            return Stage.Spec;
        }

        if (review.Kinds.Contains(NameOf(ReviewKind.Plan)))
        {
            return Stage.Plan;
        }

        ReviewKind[] ofCode = [ReviewKind.Code, ReviewKind.Security, ReviewKind.Combined];
        return Array.Exists(ofCode, kind => review.Kinds.Contains(NameOf(kind))) ? Stage.Code : Stage.Final;
    }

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
            IsDeleted: Array.Exists(lines, line => line.StartsWith("deleted file mode ", StringComparison.Ordinal)),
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

    // One review and its passes. "code" and "security" are one review.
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

    private sealed record ChangedFile(string Path, bool IsDeleted, int ChangedLines)
    {
        public bool IsSpec => !IsDeleted && IsMarkdown && Path.StartsWith("specs/", StringComparison.Ordinal);

        public bool CountsForSize => !IsMarkdown && !Path.StartsWith("tests/", StringComparison.Ordinal);

        private bool IsMarkdown => Path.EndsWith(".md", StringComparison.Ordinal);
    }
}
