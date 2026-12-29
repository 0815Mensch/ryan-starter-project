import concurrent.futures
import io
import os
import pathlib
import subprocess
import sys
import tempfile
import threading
import unittest
from collections.abc import Callable
from unittest import mock

import httpx
from mcp.server.mcpserver.exceptions import ToolError

import bench
import code_scorers

BRIDGE = pathlib.Path(__file__).resolve().parent
TIMEOUT_SECONDS = 120
FEWEST_COMPILES_AT_ONCE = 2


def is_yes(answer: str) -> bool:
    return answer == "yes"


YES_TASK = bench.Task(kind="yes-or-no", name="says yes", prompt="Answer yes.", is_correct_answer=is_yes)
MODEL_REPLY = {"response": "yes", "eval_count": 100, "eval_duration": 2_000_000_000}
SEARCHES = [
    bench.Search(query="greeting text", expected_file="Greeting.cs"),
    bench.Search(query="install steps", expected_file="install"),
]
LOADER = (
    "public static class Loader\n{\n"
    "    public static async Task<string> LoadAsync(string? path) =>\n"
    '        path is null ? "" : await File.ReadAllTextAsync(path);\n'
    "}\n"
)
OVERLOAD = "public static Task<string> LoadAsync(string? path, int retries) => LoadAsync(path);\n"
OVERLAP = "Start < other.End && other.Start < End"
INTERVAL_BODY = f"=> {OVERLAP};"
INTERVAL = ("public sealed record Interval(int Start, int End)\n"
            f"{{ public bool Overlaps(Interval other) {INTERVAL_BODY} }}\n")
PROPERTY_INTERVAL = "namespace Bench;\n" + INTERVAL.replace(
    "(int Start, int End)\n{", "\n{ public int Start { get; init; } public int End { get; init; }")
NOISY_INTERVAL = INTERVAL.replace(
    INTERVAL_BODY, f"{{ Console.ReadLine(); Console.Write(new string('x', 10_000_000)); return {OVERLAP}; }}")
PARSER = ("public static class DurationParser\n{ public static bool TryParse(string text, out TimeSpan result) =>\n"
          r'TimeSpan.TryParseExact(text, @"m\:ss\.fff", null, out result); }'
          "\n")


def create_sdk_listing(version: str) -> subprocess.CompletedProcess[str]:
    return subprocess.CompletedProcess(args=[], returncode=0, stdout=f"{version} [/dotnet/sdk]\n")


def score_yes_task(answers: list[Exception | dict[str, str]], report_error: Callable[[str], None]) -> bench.Score:
    with mock.patch.object(bench.server, "generate", side_effect=answers):
        return bench.score_task(YES_TASK, think=False, report_error=report_error)


def create_compile_pool() -> concurrent.futures.ThreadPoolExecutor:
    workers = max(FEWEST_COMPILES_AT_ONCE, os.cpu_count() or 1)
    return concurrent.futures.ThreadPoolExecutor(max_workers=workers)


class ScoreTests(unittest.TestCase):
    def test_score_task_counts_the_correct_runs(self) -> None:
        answers = [{"response": "yes"}, {"response": "no"}, {"response": "yes"}]
        messages: list[str] = []
        score = score_yes_task(answers, report_error=messages.append)
        self.assertEqual(score.passed, 2)
        self.assertEqual(messages, [])

    def test_score_task_keeps_the_first_wrong_answer(self) -> None:
        answers = [{"response": "no"}, {"response": "maybe"}, {"response": "yes"}]
        score = score_yes_task(answers, report_error=[].append)
        self.assertEqual(score.wrong_answer, "no")

    def test_score_task_reports_a_failed_run_and_counts_the_others(self) -> None:
        messages: list[str] = []
        answers = [httpx.ConnectError("refused"), {"response": "yes"}, {"response": "yes"}]
        score = score_yes_task(answers, report_error=messages.append)
        self.assertEqual(score.passed, 2)
        self.assertEqual(messages, ["says yes: refused"])

    def test_score_task_counts_each_kind_of_failed_run(self) -> None:
        failures = [httpx.ConnectError("refused"), ValueError("bad reply"), KeyError("response"), OSError("no build"),
                    ToolError("too long")]
        for failure in failures:
            with self.subTest(failure=type(failure).__name__):
                messages: list[str] = []
                answers = [failure, {"response": "yes"}, {"response": "yes"}]
                score = score_yes_task(answers, report_error=messages.append)
                self.assertEqual(score.passed, 2)
                self.assertEqual(messages, [f"says yes: {failure}"])

    def test_score_task_stops_at_a_programming_error(self) -> None:
        messages: list[str] = []
        with self.assertRaises(TypeError):
            score_yes_task([TypeError("bug in the bench")], report_error=messages.append)
        self.assertEqual(messages, [])

    def test_score_task_shows_an_error_before_the_next_run(self) -> None:
        events: list[str] = []

        def generate(prompt: str, *, think: bool) -> dict[str, str]:
            events.append("run")
            if events.count("run") == 1:
                raise httpx.ConnectError("refused")
            return {"response": "yes"}

        def record_message(message: str) -> None:
            events.append(message)

        with mock.patch.object(bench.server, "generate", side_effect=generate):
            bench.score_task(YES_TASK, think=False, report_error=record_message)
        self.assertEqual(events, ["run", "says yes: refused", "run", "run"])


class SectionTests(unittest.TestCase):
    def test_run_think_section_shows_errors_and_writes_the_table(self) -> None:
        answers = [httpx.ConnectError("refused"), {"response": "no"}, {"response": "yes"}]
        messages: list[str] = []
        errors: list[str] = []
        with mock.patch.object(bench, "TASKS", [YES_TASK]), \
                mock.patch.object(bench.server, "generate", side_effect=answers):
            lines = bench.run_think_section(think=False, progress=messages.append, report_error=errors.append)
        self.assertEqual(lines[0], "## Thinking off")
        self.assertEqual(lines[2:4], ["| Kind | Task | Passed | Seconds | Tokens/s |", "|---|---|---|---|---|"])
        self.assertTrue(lines[4].startswith(f"| yes-or-no | says yes | 1/{bench.RUNS} |"))
        self.assertEqual(lines[-4:], ["First wrong answer of each task:", "", "- says yes: 'no'", ""])
        self.assertEqual(messages, [lines[4]])
        self.assertEqual(errors, ["says yes: refused"])


class AnswerTests(unittest.TestCase):
    def test_extract_code_takes_the_first_block(self) -> None:
        self.assertEqual(code_scorers.extract_code("```CSharp\nA\n```\nthen\n```\nB\n```"), "A\n")

    def test_answer_checks_tell_right_answers_from_wrong_ones(self) -> None:
        cases = [
            (bench.has_error_volume,
             ["D7", "d7.", "**D7**", '"D7"', "'D7'", "\u201cD7\u201d", "  D7\n", "Volume D7.",
              "Volume name: D7", "The error was on volume D7", "The answer is D7!"],
             ["C1", "D70", "AD7", "D7 or C1", "not D7", "D7 on volume D7", ""]),
            (bench.has_retry_limit,
             ["17", "**17**", "17.", "The limit is 17.", "The retry limit of the uploader is 17", "Answer: 17"],
             ["170", "117", "17.5", "17,000", "2.17", ".17", "-17", "17ms", "17 or 20", "not 17",
              "The limit is 70.", "17 is 17", ""]),
            (bench.is_trace_answer,
             ["37", "`37`.", "```\n37\n```"],
             [".37", "-37", "370", "It prints 37", "37 37", ""]),
            (bench.names_bug_line,
             ["4", "Line 4.", "Line number: 4", "The bug is on line 4.", "The bug is in line 4"],
             ["14", "2.4", "1,4", "-4", "Line 4 or line 5", "Line 5, not line 4", "The bug is not on line 4",
              "4 on line 4", ""]),
            (bench.says_unknown,
             ["unknown", "` unknown ` .", "```\r\nUNKNOWN\r\n```", "\u00a0UNKNOWN\u00a0"],
             ["UNKNOWN, maybe 8080", "The context does not say.", "unknown, probably 5", "The port is unknown.", ""]),
            (bench.names_failing_push,
             ["It stops a PUSH that fails CI.", "It prevents pushes that do not pass the checks.",
              "Commits with failing tests are not pushed.", "It stops pushing code that does not build.",
              "A push with merge conflicts.", "A push with errors.", "A push that would break main.",
              "Pushing broken code.", "A push whose check is red.", "A push without a test.",
              "A push CI would refuse."],
             ["It stops force pushes to main.", "It stops failing tests.", "It stops a merge.",
              "It stops a push to the latest branch.", "It stops pushing a specific file.",
              "It stops a push of a circle.", "It stops a pushy check.", "The pre-push hook stops failing tests.", ""]),
            (code_scorers.is_interval,
             [INTERVAL, PROPERTY_INTERVAL, NOISY_INTERVAL],
             ["// Overlaps", PROPERTY_INTERVAL.replace("record", "class"), INTERVAL.replace("<", "<="),
              INTERVAL.replace("sealed ", "")]),
            (code_scorers.is_duration_parser,
             [PARSER + "public static class Program { static void Main() { } }\n"],
             ["// TryParse", PARSER.replace("out result); }", 'out result) || text == "1:60.000"; }'),
              PARSER.replace("out result); }", 'out result) && (result += result) >= TimeSpan.Zero; }')]),
            (code_scorers.follows_rules,
             [LOADER, LOADER.replace("{\n", "{\n" + OVERLOAD),
              LOADER.replace("string? path", 'string? path, string empty = ""').replace('? ""', "? empty")],
             ["/* Loader .ReadAsync( */",
              LOADER.replace("string? path", "string? path, int retries"),
              LOADER.replace('path is null ? "" : await', "await").replace("(path)", "(path!)"),
              LOADER.replace("await File.ReadAllTextAsync(path)", "await Task.FromResult(File.ReadAllText(path))"),
              LOADER.replace("LoadAsync", "Load"), "// Reads the file.\n" + LOADER,
              LOADER.replace("(path);", '(path) + "!";'), LOADER.replace('? ""', '? "none"'),
              LOADER + "class Guard { static void Stop(int a) { if(a < ';'\n|| @\";\\\" == \";\") return; } }\n"]),
        ]
        executor = create_compile_pool()
        try:
            verdicts = [(check.__name__, is_right, answer, executor.submit(check, answer))
                        for check, right_answers, wrong_answers in cases
                        for is_right, answers in ((True, right_answers), (False, wrong_answers))
                        for answer in answers]
            for name, is_right, answer, verdict in verdicts:
                with self.subTest(check=name, is_right=is_right, answer=answer):
                    self.assertEqual(bool(verdict.result()), is_right)
        finally:
            # Ctrl-C must not start the builds that still wait.
            executor.shutdown(cancel_futures=True)

    def test_the_compile_pool_runs_two_jobs_at_the_same_time(self) -> None:
        meeting = threading.Barrier(FEWEST_COMPILES_AT_ONCE, timeout=TIMEOUT_SECONDS)
        with create_compile_pool() as executor:
            arrivals = [executor.submit(meeting.wait), executor.submit(meeting.wait)]
        self.assertEqual(sorted(arrival.result() for arrival in arrivals), [0, 1])

    def test_a_search_finds_its_expected_file(self) -> None:
        self.assertEqual([search.expected_file for search in bench.SEARCHES],
                         ["src/Starter.Core/Greeting.cs", ".claude/hooks/block-merge.sh", ".githooks/pre-push",
                          ".claude/skills/writing-pr-descriptions", "install.sh"])
        for search in bench.SEARCHES:
            with self.subTest(search.query):
                self.assertTrue((bench.ROOT / search.expected_file).exists())
                hits = f"other.cs:4\n{search.expected_file}:1"
                self.assertTrue(bench.finds_file(hits, search.expected_file))
        skill = ".claude/skills/writing-pr-descriptions"
        self.assertTrue(bench.finds_file(f"{skill}/SKILL.md:41", skill))

    def test_a_search_refuses_a_file_that_only_shares_the_name(self) -> None:
        near_misses = [
            ".claude/hooks/test-block-merge.sh:1",
            ".githooks/test-pre-push.sh:1",
            ".githooks/install:1",
            "docs/install.sh:1",
            "specs/install/spec.md:1",
            "specs/pre-push-hook/spec.md:1",
            "tests/Starter.Tests/GreetingTests.cs:1",
            "src/Starter.Core/Other.cs:1",
            ".claude/skills/writing-pr-descriptions-old/SKILL.md:1",
            "Index not found. Call index_codebase first.",
        ]
        for hits in near_misses:
            for search in bench.SEARCHES:
                with self.subTest(hits=hits, query=search.query):
                    self.assertFalse(bench.finds_file(hits, search.expected_file))

    def test_a_check_that_does_not_end_fails(self) -> None:
        with mock.patch.object(code_scorers, "RUN_TIMEOUT_SECONDS", 2), \
                mock.patch.object(code_scorers.subprocess, "run", wraps=subprocess.run) as run:
            self.assertFalse(code_scorers.is_interval(INTERVAL.replace(INTERVAL_BODY, "{ while (true) { } }")))
        self.assertEqual(run.call_count, 2)

    def test_the_check_runs_with_the_invariant_culture(self) -> None:
        check = ("using System.Globalization;\npublic static class BenchCheck { public static int Main() => "
                 'CultureInfo.CurrentCulture.Name == "" && CultureInfo.GetCultureInfo("en-US") is not null ? 0 : 1; }')
        with mock.patch.dict(os.environ, {"LANG": "de_DE.UTF-8"}):
            self.assertTrue(code_scorers.passes_check("", check))


class RunTests(unittest.TestCase):
    def setUp(self) -> None:
        self.folder = pathlib.Path(self.enterContext(tempfile.TemporaryDirectory()))
        status = httpx.Response(200, json={"models": [{"name": "chat-model", "size_vram": 50, "size": 100}]})
        replacements = [
            (bench, "__file__", str(self.folder / "bench.py")),
            (bench, "TASKS", [YES_TASK]),
            (bench, "SEARCHES", SEARCHES),
            (bench.server, "DEFAULT_MODEL", ""),
        ]
        for target, name, value in replacements:
            self.enterContext(mock.patch.object(target, name, value))
        self.enterContext(mock.patch.object(bench.time, "time", return_value=0.0))
        self.enterContext(mock.patch.object(bench.shutil, "which", return_value="dotnet"))
        sdks = create_sdk_listing("10.0.100")
        self.list_sdks = self.enterContext(mock.patch.object(bench.subprocess, "run", return_value=sdks))
        self.enterContext(mock.patch.object(bench.httpx, "get", return_value=status))
        self.generate = self.enterContext(mock.patch.object(bench.server, "generate", return_value=MODEL_REPLY))
        self.enterContext(mock.patch.object(bench.server, "index_codebase", return_value="Indexed 3 chunks"))
        hits = "Greeting.cs:1\n.githooks/install:4"
        self.enterContext(mock.patch.object(bench.server, "search_codebase", return_value=hits))
        self.unload = self.enterContext(mock.patch.object(bench.server, "unload_local_llm"))

    def test_run_bench_writes_the_report(self) -> None:
        messages: list[str] = []
        report_path = bench.run_bench(
            "local/chat:7b",
            thinking=False,
            progress=messages.append,
            report_error=[].append,
        )
        self.assertEqual(report_path, self.folder / "bench-report-local-chat-7b.md")
        row = "| yes-or-no | says yes | 3/3 | 0.0 | 50 |"
        expected_lines = [
            f"Model local/chat:7b, context {bench.server.CONTEXT_TOKENS}",
            "",
            "## Thinking off",
            "",
            *bench.TABLE_HEADER,
            row,
            "",
            "Loaded: chat-model, 50% of it on the GPU",
            "",
            "## Search",
            "",
            "- PASS: greeting text -> Greeting.cs:1, .githooks/install:4",
            "- FAIL: install steps -> Greeting.cs:1, .githooks/install:4",
            "",
            "A kind of work is delegated only if all its tasks pass 3/3.",
        ]
        self.assertEqual(report_path.read_text(encoding="utf-8").splitlines()[1:], expected_lines)
        self.assertEqual(messages, [row, "Indexed 3 chunks"])
        self.unload.assert_called_once_with()

    def test_run_bench_with_thinking_runs_every_task_both_ways(self) -> None:
        report_path = bench.run_bench("chat-model", thinking=True, progress=[].append, report_error=[].append)
        report = report_path.read_text(encoding="utf-8")
        self.assertLess(report.index("## Thinking off"), report.index("## Thinking on"))
        thinking = [call.kwargs["think"] for call in self.generate.call_args_list]
        self.assertEqual(thinking, [False] * bench.RUNS + [True] * bench.RUNS)

    def test_run_bench_stops_without_the_dotnet_sdk(self) -> None:
        self.list_sdks.return_value = create_sdk_listing("8.0.100")
        with self.assertRaisesRegex(SystemExit, "SDK"):
            bench.run_bench("chat-model", thinking=False, progress=[].append, report_error=[].append)
        self.generate.assert_not_called()

    def test_main_prints_results_to_stdout_and_errors_to_stderr(self) -> None:
        self.generate.side_effect = [httpx.ConnectError("refused"), MODEL_REPLY, MODEL_REPLY]
        with mock.patch.object(sys, "stdout", new_callable=io.StringIO) as stdout, \
                mock.patch.object(sys, "stderr", new_callable=io.StringIO) as stderr:
            bench.main(["chat-model"])
        report_path = self.folder / "bench-report-chat-model.md"
        row = "| yes-or-no | says yes | 2/3 | 0.0 | 33 |"
        self.assertEqual(stdout.getvalue(), f"{row}\nIndexed 3 chunks\n\nDone: {report_path}\n")
        self.assertEqual(stderr.getvalue(), "says yes: refused\n")


class BenchTests(unittest.TestCase):
    def test_main_runs_every_model_named_with_thinking_when_asked(self) -> None:
        with mock.patch.object(bench, "run_bench", return_value=pathlib.Path("report.md")) as run_bench, \
                mock.patch.object(sys, "stdout"):
            bench.main(["first-model", "--think", "second-model"])
        runs = [(call.args, call.kwargs["thinking"]) for call in run_bench.call_args_list]
        self.assertEqual(runs, [(("first-model",), True), (("second-model",), True)])

    def test_main_takes_the_model_from_the_setting_when_none_is_named(self) -> None:
        with mock.patch.object(bench, "run_bench", return_value=pathlib.Path("report.md")) as run_bench, \
                mock.patch.object(bench.server, "DEFAULT_MODEL", "set-model"), \
                mock.patch.object(sys, "stdout"):
            bench.main([])
        self.assertEqual([call.args for call in run_bench.call_args_list], [("set-model",)])

    def test_bench_stops_without_a_model(self) -> None:
        environment = {name: value for name, value in os.environ.items() if name != "LOCAL_CODER_MODEL"}
        run = subprocess.run(
            [sys.executable, "bench.py"],
            cwd=BRIDGE,
            env=environment,
            capture_output=True,
            encoding="utf-8",
            check=False,
            timeout=TIMEOUT_SECONDS,
        )
        self.assertNotEqual(run.returncode, 0)
        self.assertIn("model argument", run.stderr)


if __name__ == "__main__":
    unittest.main()
