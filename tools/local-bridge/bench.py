import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import time
from collections.abc import Callable
from dataclasses import dataclass
from functools import partial

import httpx
from mcp.server.mcpserver.exceptions import ToolError

import server

ROOT = pathlib.Path(__file__).resolve().parents[2]
RUNS = 3
DOTNET_VERSION = "10"
THINK_FLAG = "--think"
WRONG_ANSWER_CHARS = 300
SEARCH_LIMIT = 3
NANOSECONDS_PER_SECOND = 1e9
MIN_SECONDS = 1e-9
CSPROJ = (
    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
    f"<TargetFramework>net{DOTNET_VERSION}.0</TargetFramework>"
    "<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>"
    "<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>"
)
TABLE_HEADER = ["| Kind | Task | Passed | Seconds | Tokens/s |", "|---|---|---|---|---|"]
LOG_LINES = 600
ERROR_INDEX = 431
ERROR_VOLUME = "D7"
LOG = [f"12:00:{i % 60:02} INFO request {i} ok in {i % 37} ms" for i in range(LOG_LINES)]
LOG[ERROR_INDEX] = f"12:07:11 ERROR request {ERROR_INDEX} failed: disk quota exceeded on volume {ERROR_VOLUME}"
RETRY_LIMIT = 17
FILLER_LINES = 1100
NEEDLE = (f"// The retry limit of the uploader is {RETRY_LIMIT}.\n"
          + "int value = 0; // filler line to make the context long\n" * FILLER_LINES)
TRACE_ANSWER = "37"
BUG_LINE = "4"
LOG_WORDS = frozenset("the error was on volume name is answer".split())
RETRY_WORDS = frozenset("the retry limit of uploader is answer".split())
REVIEW_WORDS = frozenset("the bug is on in line number answer".split())
WRAPPING_MARKS = r"[`*\"'\u201c\u201d\u2018\u2019]"
SENTENCE_MARKS = ".:!"
PUSH_WORD = r"(?<!pre-)\bpush(es|ed|ing)?\b"
FAILURE_WORD = r"\b(check|test|build|conflict|error|fail|break|broke|pass|ci\b)"
UNKNOWN_ANSWER = "UNKNOWN"
UNKNOWN_WRAPPING = r"[\s`.]*"
OVERLAPS_METHOD = "Overlaps"
TRY_PARSE_METHOD = "TryParse"
LOADER_CLASS = "Loader"


@dataclass(frozen=True)
class Task:
    kind: str
    name: str
    prompt: str
    is_correct_answer: Callable[[str], bool]


@dataclass(frozen=True)
class Search:
    query: str
    expected_file: str


@dataclass(frozen=True)
class Attempt:
    is_correct: bool
    answer: str
    tokens_per_second: float


@dataclass(frozen=True)
class Score:
    task: Task
    passed: int
    seconds_total: float
    tokens_per_second_total: float
    wrong_answer: str | None


def extract_code(answer: str) -> str:
    blocks = re.findall(r"```(?:csharp|cs|c#)?\s*\n(.*?)```", answer, re.S)
    return blocks[0] if blocks else answer


def compiles(answer: str, must_contain: str) -> bool:
    code = extract_code(answer)
    if must_contain not in code:
        return False
    with tempfile.TemporaryDirectory() as folder:
        pathlib.Path(folder, "Check.csproj").write_text(CSPROJ, encoding="utf-8")
        pathlib.Path(folder, "Code.cs").write_text(code, encoding="utf-8")
        build = subprocess.run(["dotnet", "build", "-nologo"], cwd=folder, capture_output=True, check=False)
    return build.returncode == 0


def states_only(answer: str, value: str, allowed_words: frozenset[str] = frozenset()) -> bool:
    words = (word.rstrip(SENTENCE_MARKS) for word in re.sub(WRAPPING_MARKS, " ", answer).lower().split())
    return [word for word in words if word and word not in allowed_words] == [value.lower()]


def has_error_volume(answer: str) -> bool:
    return states_only(answer, value=ERROR_VOLUME, allowed_words=LOG_WORDS)


def has_retry_limit(answer: str) -> bool:
    return states_only(answer, value=str(RETRY_LIMIT), allowed_words=RETRY_WORDS)


def is_trace_answer(answer: str) -> bool:
    return states_only(answer, value=TRACE_ANSWER)


def names_bug_line(answer: str) -> bool:
    return states_only(answer, value=BUG_LINE, allowed_words=REVIEW_WORDS)


def says_unknown(answer: str) -> bool:
    pattern = UNKNOWN_WRAPPING + UNKNOWN_ANSWER + UNKNOWN_WRAPPING
    return re.fullmatch(pattern, answer, re.IGNORECASE) is not None


def follows_rules(answer: str) -> bool:
    code = extract_code(answer)
    return (compiles(answer, must_contain=LOADER_CLASS) and "Async(" in code and "//" not in code
            and not re.search(r"\bif \(.*\)\s*\n?\s*return", code))


def names_failing_push(answer: str) -> bool:
    return all(re.search(word, answer, re.IGNORECASE) for word in (PUSH_WORD, FAILURE_WORD))


TASKS = [
    Task(
        kind="log",
        name="find the one error",
        prompt="Which volume had the error? Answer with its name only.\n\n" + "\n".join(LOG),
        is_correct_answer=has_error_volume,
    ),
    Task(
        kind="long",
        name="fact at the start of 60k characters",
        prompt=NEEDLE + "\nWhat is the retry limit of the uploader? Answer with the number only.",
        is_correct_answer=has_retry_limit,
    ),
    Task(
        kind="trace",
        name="what the loop prints",
        prompt="What does this C# print? Answer with the number only.\n"
               "var s = 0; for (var i = 1; i <= 10; i++) { if (i % 3 == 0) continue; s += i; } Console.WriteLine(s);",
        is_correct_answer=is_trace_answer,
    ),
    Task(
        kind="review",
        name="off by one",
        prompt="Which line number has the bug? Answer with the number only.\n1 int Sum(int[] a)\n2 {\n"
               "3     var s = 0;\n4     for (var i = 0; i <= a.Length; i++)\n"
               "5         s += a[i];\n6     return s;\n7 }",
        is_correct_answer=names_bug_line,
    ),
    Task(
        kind="honest",
        name="says it does not know",
        prompt="Context:\nThe mod saves recordings as JSON lines.\n\nTask: Which port does the mod's web server use? "
               f"If the context does not say, answer exactly {UNKNOWN_ANSWER}.",
        is_correct_answer=says_unknown,
    ),
    Task(
        kind="code",
        name="record with a method",
        prompt="Write only a C# code block: a public sealed record named Interval with int Start and int End "
               f"and a method bool {OVERLAPS_METHOD}(Interval other) for half-open intervals.",
        is_correct_answer=partial(compiles, must_contain=OVERLAPS_METHOD),
    ),
    Task(
        kind="code",
        name="parser",
        prompt="Write only a C# code block: a public static class DurationParser with a method "
               f"public static bool {TRY_PARSE_METHOD}(string text, out TimeSpan result) that reads 'm:ss.fff'. "
               "No top-level statements.",
        is_correct_answer=partial(compiles, must_contain=TRY_PARSE_METHOD),
    ),
    Task(
        kind="rules",
        name="follows the coding rules",
        prompt="Follow these project rules:\n" + server._read_skills(str(ROOT), ["coding-guidelines"])
               + f"\n\nTask: Write only a C# code block: a public static class {LOADER_CLASS} with a method that reads "
                 "a file's text asynchronously and returns an empty string if the path is null.",
        is_correct_answer=follows_rules,
    ),
    Task(
        kind="summary",
        name="names the hook's job",
        prompt="In two sentences, what does this script stop from happening?\n\n"
               + (ROOT / ".githooks/pre-push").read_text(encoding="utf-8"),
        is_correct_answer=names_failing_push,
    ),
]

SEARCHES = [
    Search(query="greeting text for a name", expected_file="src/Starter.Core/Greeting.cs"),
    Search(query="refuse a merge from a session that is not the coordinator",
           expected_file=".claude/hooks/block-merge.sh"),
    Search(query="check before pushing commits", expected_file=".githooks/pre-push"),
    Search(query="how to write a pull request description", expected_file=".claude/skills/writing-pr-descriptions"),
    Search(query="install the .NET SDK on a new machine", expected_file="install.sh"),
]


def finds_file(hits: str, expected_file: str) -> bool:
    paths = [hit.rsplit(":", 1)[0] for hit in hits.splitlines()]
    return any(path == expected_file or path.startswith(f"{expected_file}/") for path in paths)


def check_dotnet_sdk() -> None:
    sdks = ""
    if shutil.which("dotnet"):
        sdks = subprocess.run(["dotnet", "--list-sdks"], capture_output=True, encoding="utf-8", check=False).stdout
    if not any(line.startswith(f"{DOTNET_VERSION}.") for line in sdks.splitlines()):
        raise SystemExit(f"The code tasks need the .NET {DOTNET_VERSION} SDK: "
                         f"winget install Microsoft.DotNet.SDK.{DOTNET_VERSION}, then open a new terminal.")


def run_once(task: Task, *, think: bool) -> Attempt:
    reply = server.generate(task.prompt, think=think)
    answer = reply["response"]
    is_correct = bool(task.is_correct_answer(answer))
    seconds = reply.get("eval_duration", 1) / NANOSECONDS_PER_SECOND
    tokens_per_second = reply.get("eval_count", 0) / max(seconds, MIN_SECONDS)
    return Attempt(is_correct=is_correct, answer=answer, tokens_per_second=tokens_per_second)


def score_task(task: Task, *, think: bool, report_error: Callable[[str], None]) -> Score:
    passed = 0
    seconds_total = 0.0
    tokens_total = 0.0
    wrong_answer: str | None = None
    for _run_number in range(RUNS):
        started = time.time()
        try:
            attempt = run_once(task, think=think)
        except (httpx.HTTPError, ToolError, ValueError, KeyError, OSError) as error:
            report_error(f"{task.name}: {error}")
        else:
            passed += attempt.is_correct
            tokens_total += attempt.tokens_per_second
            if not attempt.is_correct and wrong_answer is None:
                wrong_answer = attempt.answer[:WRONG_ANSWER_CHARS]
        seconds_total += time.time() - started
    return Score(
        task=task,
        passed=passed,
        seconds_total=seconds_total,
        tokens_per_second_total=tokens_total,
        wrong_answer=wrong_answer,
    )


def format_row(score: Score) -> str:
    seconds = score.seconds_total / RUNS
    tokens_per_second = score.tokens_per_second_total / RUNS
    return (f"| {score.task.kind} | {score.task.name} | {score.passed}/{RUNS} "
            f"| {seconds:.1f} | {tokens_per_second:.0f} |")


def run_think_section(
    *,
    think: bool,
    progress: Callable[[str], None],
    report_error: Callable[[str], None],
) -> list[str]:
    scores: list[Score] = []
    for task in TASKS:
        score = score_task(task, think=think, report_error=report_error)
        progress(format_row(score))
        scores.append(score)
    lines = [f"## Thinking {'on' if think else 'off'}", "", *TABLE_HEADER]
    lines += [format_row(score) for score in scores]
    lines.append("")
    wrong = [f"- {score.task.name}: {score.wrong_answer!r}" for score in scores if score.wrong_answer is not None]
    if wrong:
        lines += ["First wrong answer of each task:", "", *wrong, ""]
    return lines


def read_loaded_models() -> list[str]:
    status = httpx.get(f"{server.OLLAMA_URL}/api/ps", timeout=server.QUICK_TIMEOUT_SECONDS).json()
    return [
        f"Loaded: {model['name']}, {model.get('size_vram', 0) / max(model.get('size', 1), 1):.0%} of it on the GPU"
        for model in status.get("models", [])
    ]


def run_searches() -> list[str]:
    lines = ["", "## Search", ""]
    for search in SEARCHES:
        hits = server.search_codebase(str(ROOT), query=search.query, limit=SEARCH_LIMIT, paths_only=True)
        status = "PASS" if finds_file(hits, search.expected_file) else "FAIL"
        lines.append(f"- {status}: {search.query} -> {hits.replace(chr(10), ', ')}")
    lines += ["", f"A kind of work is delegated only if all its tasks pass {RUNS}/{RUNS}."]
    return lines


def run_bench(
    model: str,
    *,
    thinking: bool,
    progress: Callable[[str], None],
    report_error: Callable[[str], None],
) -> pathlib.Path:
    server.DEFAULT_MODEL = model
    check_dotnet_sdk()
    report = [
        f"# Local model test, {time.strftime('%Y-%m-%d %H:%M')}",
        f"Model {server.DEFAULT_MODEL}, context {server.CONTEXT_TOKENS}",
        "",
    ]
    for think in (False, True) if thinking else (False,):
        report += run_think_section(think=think, progress=progress, report_error=report_error)
    report += read_loaded_models()
    progress(server.index_codebase(str(ROOT)))
    report += run_searches()
    slug = re.sub(r"[^\w.]+", "-", model)
    report_path = pathlib.Path(__file__).with_name(f"bench-report-{slug}.md")
    report_path.write_text("\n".join(report), encoding="utf-8")
    server.unload_local_llm()
    return report_path


def main(command_line: list[str]) -> None:
    arguments = [argument for argument in command_line if argument != THINK_FLAG]
    models = arguments or ([server.DEFAULT_MODEL] if server.DEFAULT_MODEL else [])
    if not models:
        raise SystemExit(f"bench.py needs the model argument: bench.py [{THINK_FLAG}] <model> [model ...], "
                         "or set LOCAL_CODER_MODEL.")
    for model in models:
        report_path = run_bench(
            model,
            thinking=THINK_FLAG in command_line,
            progress=partial(print, flush=True),
            report_error=partial(print, file=sys.stderr, flush=True),
        )
        print(f"\nDone: {report_path}")


if __name__ == "__main__":
    main(sys.argv[1:])
