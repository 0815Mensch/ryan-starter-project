using System.Diagnostics;
using static Starter.Tests.GitCommand;

namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests : IDisposable
{
    private const string Repository = "acme/menu";

    private const string ToolFile = "check-open-prs/CheckOpenPrs.cs";

    private const string CheckFile = ".githooks/check";

    private const string CheckThatRefusesInput = "typed=$(timeout 10 cat) && [ -z \"$typed\" ]\n";

    private const string FileThatFailsTheCheck = "burnt";

    private const string Menu = "menu.txt";

    private const string Dessert = "cr\u00e8me br\u00fbl\u00e9e.txt";

    private const string UnknownCommit = "1111111";

    private const int ShortCommitLength = 7;

    private const string Check = $"""
        if [ -f {FileThatFailsTheCheck} ]; then
            i=1
            while [ $i -le 20 ]; do echo "step $i"; i=$((i+1)); done
            exit 1
        fi

        """;

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private readonly string _clone;

    private readonly string _temporary;
    private readonly string _markers;

    private readonly MockGh _gh;

    private readonly MockComments _comments;

    private readonly MockPulls _pulls;

    public CheckOpenPrsTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock gh is a shell script.");
        _gh = new MockGh(Path.Combine(_folder, "bin"));
        _gh.CreateFolderAndWriteScript();
        _comments = new MockComments(_gh, $"repos/{Repository}");
        _pulls = new MockPulls(_gh, Repository);
        string origin = Path.Combine(_folder, "acme", "menu.git");
        _clone = Path.Combine(_folder, "clone");
        _temporary = Directory.CreateDirectory(Path.Combine(_folder, "temporary")).FullName;
        _markers = Directory.CreateDirectory(Path.Combine(_folder, "markers")).FullName;
        RunGit(_folder, "init", "-q", "--bare", "-b", "main", origin);
        RunGit(_folder, "clone", "-q", origin, _clone);
        RunGit(_clone, "checkout", "-q", "-b", "main");
        Commit(file: CheckFile, content: Check);
        Commit(file: Menu, content: "soup\n");
        RunGit(_clone, "push", "-q", "origin", "main");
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
    public void Assert_passing_pull_requests_give_one_line_each()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        OpenPullRequest(number: 9, file: "pie.txt", content: "apple\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");

        ProgramRun run = RunScript();

        Assert.Equal(
            $"#4 {ReadShortHead(4)} check:passed review:no proof:no\n"
            + $"#9 {ReadShortHead(9)} check:passed review:no proof:no\n"
            + $"Checked 2 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_the_commit_named_is_the_one_checked()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        RunGit(_clone, "checkout", "-q", "pull-4");
        Commit(file: FileThatFailsTheCheck, content: "");
        RunGit(_clone, "push", "-q", "origin", "HEAD:refs/pull/4/head");
        RunGit(_clone, "checkout", "-q", "main");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:failed", run.Output);
    }

    [Fact]
    public void Assert_a_failing_comment_read_stops_before_the_check_runs()
    {
        string marker = Path.Combine(_folder, "check-ran");
        ChangeMain(file: CheckFile, content: $"touch '{marker}'\n");
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        OpenPullRequest(number: 9, file: "pie.txt", content: "apple\n");
        _comments.RemoveAnswer(pullNumber: 4);

        ProgramRun run = RunScript();

        Assert.StartsWith("gh failed: ", run.Output);
        Assert.False(File.Exists(marker));
        Assert.DoesNotContain("#9", run.Output);
        Assert.Empty(Directory.EnumerateDirectories(_temporary, "check-open-prs-*"));
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_review_and_a_proof_naming_the_head_commit_are_found()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _comments.Add(pullNumber: 4, body: MockComments.CreateReview(ReadShortHead(4)), authorAssociation: "MEMBER");
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(ReadShortHead(4)), authorAssociation: "OWNER");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:yes proof:yes\n", run.Output);
    }

    [Fact]
    public void Assert_a_comment_from_someone_else_does_not_count()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        string proof = MockComments.CreateProof(ReadShortHead(4));
        _comments.Add(pullNumber: 4, body: proof, authorAssociation: "CONTRIBUTOR");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:no\n", run.Output);
    }

    [Fact]
    public void Assert_a_comment_naming_another_commit_does_not_count()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(UnknownCommit), authorAssociation: "MEMBER");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:no\n", run.Output);
    }

    [Fact]
    public void Assert_a_proof_on_a_later_page_of_comments_counts()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _comments.FillFirstPage(pullNumber: 4);
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(ReadShortHead(4)), authorAssociation: "OWNER");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:yes\n", run.Output);
    }

    [Fact]
    public void Assert_a_conflict_names_the_files()
    {
        OpenPullRequest(number: 4, file: Menu, content: "stew\n");
        ChangeMain(file: Menu, content: "salad\n");
        string head = ReadShortHead(4);

        ProgramRun run = RunScript();

        Assert.Contains($"#4 {head} check:failed review:no proof:no conflicts with main: {Menu}\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_conflict_in_a_file_with_accents_stays_readable()
    {
        OpenPullRequest(number: 4, file: Dessert, content: "vanilla\n");
        ChangeMain(file: Dessert, content: "coffee\n");
        string head = ReadShortHead(4);

        ProgramRun run = RunScript();

        Assert.Contains($"#4 {head} check:failed review:no proof:no conflicts with main: {Dessert}\n", run.Output);
    }

    [Fact]
    public void Assert_a_failing_check_shows_its_end_and_the_next_one_is_still_checked()
    {
        OpenPullRequest(number: 4, file: FileThatFailsTheCheck, content: "");
        OpenPullRequest(number: 9, file: Menu, content: "stew\n");
        ChangeMain(file: Menu, content: "salad\n");

        ProgramRun run = RunScript();

        string[] lines = run.Output.Split('\n');
        string log = lines[0].Split("all output in ")[1].TrimEnd(':');
        Assert.StartsWith($"#4 {ReadShortHead(4)} check:failed review:no proof:no fails the check", lines[0]);
        Assert.Equal("step 6", lines[1]);
        Assert.Equal("step 20", lines[15]);
        Assert.StartsWith($"#9 {ReadShortHead(9)} check:failed review:no proof:no conflicts", lines[16]);
        Assert.EndsWith(": 2 failed.", lines[17]);
        Assert.StartsWith("step 1\n", File.ReadAllText(log));
        Directory.Delete(Path.Combine(log, ".."), recursive: true);
    }

    [Theory]
    [InlineData("stranger/menu")]
    [InlineData(null)]
    public void Assert_a_fork_is_never_run(string? headRepository)
    {
        OpenPullRequest(number: 4, file: FileThatFailsTheCheck, content: "", headRepository: headRepository);

        ProgramRun run = RunScript();

        Assert.Equal(
            $"#4 skipped: from a fork\nChecked 0 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_draft_is_not_checked()
    {
        OpenPullRequest(number: 4, file: FileThatFailsTheCheck, content: "", isDraft: true);

        ProgramRun run = RunScript();

        Assert.StartsWith("Checked 0 ", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_the_checkout_stays_as_it_was()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        OpenPullRequest(number: 9, file: Menu, content: "stew\n");
        ChangeMain(file: Menu, content: "salad\n");
        File.WriteAllText(Path.Combine(_clone, "note.txt"), "not committed");
        string before = DescribeCheckout();

        RunScript();

        Assert.Equal(before, DescribeCheckout());
    }

    [Fact]
    public void Assert_a_pull_request_that_cannot_be_fetched_never_passes()
    {
        ListUnfetchablePullRequest(number: 4);

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {UnknownCommit} check:failed review:no proof:no could not be fetched: ", run.Output);
        Assert.EndsWith(": 1 failed.\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_pull_request_on_the_second_page_is_checked()
    {
        ListUnfetchablePullRequest(number: 101);
        _pulls.Answer(page: 2, _pulls.All);
        _pulls.Answer(page: 1, Enumerable.Repeat(_pulls.First with { Number = 4, Draft = true }, MockGh.PageSize));

        ProgramRun run = RunScript(answersList: false);

        Assert.StartsWith($"#101 {UnknownCommit} check:failed review:no proof:no could not be fetched: ", run.Output);
    }

    [Fact]
    public void Assert_an_unreachable_origin_gives_one_line_and_exit_code_1()
    {
        RunGit(_clone, "remote", "set-url", "origin", Path.Combine(_folder, "gone", "menu.git"));

        ProgramRun run = RunScript();

        Assert.StartsWith("git failed: ", run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failing_gh_gives_one_line_and_exit_code_1()
    {
        ProgramRun run = RunScript(answersList: false);

        Assert.StartsWith("gh failed: ", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_check_that_asks_for_input_gets_none()
    {
        ChangeMain(file: CheckFile, content: CheckThatRefusesInput);
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _pulls.Answer(page: 1, _pulls.All);
        ProcessStartInfo start = ToolLauncher.PrepareStartWithTypedInput(toolFile: ToolFile, workingFolder: _clone);
        _gh.PutFirstOnPath(start);

        ProgramRun run = ProgramRun.Start(start);

        Assert.EndsWith(": all pass.\n", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    private void OpenPullRequest(
        int number,
        string file,
        string content,
        bool isDraft = false,
        string? headRepository = Repository)
    {
        RunGit(_clone, "checkout", "-q", "-b", $"pull-{number}", "main");
        Commit(file: file, content: content);
        RunGit(_clone, "push", "-q", "origin", $"HEAD:refs/pull/{number}/head");
        string sha = RunGit(_clone, "rev-parse", "HEAD").Trim();
        RunGit(_clone, "checkout", "-q", "main");
        _pulls.Add(number: number, isDraft: isDraft, headRepository: headRepository, sha: sha);
        _comments.Answer(number);
    }

    private void ListUnfetchablePullRequest(int number)
    {
        _pulls.Add(number: number, isDraft: false, headRepository: Repository, sha: UnknownCommit);
        _comments.Answer(number);
    }

    private void ChangeMain(string file, string content)
    {
        Commit(file: file, content: content);
        RunGit(_clone, "push", "-q", "origin", "main");
    }

    private void Commit(string file, string content)
    {
        string path = Path.Combine(_clone, file);
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, content.ReplaceLineEndings("\n"));
        RunGit(_clone, "add", file);
        RunGit(_clone, "commit", "-q", "-m", file);
    }

    private string ReadMain() => RunGit(_clone, "rev-parse", "main")[..ShortCommitLength];

    private string ReadShortHead(int number) => RunGit(_clone, "rev-parse", $"pull-{number}")[..ShortCommitLength];

    private string DescribeCheckout() =>
        RunGit(_clone, "for-each-ref", "refs/heads")
        + RunGit(_clone, "symbolic-ref", "HEAD")
        + RunGit(_clone, "status", "--porcelain")
        + RunGit(_clone, "worktree", "list");

    private ProgramRun RunScript()
    {
        _pulls.Answer(page: 1, _pulls.All);
        return RunScript(answersList: false);
    }

    private ProgramRun RunScript(bool answersList = true)
    {
        if (answersList)
        {
            AnswerList(page: 1, _pulls);
        }

        return ProgramRun.Start(PrepareRun());
    }

    private ProcessStartInfo PrepareRun()
    {
        ProcessStartInfo start = ToolLauncher.PrepareStart(toolFile: ToolFile, workingFolder: _clone);
        _gh.PutFirstOnPath(start);
        start.Environment["TMPDIR"] = _temporary;
        return start;
    }
}
