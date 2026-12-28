# Code answer scorers Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The three code tasks pass only code that behaves right.

**Architecture:** A new `tools/local-bridge/code_scorers.py` builds the answer's code together with a C# check program as a console program and runs the built dll as a direct child process. `bench.py` keeps the prompts and uses its three scorers.

**Tech Stack:** Python 3.11 standard library, .NET 10 SDK, `unittest`.

**Spec:** specs/local-bench-scoring/spec.md (criteria 8 to 11 and "Code answers")

## Global Constraints

- Only these files: `tools/local-bridge/code_scorers.py` (new), `bench.py`, `test_bench.py`, `docs/wiki/local-model.md`, `docs/wiki/specs.md`, `specs/local-bench-scoring/`.
- No new package. No prompt text changes.
- At most 300 code lines per file, 120 characters per line. `bench.py` and `test_bench.py` are near 300.

## Review Focus

- A right answer in a `namespace` passes.
- A right answer that also has its own `Main` method passes.
- A right `Loader` method with an optional `CancellationToken` passes.
- Code that reads the console or prints without end: input is closed and output discarded, so it cannot wait or fill memory.
- The PC's language does not change a score.

---

### Task 1: Behaviour checks for code answers

**Files:**
- Create: `tools/local-bridge/code_scorers.py`
- Modify: `tools/local-bridge/bench.py`, `docs/wiki/local-model.md` ("What to hand over"), `docs/wiki/specs.md` (the row of this spec)
- Test: `tools/local-bridge/test_bench.py`

**Interfaces:**
- Produces in `code_scorers`: `DOTNET_VERSION = "10"`, `RUN_TIMEOUT_SECONDS = 30` (read at call time), `extract_code(answer: str) -> str` (moved), `passes_check(answer: str, check_program: str) -> bool`, `is_interval(answer: str) -> bool`, `is_duration_parser(answer: str) -> bool`, `follows_rules(answer: str) -> bool`.
- `bench.py` loses `CSPROJ`, `extract_code`, `compiles`, `follows_rules`, `OVERLAPS_METHOD`, `TRY_PARSE_METHOD`, `LOADER_CLASS`; the names stand in the prompts as `Interval` already does.

- [ ] **Step 1: Write the failing tests** in `test_bench.py`, with real builds. To stay within 300 code lines there (286 now): drop `patch_build`, the three `compiles` tests and the two mocked `follows_rules` tests (about 30 lines), add no table of their own but three entries of right and wrong samples to the existing table of `test_answer_checks_tell_right_answers_from_wrong_ones`, and keep each sample to one to three lines, derived from another with `replace` where it can (about 37 lines added). The `extract_code` test stays and calls `code_scorers`.
  - interval, right: positional record; record with `init` properties in a file-scoped namespace; positional record whose `Overlaps` also calls `Console.ReadLine()` and writes 10 million characters to the console. Wrong: comment `// Overlaps`; the property sample as a `class`; the positional sample with `<=`; the positional sample without `sealed`.
  - parser, right: `TryParseExact` with `m\:ss\.fff` plus a second class with `static void Main`. Wrong: comment `// TryParse`; the sample that also returns true for "1:60.000".
  - loader, right: `LOADER`; `LOADER` with `CancellationToken token = default`. Wrong: a comment naming `Loader` and `.ReadAsync(`; `path!` read without the null test; `Task.FromResult(File.ReadAllText(path))`; method named `Load`; a `//` line; an `if (...) return` without braces in a second class.
  - own test: endless `Overlaps` with `RUN_TIMEOUT_SECONDS` patched to 2: `is_interval` returns False.
  - own test: a check program that returns 0 only when the current culture is invariant and `GetCultureInfo("en-US")` works, with `LANG=de_DE.UTF-8` set: `passes_check` returns True.

- [ ] **Step 2: Run** `uv run --directory tools/local-bridge --locked python -m unittest`. Expected: the import of `code_scorers` fails.

- [ ] **Step 3: Implement `code_scorers.py`.**
  - Project file: `OutputType` `Exe`, `StartupObject` `BenchCheck`, `InvariantGlobalization` with `PredefinedCulturesOnly` `false` (so code may still name a culture), `TreatWarningsAsErrors`, as `bench.CSPROJ` otherwise.
  - `passes_check`: temporary folder with `Check.csproj`, `Code.cs`, `Check.cs`; `Check.cs` starts with one `using` per distinct `namespace` of the code. `dotnet build -nologo -o out`, then `dotnet out/Check.dll` with `cwd` the folder, `stdin`/`stdout`/`stderr` `DEVNULL`, `timeout=RUN_TIMEOUT_SECONDS`; `TimeoutExpired` is a fail.
  - Each check program is a `public static class BenchCheck` whose `Main` returns 0 only if criterion 8, 9 or 10 holds. Interval and loader use reflection: construct by the `(int, int)` constructor or else set `Start` and `End`; find the public static `...Async` method whose first parameter is a `string` and whose others are optional, and pass `Type.Missing` for those.
  - `follows_rules` checks the text rules (`\.Read\w*Async\(`, no `//`, no `if (…) return` without braces) before it builds.

- [ ] **Step 4: Run the tests.** Expected: all pass.

- [ ] **Step 5: Docs.** `local-model.md`: the benchmark runs the code the model wrote on your PC, with your rights and without a sandbox. `specs.md`: the row also names code answers.

- [ ] **Step 6: Commit** `SFGR-461: the code tasks check what the code does`.
