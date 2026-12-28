using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using static Starter.Tests.GitCommand;

namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests
{
    private const int TenthsOfASecondToWait = 300;

    private const int SecondsACheckLingers = 2;

    private const int OneProcessor = 1;

    private const int OneCheckAtOnce = 1;

    private const int ProcessorsBeyondTheLimit = 16;

    private const int MostChecksAtOnce = 8;

    private const string CheckThatBlocksItsLog = """
        mkdir ../2.log
        exit 1

        """;

    private static readonly string WaitUntil = $$"""
        wait_until() {
            tries=0
            until "$@"; do tries=$((tries+1)); [ $tries -lt {{TenthsOfASecondToWait}} ] || return 1; sleep 0.1; done
        }
        """;

    private string CheckThatEndsInReverseOrder => $$"""
        {{WaitUntil}}
        if [ -f soup ]; then
            wait_until [ -f "{{_markers}}/pie" ] && sleep {{SecondsACheckLingers}} && echo "saw the pie"
            exit 1
        fi
        : > "{{_markers}}/pie"
        echo served
        exit 1

        """;

    private string CheckThatLocksOneWorktree => $$"""
        {{WaitUntil}}
        if [ -f burnt ]; then echo burnt; exit 1; fi
        if [ -f locked ]; then
            wait_until [ -f "{{_markers}}/simmering" ] && pwd > "{{_markers}}/locked" && git worktree lock .
            exit
        fi
        if [ -f simmering ]; then : > "{{_markers}}/simmering"; sleep {{SecondsACheckLingers}}; exit; fi
        : > "{{_markers}}/waiting"

        """;

    [Fact]
    public void Assert_checks_run_side_by_side_and_their_lines_keep_the_order_of_the_list()
    {
        ChangeMain(file: CheckFile, content: CheckThatEndsInReverseOrder);
        OpenPullRequest(number: 4, file: "soup", content: "");
        OpenPullRequest(number: 9, file: "pie", content: "");

        ProgramRun run = RunScriptOnProcessors(2);

        Match report = Regex.Match(
            run.Output,
            "^#4 [0-9a-f]{7} check:failed review:no proof:no "
            + "fails the check with main, all output in (.+):\nsaw the pie\n"
            + "#9 [0-9a-f]{7} check:failed review:no proof:no "
            + "fails the check with main, all output in .+:\nserved\n"
            + $"Checked 2 of the open pull requests against main {ReadMain()}: 2 failed\\.\n$");
        Assert.True(report.Success, run.Output);
        Directory.Delete(Path.Combine(report.Groups[1].Value, ".."), recursive: true);
    }

    [Theory]
    [InlineData(OneProcessor, OneCheckAtOnce)]
    [InlineData(ProcessorsBeyondTheLimit, MostChecksAtOnce)]
    public void Assert_as_many_checks_run_at_once_as_processors_and_never_more_than_eight(
        int processors,
        int mostAtOnce)
    {
        ChangeMain(file: CheckFile, content: BuildCheckThatWantsAtOnce(mostAtOnce));
        OpenPullRequests(mostAtOnce + 1);

        ProgramRun run = RunScriptOnProcessors(processors);

        Assert.Equal(
            mostAtOnce + 1,
            Regex.Count(run.Output, "^#\\d+ [0-9a-f]{7} check:passed ", RegexOptions.Multiline));
        Assert.EndsWith(
            $"Checked {mostAtOnce + 1} of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
    }

    [Fact]
    public void Assert_a_worktree_that_cannot_be_removed_stops_the_run()
    {
        ChangeMain(file: CheckFile, content: CheckThatLocksOneWorktree);
        OpenPullRequest(number: 2, file: "burnt", content: "");
        OpenPullRequest(number: 4, file: "locked", content: "");
        OpenPullRequest(number: 9, file: "simmering", content: "");
        OpenPullRequest(number: 12, file: "waiting", content: "");

        ProgramRun run = RunScriptOnProcessors(2);

        Assert.Matches(
            "^#2 [0-9a-f]{7} check:failed review:no proof:no "
            + "fails the check with main, all output in .+:\nburnt\ngit failed: .+\n$",
            run.Output);
        Assert.Equal(1, run.ExitCode);
        Assert.False(File.Exists(Path.Combine(_markers, "waiting")));
        Assert.DoesNotContain("tree-9", RunGit(_clone, "worktree", "list"));
        string lockedTree = File.ReadAllText(Path.Combine(_markers, "locked")).TrimEnd('\n');
        Directory.Delete(Path.Combine(lockedTree, ".."), recursive: true);
    }

    [Fact]
    public void Assert_a_log_that_cannot_be_written_stops_the_run_with_its_reason()
    {
        ChangeMain(file: CheckFile, content: CheckThatBlocksItsLog);
        OpenPullRequest(number: 2, file: "soup", content: "");

        ProgramRun run = RunScript();

        Match reason = Regex.Match(run.Output, "^Access to the path '(.+)' is denied\\.\n$");
        Assert.True(reason.Success, run.Output);
        Assert.Equal(1, run.ExitCode);
        Assert.DoesNotContain("tree-2", RunGit(_clone, "worktree", "list"));
        Directory.Delete(Path.Combine(reason.Groups[1].Value, ".."), recursive: true);
    }

    private string BuildCheckThatWantsAtOnce(int count) => $$"""
        {{WaitUntil}}
        all_started() { [ $(ls "{{_markers}}/started" | wc -l) -ge {{count}} ]; }
        mkdir -p "{{_markers}}/started" "{{_markers}}/running"
        : > "{{_markers}}/started/$$"
        : > "{{_markers}}/running/$$"
        wait_until all_started || exit 1
        sleep {{SecondsACheckLingers}}
        running=$(ls "{{_markers}}/running" | wc -l)
        rm "{{_markers}}/running/$$"
        [ $running -le {{count}} ]

        """;

    private void OpenPullRequests(int count)
    {
        foreach (int number in Enumerable.Range(1, count))
        {
            OpenPullRequest(number, file: $"dish-{number}.txt", content: "soup\n");
        }
    }

    private ProgramRun RunScriptOnProcessors(int processors)
    {
        _pulls.Answer(page: 1, _pulls.All);
        ProcessStartInfo start = PrepareRun();
        start.Environment["DOTNET_PROCESSOR_COUNT"] = processors.ToString(CultureInfo.InvariantCulture);
        return ProgramRun.Start(start);
    }
}
