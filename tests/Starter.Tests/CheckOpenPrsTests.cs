using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Starter.Tests;

public sealed class CheckOpenPrsTests : IDisposable
{
    private const string Repository = "acme/menu";

    private const string ToolFile = "check-open-prs/CheckOpenPrs.cs";

    private const string CheckFile = ".githooks/check";

    private const string CheckThatRefusesInput = "typed=$(timeout 10 cat) && [ -z \"$typed\" ]\n";

    private const string FileThatFailsTheCheck = "burnt";

    private const string Menu = "menu.txt";

    private const string Dessert = "cr\u00e8me br\u00fbl\u00e9e.txt";

    private const string Check = $"""
        if [ -f {FileThatFailsTheCheck} ]; then
            i=1
            while [ $i -le 20 ]; do echo "step $i"; i=$((i+1)); done
            exit 1
        fi

        """;

    // Gives up after 30 seconds, so that a check never hangs a test run.
    private const string WaitUntil = """
        wait_until() {
            tries=0
            until "$@"; do tries=$((tries+1)); [ $tries -lt 300 ] || return 1; sleep 0.1; done
        }
        """;

    private static readonly JsonSerializerOptions GitHubNames =
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    private readonly string _clone;

    // Checks leave files here to tell the other checks and the test what they did.
    private readonly string _sync;

    private readonly MockGh _gh;

    private readonly List<ListedPull> _pulls = [];

    public CheckOpenPrsTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock gh is a shell script.");
        _gh = new MockGh(Path.Combine(_folder, "bin"));
        _gh.CreateFolderAndWriteScript();
        string origin = Path.Combine(_folder, "acme", "menu.git");
        _clone = Path.Combine(_folder, "clone");
        _sync = Directory.CreateDirectory(Path.Combine(_folder, "sync")).FullName;
        RunGit(_folder, "init", "-q", "--bare", "-b", "main", origin);
        RunGit(_folder, "clone", "-q", origin, _clone);
        RunGit(_clone, "checkout", "-q", "-b", "main");
        Commit(file: CheckFile, content: Check);
        Commit(Menu, "soup\n");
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
    public void Assert_passing_pull_requests_give_one_line()
    {
        OpenPullRequest(number: 4, "bread.txt", "rye\n");
        OpenPullRequest(number: 9, "pie.txt", "apple\n");
        ChangeMain("drinks.txt", "tea\n");

        ProgramRun run = RunScript();

        Assert.Equal($"Checked 2 of the open pull requests against main {ReadMain()}: all pass.\n", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_conflict_names_the_files()
    {
        OpenPullRequest(number: 4, Menu, "stew\n");
        ChangeMain(Menu, "salad\n");

        ProgramRun run = RunScript();

        Assert.Contains($"#4 conflicts with main: {Menu}\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_conflict_in_a_file_with_accents_stays_readable()
    {
        OpenPullRequest(number: 4, Dessert, "vanilla\n");
        ChangeMain(Dessert, "coffee\n");

        ProgramRun run = RunScript();

        Assert.Contains($"#4 conflicts with main: {Dessert}\n", run.Output);
    }

    [Fact]
    public void Assert_a_failing_check_shows_its_end_and_the_next_one_is_still_checked()
    {
        OpenPullRequest(number: 4, FileThatFailsTheCheck, "");
        OpenPullRequest(number: 9, Menu, "stew\n");
        ChangeMain(Menu, "salad\n");

        ProgramRun run = RunScript();

        string[] lines = run.Output.Split('\n');
        string log = lines[0].Split("all output in ")[1].TrimEnd(':');
        Assert.StartsWith("#4 fails the check with main, all output in ", lines[0]);
        Assert.Equal("step 6", lines[1]);
        Assert.Equal("step 20", lines[15]);
        Assert.StartsWith("#9 conflicts", lines[16]);
        Assert.EndsWith(": 2 failed.", lines[17]);
        Assert.StartsWith("step 1\n", File.ReadAllText(log));
        Directory.Delete(Path.Combine(log, ".."), recursive: true);
    }

    [Theory]
    [InlineData("stranger/menu")]
    [InlineData(null)]
    public void Assert_a_fork_is_never_run(string? headRepository)
    {
        OpenPullRequest(number: 4, FileThatFailsTheCheck, "", headRepository: headRepository);

        ProgramRun run = RunScript();

        Assert.Equal(
            $"#4 skipped: from a fork\nChecked 0 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_draft_is_not_checked()
    {
        OpenPullRequest(number: 4, FileThatFailsTheCheck, "", isDraft: true);

        ProgramRun run = RunScript();

        Assert.StartsWith("Checked 0 ", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_the_checkout_stays_as_it_was()
    {
        OpenPullRequest(number: 4, "bread.txt", "rye\n");
        OpenPullRequest(number: 9, Menu, "stew\n");
        ChangeMain(Menu, "salad\n");
        File.WriteAllText(Path.Combine(_clone, "note.txt"), "not committed");
        string before = DescribeCheckout();

        RunScript();

        Assert.Equal(before, DescribeCheckout());
    }

    [Fact]
    public void Assert_a_pull_request_that_cannot_be_fetched_never_passes()
    {
        ListPullRequest(number: 4, isDraft: false, Repository);

        ProgramRun run = RunScript();

        Assert.StartsWith("#4 could not be fetched: ", run.Output);
        Assert.EndsWith(": 1 failed.\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_pull_request_on_the_second_page_is_checked()
    {
        ListPullRequest(number: 101, isDraft: false, Repository);
        AnswerList(page: 2, _pulls);
        ListedPull draft = _pulls[0] with { Number = 4, Draft = true };
        AnswerList(page: 1, Enumerable.Repeat(draft, 100));

        ProgramRun run = RunScript(answersList: false);

        Assert.StartsWith("#101 could not be fetched: ", run.Output);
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
        AnswerList(page: 1, _pulls);
        ProcessStartInfo start = ToolLauncher.PrepareStartWithTypedInput(toolFile: ToolFile, workingFolder: _clone);
        _gh.PutFirstOnPath(start);

        ProgramRun run = ProgramRun.Start(start);

        Assert.EndsWith(": all pass.\n", run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_checks_run_side_by_side_and_their_lines_keep_the_order_of_the_list()
    {
        ChangeMain(
            file: CheckFile,
            content: $$"""
                {{WaitUntil}}
                if [ -f soup ]; then
                    wait_until [ -f "{{_sync}}/pie" ] && sleep 2 && echo "saw the pie"
                    exit 1
                fi
                : > "{{_sync}}/pie"
                echo served
                exit 1

                """);
        OpenPullRequest(number: 4, file: "soup", content: "");
        OpenPullRequest(number: 9, file: "pie", content: "");

        ProgramRun run = RunScriptOnProcessors(2);

        Match report = Regex.Match(
            run.Output,
            "^#4 fails the check with main, all output in (.+):\nsaw the pie\n"
            + "#9 fails the check with main, all output in .+:\nserved\n"
            + $"Checked 2 of the open pull requests against main {ReadMain()}: 2 failed\\.\n$");
        Assert.True(report.Success, run.Output);
        Directory.Delete(Path.Combine(report.Groups[1].Value, ".."), recursive: true);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(16, 8)]
    public void Assert_as_many_checks_run_at_once_as_processors_and_never_more_than_eight(int processors, int most)
    {
        ChangeMain(
            file: CheckFile,
            content: $$"""
                {{WaitUntil}}
                all_started() { [ $(ls "{{_sync}}/started" | wc -l) -ge {{most}} ]; }
                mkdir -p "{{_sync}}/started" "{{_sync}}/running"
                : > "{{_sync}}/started/$$"
                : > "{{_sync}}/running/$$"
                wait_until all_started || exit 1
                sleep 2
                count=$(ls "{{_sync}}/running" | wc -l)
                rm "{{_sync}}/running/$$"
                [ $count -le {{most}} ]

                """);
        OpenPullRequests(most + 1);

        ProgramRun run = RunScriptOnProcessors(processors);

        Assert.Equal(
            $"Checked {most + 1} of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
    }

    [Fact]
    public void Assert_a_worktree_that_cannot_be_removed_stops_the_run()
    {
        ChangeMain(
            file: CheckFile,
            content: $$"""
                {{WaitUntil}}
                if [ -f burnt ]; then echo burnt; exit 1; fi
                if [ -f locked ]; then
                    wait_until [ -f "{{_sync}}/simmering" ] && pwd > "{{_sync}}/locked" && git worktree lock .
                    exit
                fi
                if [ -f simmering ]; then : > "{{_sync}}/simmering"; sleep 3; exit; fi
                : > "{{_sync}}/waiting"

                """);
        OpenPullRequest(number: 2, file: "burnt", content: "");
        OpenPullRequest(number: 4, file: "locked", content: "");
        OpenPullRequest(number: 9, file: "simmering", content: "");
        OpenPullRequest(number: 12, file: "waiting", content: "");

        ProgramRun run = RunScriptOnProcessors(2);

        Assert.Matches(
            "^#2 fails the check with main, all output in .+:\nburnt\ngit failed: .+\n$",
            run.Output);
        Assert.Equal(1, run.ExitCode);
        Assert.False(File.Exists(Path.Combine(_sync, "waiting")));
        Assert.DoesNotContain("tree-9", RunGit(_clone, "worktree", "list"));
        string lockedTree = File.ReadAllText(Path.Combine(_sync, "locked")).TrimEnd('\n');
        Directory.Delete(Path.Combine(lockedTree, ".."), recursive: true);
    }

    private void OpenPullRequests(int count) =>
        Enumerable.Range(1, count)
            .ToList()
            .ForEach(number => OpenPullRequest(number, file: $"dish-{number}.txt", content: "soup\n"));

    private void OpenPullRequest(
        int number,
        string file,
        string content,
        bool isDraft = false,
        string? headRepository = Repository)
    {
        RunGit(_clone, "checkout", "-q", "-b", $"pull-{number}", "main");
        Commit(file, content);
        RunGit(_clone, "push", "-q", "origin", $"HEAD:refs/pull/{number}/head");
        RunGit(_clone, "checkout", "-q", "main");
        ListPullRequest(number, isDraft, headRepository);
    }

    private void ListPullRequest(int number, bool isDraft, string? headRepository)
    {
        ListedRepository? head = headRepository is null ? null : new ListedRepository(headRepository);
        _pulls.Add(new ListedPull(
            number,
            isDraft,
            new ListedBranch(head),
            new ListedBranch(new ListedRepository(Repository))));
    }

    private void AnswerList(int page, IEnumerable<ListedPull> pulls) =>
        _gh.Answer(
            $"repos/{Repository}/pulls?state=open&per_page=100&page={page}",
            JsonSerializer.Serialize(pulls, GitHubNames));

    private void ChangeMain(string file, string content)
    {
        Commit(file, content);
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

    private string ReadMain() => RunGit(_clone, "rev-parse", "main")[..7];

    private string DescribeCheckout() =>
        RunGit(_clone, "for-each-ref", "refs/heads")
        + RunGit(_clone, "symbolic-ref", "HEAD")
        + RunGit(_clone, "status", "--porcelain")
        + RunGit(_clone, "worktree", "list");

    private static string RunGit(string folder, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo(
            "git",
            ["-c", "user.name=Cook", "-c", "user.email=cook@localhost", "-c", "commit.gpgsign=false", .. arguments])
        {
            WorkingDirectory = folder,
        };
        ProgramRun run = ProgramRun.Start(start);
        Assert.True(run.ExitCode == 0, run.Errors);
        return run.Output;
    }

    private ProgramRun RunScript(bool answersList = true)
    {
        if (answersList)
        {
            AnswerList(page: 1, _pulls);
        }

        return ProgramRun.Start(PrepareRun());
    }

    private ProgramRun RunScriptOnProcessors(int processors)
    {
        AnswerList(page: 1, _pulls);
        ProcessStartInfo start = PrepareRun();
        start.Environment["DOTNET_PROCESSOR_COUNT"] = processors.ToString(CultureInfo.InvariantCulture);
        return ProgramRun.Start(start);
    }

    private ProcessStartInfo PrepareRun()
    {
        ProcessStartInfo start = ToolLauncher.PrepareStart(toolFile: ToolFile, workingFolder: _clone);
        _gh.PutFirstOnPath(start);
        return start;
    }

    private sealed record ListedRepository(string FullName);

    private sealed record ListedBranch(ListedRepository? Repo);

    private sealed record ListedPull(int Number, bool Draft, ListedBranch Head, ListedBranch Base);
}
