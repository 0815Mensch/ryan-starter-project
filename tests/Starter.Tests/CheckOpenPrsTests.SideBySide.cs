using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests
{
    // Gives up after 30 seconds, so that a check never hangs a test run.
    private const string WaitUntil = """
        wait_until() {
            tries=0
            until "$@"; do tries=$((tries+1)); [ $tries -lt 300 ] || return 1; sleep 0.1; done
        }
        """;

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

    private ProgramRun RunScriptOnProcessors(int processors)
    {
        AnswerList(page: 1, _pulls);
        ProcessStartInfo start = PrepareRun();
        start.Environment["DOTNET_PROCESSOR_COUNT"] = processors.ToString(CultureInfo.InvariantCulture);
        return ProgramRun.Start(start);
    }
}
