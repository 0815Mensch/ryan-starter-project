import os
import pathlib
import subprocess
import sys
import unittest
from unittest import mock

import httpx

import bench

BRIDGE = pathlib.Path(__file__).resolve().parent
TIMEOUT_SECONDS = 120


def is_yes(answer: str) -> bool:
    return answer == "yes"


YES_TASK = bench.Task(kind="yes-or-no", name="says yes", prompt="Answer yes.", is_correct_answer=is_yes)


class ScoreTests(unittest.TestCase):
    def test_score_task_counts_the_correct_runs(self) -> None:
        answers = [{"response": "yes"}, {"response": "no"}, {"response": "yes"}]
        messages: list[str] = []
        with mock.patch.object(bench.server, "generate", side_effect=answers):
            score = bench.score_task(YES_TASK, think=False, progress=messages.append)
        self.assertEqual(score.passed, 2)
        self.assertEqual(messages, [])

    def test_score_task_keeps_the_first_wrong_answer(self) -> None:
        answers = [{"response": "no"}, {"response": "maybe"}, {"response": "yes"}]
        with mock.patch.object(bench.server, "generate", side_effect=answers):
            score = bench.score_task(YES_TASK, think=False, progress=[].append)
        self.assertEqual(score.wrong_answer, "no")

    def test_score_task_reports_a_failed_run_and_counts_the_others(self) -> None:
        messages: list[str] = []
        answers = [httpx.ConnectError("refused"), {"response": "yes"}, {"response": "yes"}]
        with mock.patch.object(bench.server, "generate", side_effect=answers):
            score = bench.score_task(YES_TASK, think=False, progress=messages.append)
        self.assertEqual(score.passed, 2)
        self.assertEqual(messages, ["says yes: refused"])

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
            bench.score_task(YES_TASK, think=False, progress=record_message)
        self.assertEqual(events, ["run", "says yes: refused", "run", "run"])


class SectionTests(unittest.TestCase):
    def test_run_think_section_shows_errors_and_writes_the_table(self) -> None:
        answers = [httpx.ConnectError("refused"), {"response": "no"}, {"response": "yes"}]
        messages: list[str] = []
        with mock.patch.object(bench, "TASKS", [YES_TASK]), \
                mock.patch.object(bench.server, "generate", side_effect=answers):
            lines = bench.run_think_section(think=False, progress=messages.append)
        self.assertEqual(lines[0], "## Thinking off")
        self.assertEqual(lines[2:4], ["| Kind | Task | Passed | Seconds | Tokens/s |", "|---|---|---|---|---|"])
        self.assertTrue(lines[4].startswith(f"| yes-or-no | says yes | 1/{bench.RUNS} |"))
        self.assertEqual(lines[-4:], ["First wrong answer of each task:", "", "- says yes: 'no'", ""])
        self.assertEqual(messages, ["says yes: refused", lines[4]])


class AnswerTests(unittest.TestCase):
    def test_extract_code_takes_the_first_block(self) -> None:
        self.assertEqual(bench.extract_code("```csharp\nA\n```\nthen\n```\nB\n```"), "A\n")

    def test_compiles_refuses_code_without_the_required_name(self) -> None:
        self.assertFalse(bench.compiles("```csharp\nclass A {}\n```", "Overlaps"))

    def test_compiles_is_true_when_the_build_succeeds(self) -> None:
        build = subprocess.CompletedProcess(args=[], returncode=0)
        with mock.patch.object(bench.subprocess, "run", return_value=build):
            self.assertTrue(bench.compiles("```csharp\nclass Overlaps {}\n```", "Overlaps"))

    def test_compiles_is_false_when_the_build_fails(self) -> None:
        build = subprocess.CompletedProcess(args=[], returncode=1)
        with mock.patch.object(bench.subprocess, "run", return_value=build):
            self.assertFalse(bench.compiles("```csharp\nclass Overlaps {}\n```", "Overlaps"))


class BenchTests(unittest.TestCase):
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
