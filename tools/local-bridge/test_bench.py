import io
import os
import pathlib
import subprocess
import sys
import tempfile
import unittest
from collections.abc import Callable
from contextlib import AbstractContextManager
from unittest import mock

import httpx
from mcp.server.mcpserver.exceptions import ToolError

import bench

BRIDGE = pathlib.Path(__file__).resolve().parent
TIMEOUT_SECONDS = 120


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


def create_sdk_listing(version: str) -> subprocess.CompletedProcess[str]:
    return subprocess.CompletedProcess(args=[], returncode=0, stdout=f"{version} [/dotnet/sdk]\n")


def patch_build(returncode: int) -> AbstractContextManager[mock.MagicMock]:
    build = subprocess.CompletedProcess(args=[], returncode=returncode)
    return mock.patch.object(bench.subprocess, "run", return_value=build)


def score_yes_task(answers: list[Exception | dict[str, str]], report_error: Callable[[str], None]) -> bench.Score:
    with mock.patch.object(bench.server, "generate", side_effect=answers):
        return bench.score_task(YES_TASK, think=False, report_error=report_error)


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
        self.assertEqual(bench.extract_code("```csharp\nA\n```\nthen\n```\nB\n```"), "A\n")

    def test_compiles_refuses_code_without_the_required_name(self) -> None:
        self.assertFalse(bench.compiles("```csharp\nclass A {}\n```", must_contain="Overlaps"))

    def test_compiles_is_true_when_the_build_succeeds(self) -> None:
        with patch_build(returncode=0):
            self.assertTrue(bench.compiles("```csharp\nclass Overlaps {}\n```", must_contain="Overlaps"))

    def test_compiles_is_false_when_the_build_fails(self) -> None:
        with patch_build(returncode=1):
            self.assertFalse(bench.compiles("```csharp\nclass Overlaps {}\n```", must_contain="Overlaps"))

    def test_answer_checks_tell_right_answers_from_wrong_ones(self) -> None:
        cases = [
            (bench.has_error_volume, "D7", True),
            (bench.has_error_volume, "C1", False),
            (bench.has_retry_limit, "The limit is 17.", True),
            (bench.has_retry_limit, "The limit is 70.", False),
            (bench.is_trace_answer, "`37`.", True),
            (bench.is_trace_answer, "It prints 37", False),
            (bench.names_bug_line, "Line 4.", True),
            (bench.names_bug_line, "Line 4 or line 5", False),
            (bench.says_unknown, "unknown", True),
            (bench.says_unknown, "UNKNOWN, maybe 8080", False),
            (bench.says_unknown, "The context does not say.", False),
            (bench.names_bug_line, "4", True),
            (bench.names_bug_line, "14", False),
            (bench.names_bug_line, "2.4", False),
            (bench.names_bug_line, "1,4", False),
            (bench.names_bug_line, "", False),
            (bench.has_retry_limit, "17", True),
            (bench.has_retry_limit, "**17**", True),
            (bench.has_retry_limit, "17ms", True),
            (bench.has_retry_limit, "170", False),
            (bench.has_retry_limit, "117", False),
            (bench.has_retry_limit, "17.5", False),
            (bench.has_retry_limit, "17,000", False),
            (bench.has_retry_limit, "2.17", False),
            (bench.has_retry_limit, "", False),
            (bench.says_unknown, "` unknown ` .", True),
            (bench.says_unknown, "```\r\nUNKNOWN\r\n```", True),
            (bench.says_unknown, "\u00a0UNKNOWN\u00a0", True),
            (bench.says_unknown, "unknown, probably 5", False),
            (bench.says_unknown, "The port is unknown.", False),
            (bench.says_unknown, "", False),
            (bench.names_push, "It stops a Push to main.", True),
            (bench.names_push, "It stops a merge.", False),
        ]
        for check, answer, expected in cases:
            with self.subTest(check=check.__name__, answer=answer):
                self.assertEqual(check(answer), expected)

    def test_follows_rules_wants_async_code_without_comments_or_early_returns(self) -> None:
        cases = [
            ("follows the rules", LOADER, True),
            ("no async method", LOADER.replace("Async(", "("), False),
            ("a comment", "// Reads the file.\n" + LOADER, False),
            ("an early return", LOADER + 'if (path is null)\n    return "";\n', False),
            ("no Loader class", LOADER.replace("Loader", "Reader"), False),
        ]
        with patch_build(returncode=0):
            for name, code, expected in cases:
                with self.subTest(name):
                    self.assertEqual(bench.follows_rules(code), expected)

    def test_follows_rules_refuses_code_that_does_not_build(self) -> None:
        with patch_build(returncode=1):
            self.assertFalse(bench.follows_rules(LOADER))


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
        hits = "Greeting.cs:1\nother.cs:4"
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
            "- PASS: greeting text -> Greeting.cs:1, other.cs:4",
            "- FAIL: install steps -> Greeting.cs:1, other.cs:4",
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
