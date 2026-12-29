namespace Starter.Tests;

public sealed partial class PrStatusTests
{
    private static readonly ChecksCase[] ChecksCases =
    [
        new(Runs: [BuildRun(status: "completed", conclusion: "success")], Statuses: [], Checks: "passed"),
        new(Runs: [BuildRun(status: "completed", conclusion: "skipped")], Statuses: [], Checks: "passed"),
        new(Runs: [BuildRun(status: "completed", conclusion: "failure")], Statuses: [], Checks: "failed"),
        new(Runs: [BuildRun(status: "completed", conclusion: "timed_out")], Statuses: [], Checks: "failed"),
        new(Runs: [BuildRun(status: "in_progress", conclusion: null)], Statuses: [], Checks: "running")
        {
            Mergeable = null,
            MergeableWord = "unknown",
        },
        new(Runs: [], Statuses: [BuildStatus("success")], Checks: "passed"),
        new(Runs: [], Statuses: [BuildStatus("pending")], Checks: "running"),
        new(Runs: [], Statuses: [BuildStatus("error")], Checks: "failed"),
        new(
            Runs:
            [
                BuildRun(status: "completed", conclusion: "success"),
                BuildRun(status: "completed", conclusion: "failure"),
                BuildRun(status: "queued", conclusion: null),
            ],
            Statuses: [BuildStatus("pending")],
            Checks: "failed"),
    ];

    private static readonly CommentsCase[] CommentsCases =
    [
        new(
            Comments: ["**Review** on 1a2b3c4\n| # | Result |\n|---|---|\n| 1 | ok |\n**Proof of testing**"],
            Review: "yes",
            Proof: "yes"),
        new(
            Comments: ["review of 1a2b3c4\n| Number | Result |\n| :-- | --- |\n| 1 | ok |"],
            Review: "yes",
            Proof: "no"),
        new(
            Comments: ["Proof of testing 1a2b3c4, review too\n| Check | Result |\n|---|---|"],
            Review: "no",
            Proof: "yes"),
        new(
            Comments: ["Review of 9999999\n| criterion | Result |\n|---|---|\nproof of testing"],
            Review: "old",
            Proof: "old"),
        new(Comments: ["Fix pass of the review clean on 1a2b3c4"], Review: "no", Proof: "no"),
        new(
            Comments: [.. Enumerable.Repeat("Nice soup", MockGh.PageSize), $"Proof of testing {Short}"],
            Review: "no",
            Proof: "yes"),
    ];

    private static readonly AuthorCase[] AuthorCases =
    [
        new(Author: "MEMBER", Proof: "yes"),
        new(Author: "COLLABORATOR", Proof: "yes"),
        new(Author: "CONTRIBUTOR", Proof: "no"),
        new(Author: "NONE", Proof: "no"),
    ];

    [Fact]
    public void Assert_the_checks_of_each_pull_request_are_summed_up()
    {
        ListPullRequests(NumberCases(ChecksCases)
            .Select(pull => Pull(pull.PullNumber, SoupTitle, commit: BuildCommit(pull.PullNumber)))
            .ToArray());
        foreach ((int number, ChecksCase checks) in NumberCases(ChecksCases))
        {
            AnswerPullRequest(number, mergeable: checks.Mergeable);
            AnswerChecks(new { check_runs = checks.Runs }, checks.Statuses, commit: BuildCommit(number));
        }

        ProgramRun run = RunScript();

        Assert.Equal(
            string.Concat(NumberCases(ChecksCases).Select(pull => BuildLine(pull.PullNumber) with
            {
                Mergeable = pull.Case.MergeableWord,
                Checks = pull.Case.Checks,
            })),
            run.Output);
    }

    [Fact]
    public void Assert_review_and_proof_are_read_from_the_comments()
    {
        ListNumberedPullRequests(CommentsCases.Length);
        foreach ((int number, CommentsCase read) in NumberCases(CommentsCases))
        {
            AnswerPullRequest(number, mergeable: true, read.Comments);
        }

        ProgramRun run = RunScript();

        Assert.Equal(
            string.Concat(NumberCases(CommentsCases).Select(pull => BuildLine(pull.PullNumber) with
            {
                Review = pull.Case.Review,
                Proof = pull.Case.Proof,
            })),
            run.Output);
    }

    [Fact]
    public void Assert_only_comments_of_trusted_authors_count()
    {
        AnswerNumberedPullRequests(AuthorCases.Length);
        foreach ((int number, AuthorCase comment) in NumberCases(AuthorCases))
        {
            _comments.Add(pullNumber: number, body: $"Proof of testing {Short}", authorAssociation: comment.Author);
        }

        ProgramRun run = RunScript();

        Assert.Equal(
            string.Concat(NumberCases(AuthorCases)
                .Select(pull => BuildLine(pull.PullNumber) with { Proof = pull.Case.Proof })),
            run.Output);
    }

    [Fact]
    public void Assert_a_title_is_cut_between_characters_and_holds_no_control_characters()
    {
        ListPullRequests(
            Pull(number: 4, "Soup\u001b[2J\r\n\u202e" + new string('a', 100)),
            Pull(number: 9, new string('a', 79) + "\U0001F372 soup"));
        AnswerPullRequest(number: 4, mergeable: true);
        AnswerPullRequest(number: 9, mergeable: true);

        ProgramRun run = RunScript();

        Assert.Equal(
            string.Concat(
                BuildLine(4) with { Title = "Soup[2J" + new string('a', 73) },
                BuildLine(9) with { Title = new string('a', 79) }),
            run.Output);
    }

    private static IEnumerable<NumberedCase<TCase>> NumberCases<TCase>(TCase[] cases) =>
        cases.Select((item, index) => new NumberedCase<TCase>(PullNumber: index + 1, Case: item));

    private static string BuildCommit(int number) => $"{number:x40}";

    private static object BuildRun(string status, string? conclusion) => new { status, conclusion };

    private static object BuildStatus(string state) => new { state };

    private static ListedLine BuildLine(int number) => new(number);

    private sealed record ChecksCase(object[] Runs, object[] Statuses, string Checks)
    {
        public bool? Mergeable { get; init; } = true;

        public string MergeableWord { get; init; } = "yes";
    }

    private sealed record CommentsCase(string[] Comments, string Review, string Proof);

    private sealed record AuthorCase(string Author, string Proof);

    private sealed record NumberedCase<TCase>(int PullNumber, TCase Case);

    private sealed record ListedLine(int Number)
    {
        public string Mergeable { get; init; } = "yes";

        public string Checks { get; init; } = "none";

        public string Review { get; init; } = "no";

        public string Proof { get; init; } = "no";

        public string Title { get; init; } = SoupTitle;

        public override string ToString() =>
            $"#{Number} mergeable:{Mergeable} checks:{Checks} review:{Review} proof:{Proof} {Title}\n";
    }
}
