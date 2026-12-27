using System.Diagnostics;
using System.Text.Json;

namespace Starter.Tests;

public sealed class PrStatusTests : IDisposable
{
    private const string Repository = "repos/acme/menu";

    private const string ToolFile = "pr-status/PrStatus.cs";

    private const string Commit = "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d";

    private const string Short = "1a2b3c4";

    private const string Table = "| Criterion | Result |\n|---|---|\n| 1 | proven |";

    private const int ReadAtOnce = 8;

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private readonly MockGh _gh;

    public PrStatusTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock gh is a shell script.");
        _gh = new MockGh(Path.Combine(_folder, "bin"));
        _gh.CreateFolderAndWriteScript();
        RunGit("init", "-q");
        RunGit("remote", "add", "origin", "git@github.com:acme/menu.git");
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Assert_every_open_pull_request_gets_one_line_with_all_columns()
    {
        ListPullRequests(Pull(number: 4, "Add soup"), Pull(number: 9, "Add pie", isDraft: true));
        AnswerPullRequest(
            number: 4,
            mergeable: true,
            $"Combined review on {Short}\n{Table}",
            $"Proof of testing, {Short}");
        AnswerPullRequest(number: 9, mergeable: false);

        ProgramRun run = RunScript();

        Assert.Equal(
            "#4 mergeable:yes checks:none review:yes proof:yes Add soup\n"
            + "#9 draft mergeable:no checks:none review:no proof:no Add pie\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Theory]
    [InlineData("completed", "success", "passed")]
    [InlineData("completed", "skipped", "passed")]
    [InlineData("completed", "failure", "failed")]
    [InlineData("completed", "timed_out", "failed")]
    [InlineData("in_progress", null, "running")]
    public void Assert_a_check_run_is_summed_up(string status, string? conclusion, string expected)
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: null);
        AnswerChecks(new { check_runs = new[] { new { status, conclusion } } }, statuses: []);

        ProgramRun run = RunScript();

        Assert.Contains($"mergeable:unknown checks:{expected} ", run.Output);
    }

    [Theory]
    [InlineData("success", "passed")]
    [InlineData("pending", "running")]
    [InlineData("error", "failed")]
    public void Assert_a_commit_status_counts_as_a_check(string state, string expected)
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: true);
        AnswerChecks(new { check_runs = Array.Empty<object>() }, statuses: [new { state }]);

        ProgramRun run = RunScript();

        Assert.Contains($"checks:{expected} ", run.Output);
    }

    [Fact]
    public void Assert_the_worst_of_several_checks_is_named()
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: true);
        object[] runs =
        [
            new { status = "completed", conclusion = "success" },
            new { status = "completed", conclusion = "failure" },
            new { status = "queued", conclusion = (string?)null },
        ];
        AnswerChecks(new { check_runs = runs }, statuses: [new { state = "pending" }]);

        ProgramRun run = RunScript();

        Assert.Contains("checks:failed ", run.Output);
    }

    [Theory]
    [InlineData("**Review** on 1a2b3c4\n| # | Result |\n|---|---|\n| 1 | ok |\n**Proof of testing**", "yes", "yes")]
    [InlineData("review of 1a2b3c4\n| Number | Result |\n| :-- | --- |\n| 1 | ok |", "yes", "no")]
    [InlineData("Proof of testing 1a2b3c4, review too\n| Check | Result |\n|---|---|", "no", "yes")]
    [InlineData("Review of 9999999\n| criterion | Result |\n|---|---|\nproof of testing", "old", "old")]
    [InlineData("Fix pass of the review clean on 1a2b3c4", "no", "no")]
    public void Assert_review_and_proof_are_read_from_the_comments(string body, string review, string proof)
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: true, body);

        ProgramRun run = RunScript();

        Assert.Contains($"review:{review} proof:{proof} ", run.Output);
    }

    [Fact]
    public void Assert_a_comment_on_the_second_page_counts()
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: true, [.. Enumerable.Repeat("Nice soup", 100)]);
        AnswerComments(number: 4, page: 2, "OWNER", $"Proof of testing {Short}");

        ProgramRun run = RunScript();

        Assert.Contains("proof:yes", run.Output);
    }

    [Theory]
    [InlineData("MEMBER", "yes")]
    [InlineData("COLLABORATOR", "yes")]
    [InlineData("CONTRIBUTOR", "no")]
    [InlineData("NONE", "no")]
    public void Assert_only_comments_of_trusted_authors_count(string author, string expected)
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: true);
        AnswerComments(number: 4, page: 1, author, $"Proof of testing {Short}");

        ProgramRun run = RunScript();

        Assert.Contains($"proof:{expected} ", run.Output);
    }

    [Fact]
    public void Assert_a_title_is_cut_and_holds_no_control_characters()
    {
        ListPullRequests(Pull(number: 4, "Soup\u001b[2J\r\n\u202e" + new string('a', 100)));
        AnswerPullRequest(number: 4, mergeable: true);

        ProgramRun run = RunScript();

        Assert.EndsWith(" proof:no Soup[2J" + new string('a', 73) + "\n", run.Output);
    }

    [Fact]
    public void Assert_no_open_pull_request_is_said_in_one_line()
    {
        ListPullRequests();

        ProgramRun run = RunScript();

        Assert.Equal("No open pull request in acme/menu.\n", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failing_gh_gives_one_line_and_exit_code_1()
    {
        ListPullRequests(Pull(number: 4, "Add soup"), Pull(number: 9, "Add pie"));
        AnswerPullRequest(number: 4, mergeable: true);

        ProgramRun run = RunScript();

        Assert.Equal($"gh failed: gh: Not Found: {Repository}/issues/9/comments?per_page=100&page=1\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_pull_requests_are_read_side_by_side_and_listed_in_their_order()
    {
        ListPullRequests(Pull(number: 4, "Add soup"), Pull(number: 9, "Add pie"));
        AnswerPullRequest(number: 4, mergeable: true);
        AnswerPullRequest(number: 9, mergeable: false);
        _gh.HoldUntilAsked(BuildCommentsPath(number: 4, page: 1), BuildCommentsPath(number: 9, page: 1));

        ProgramRun run = RunScript();

        Assert.Equal(
            "#4 mergeable:yes checks:none review:no proof:no Add soup\n"
            + "#9 mergeable:no checks:none review:no proof:no Add pie\n",
            run.Output);
    }

    [Fact]
    public void Assert_the_failure_of_the_first_pull_request_in_the_list_is_named()
    {
        ListPullRequests(Pull(number: 4, "Add soup"), Pull(number: 9, "Add pie"));
        _gh.HoldUntilAsked(BuildCommentsPath(number: 4, page: 1), BuildCommentsPath(number: 9, page: 1));

        ProgramRun run = RunScript();

        Assert.Equal($"gh failed: gh: Not Found: {BuildCommentsPath(number: 4, page: 1)}\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_eight_pull_requests_are_read_at_once_and_no_more()
    {
        AnswerNumberedPullRequests(ReadAtOnce + 1);
        HoldTheFirstEightUntilAllAreAsked();

        ProgramRun run = RunScript();

        Assert.Equal(ReadAtOnce + 1, run.Output.Count(character => character == '\n'));
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_an_https_origin_names_the_repository_too()
    {
        RunGit("remote", "set-url", "origin", "https://github.com/acme/menu");
        ListPullRequests();

        ProgramRun run = RunScript();

        Assert.Equal("No open pull request in acme/menu.\n", run.Output);
    }

    [Fact]
    public void Assert_a_failing_git_gives_one_line_and_exit_code_1()
    {
        ProcessStartInfo start = PrepareRun();
        start.Environment["GIT_DIR"] = Path.Combine(_folder, "no\nrepository");

        ProgramRun run = ProgramRun.Start(start);

        Assert.StartsWith("git failed: ", run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_the_cut_of_a_title_keeps_an_emoji_whole()
    {
        ListPullRequests(Pull(number: 4, new string('a', 79) + "\U0001F372 soup"));
        AnswerPullRequest(number: 4, mergeable: true);

        ProgramRun run = RunScript();

        Assert.EndsWith(" proof:no " + new string('a', 79) + "\n", run.Output);
    }

    private static object Pull(int number, string title, bool isDraft = false) =>
        new { number, title, draft = isDraft, head = new { sha = Commit } };

    private void ListPullRequests(params object[] pulls) =>
        _gh.Answer($"{Repository}/pulls?state=open&per_page=100&page=1", JsonSerializer.Serialize(pulls));

    private void AnswerPullRequest(int number, bool? mergeable, params string[] comments)
    {
        _gh.Answer($"{Repository}/pulls/{number}", JsonSerializer.Serialize(new { mergeable }));
        AnswerChecks(new { check_runs = Array.Empty<object>() }, statuses: []);
        AnswerComments(number, page: 1, "OWNER", comments);
    }

    private void AnswerChecks(object checkRuns, object[] statuses)
    {
        string path = $"{Repository}/commits/{Commit}";
        _gh.Answer($"{path}/check-runs?per_page=100&page=1", JsonSerializer.Serialize(checkRuns));
        _gh.Answer($"{path}/status?per_page=100&page=1", JsonSerializer.Serialize(new { statuses }));
    }

    private void AnswerComments(int number, int page, string author, params string[] comments) =>
        _gh.Answer(
            BuildCommentsPath(number, page),
            JsonSerializer.Serialize(comments.Select(body => new { author_association = author, body })));

    private static string BuildCommentsPath(int number, int page) =>
        $"{Repository}/issues/{number}/comments?per_page=100&page={page}";

    private void AnswerNumberedPullRequests(int count)
    {
        List<int> numbers = Enumerable.Range(1, count).ToList();
        ListPullRequests(numbers.Select(number => Pull(number, "Add soup")).ToArray());
        numbers.ForEach(number => AnswerPullRequest(number, mergeable: true));
    }

    // Only the first can finish before the ninth is asked, and it waits for the other seven to be asked.
    private void HoldTheFirstEightUntilAllAreAsked()
    {
        List<string> paths = Enumerable.Range(1, ReadAtOnce + 1)
            .Select(number => BuildCommentsPath(number, page: 1))
            .ToList();
        string[] firstEight = paths.Take(ReadAtOnce).ToArray();
        string ninth = paths[ReadAtOnce];
        _gh.HoldUntilAsked(firstEight[0], firstEight);
        _gh.FailWhenAsked(firstEight[0], ninth);
        firstEight.Skip(1).ToList().ForEach(path => _gh.HoldUntilAsked(path, ninth));
    }

    private void RunGit(params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = _folder });
        Assert.True(run.ExitCode == 0, run.Errors);
    }

    private ProgramRun RunScript() => ProgramRun.Start(PrepareRun());

    private ProcessStartInfo PrepareRun()
    {
        ProcessStartInfo start = ToolLauncher.PrepareStart(toolFile: ToolFile, workingFolder: _folder);
        _gh.PutFirstOnPath(start);
        return start;
    }
}
