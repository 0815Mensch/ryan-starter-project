# Faster full check Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The full check runs more side by side and still runs every test (SFGR-531).

**Architecture:** Three independent speed-ups (xunit parallel mode, thread pool in one Python test, background jobs in the check) plus a settable Jira time limit, so that one test no longer waits 30 s.

**Tech Stack:** `sh`, C#/.NET 10 with xunit.v3 4.0.4 (Microsoft.Testing.Platform), Python `unittest`.

**Spec:** `specs/pre-push-hook/spec.md` (38, 39), `specs/jira/spec.md` (15)

## Global Constraints

- Same tests and steps as before; the check fails when any of them fails, with its output.
- No test skipped or deleted. No parallelism added to ModelBench.
- Allowed files: `.githooks/check`, `.githooks/test-check.sh`, test projects and their settings, `tools/local-bridge/test_bench.py`, `tools/jira`, the two specs. Not `.githooks/test-check-side-by-side.sh`: new cases go into `test-check.sh`, after the line that sources it.
- One branch, one PR; one commit `SFGR-531: <summary>` per task.

## Review Focus

1. A new computer: several tests `dotnet run` the same tool file with no build yet. Expected: all pass. Task 2 runs the suite with the run-file cache empty.
2. A loaded computer: tests that wait or measure time. Expected: pass. Task 2 runs the suite 3 times in a row.
3. A mock script written and started while other tests start programs (`Text file busy`). Expected: all pass; same 3 runs.
4. Ctrl-C while the hook tests run. Expected: they stop. Task 4 tests it.
5. A restore or build error while a hook test runs. Expected: the check ends after it. Task 4 tests it.

---

### Task 1: Jira time limit (jira 15)

**Files:** `tools/jira/JiraSite.cs`, `tools/jira/Jira.cs`, `tests/Starter.Tests/{JiraTimeoutTests.cs,JiraScript.cs,Starter.Tests.csproj}`

**Interfaces:** `JiraSite.TimeLimitVariable = "JIRA_SECONDS_TO_ANSWER"` (public const); `public static TimeSpan ReadTimeLimit(string? setting)`: `null` (unset) and `""` give 30 s, digits only from 1 to 3600 give that many seconds, else `ProblemException(ExitCode.WrongUsage, "JIRA_SECONDS_TO_ANSWER is not a whole number from 1 to 3600.")`. Constructor `JiraSite(Uri address, AuthenticationHeaderValue? login, TimeSpan timeLimit)`; `Connect()` passes `ReadTimeLimit(Environment.GetEnvironmentVariable(JiraSite.TimeLimitVariable))`, so that the test covers unset too. The "No answer" line reads the seconds from the limit in use.

- [ ] **Step 1: Failing tests.** `Starter.Tests.csproj` links `../../tools/jira/JiraSite.cs`. `JiraSettings` gets `string? SecondsToAnswer = null`, `JiraScript.Run` sets or removes the variable. In `JiraTimeoutTests`:
  - `Assert_a_silent_jira_is_a_problem_after_the_set_time_limit` (was `..._after_30_seconds`): setting `"2"`, output `"No answer from 127.0.0.1 within 2 seconds.\n"`, exit `Refused`.
  - `[Theory] Assert_the_time_limit_follows_the_setting`: `(null, 30)`, `("", 30)`, `("1", 1)`, `("3600", 3600)` against `JiraSite.ReadTimeLimit`.
  - `[Theory] Assert_another_time_limit_is_wrong_usage`: `"0"`, `"3601"`, `"soon"` through the script: the line above, exit `WrongUsage`, no request.
- [ ] **Step 2:** `dotnet test --project tests/Starter.Tests`: the build fails, `ReadTimeLimit` does not exist.
- [ ] **Step 3: Implement**, and set the `ToolHash` line of `Jira.cs` to what `SharedCodeHashTests` asks for.
- [ ] **Step 4:** Same command: PASS. **Step 5:** Commit.

### Task 2: Starter.Tests side by side (39, first half)

**Files:** Create `tests/Starter.Tests/xunit.runner.json`; modify `Starter.Tests.csproj` (copy it to the output).

- [ ] **Step 1:** Before adding the file, with Task 1 in, time `dotnet test --project tests/Starter.Tests` 3 times.
- [ ] **Step 2:** Add the file: `parallelMode` `all` and `maxParallelThreads` `8`.
- [ ] **Step 3:** Empty the run-file cache of `dotnet run <file>.cs`, then `dotnet test --project tests/Starter.Tests`: PASS, then twice more: PASS, the last two runs each shorter than the fastest of Step 1. A collision on one tool is fixed in the tests: build that tool once (`Lazy`, as `JiraScript`) and run it with `--no-build`.
- [ ] **Step 4:** Commit.

No unit test: the proof is the timing.

### Task 3: Sample compiles side by side (39, second half)

**Files:** `tools/local-bridge/test_bench.py`

- [ ] **Step 1:** In `test_answer_checks_tell_right_answers_from_wrong_ones`, submit every `check(answer)` of `cases` to a `concurrent.futures.ThreadPoolExecutor(max_workers=os.cpu_count())`, then assert each result in its own `subTest`, naming check, expected verdict and answer, so a raising check stays in its `subTest`. Gather inside `try`, with `executor.shutdown(cancel_futures=True)` in `finally`, so that Ctrl-C starts no queued compile (criterion 34).
- [ ] **Step 2:** `uv run --directory tools/local-bridge --locked python -m unittest test_bench`: PASS, shorter than before. Turn one expected verdict around once: that subtest fails. Send SIGINT to the test's process group during the compiles once: it ends after the running ones, and no `dotnet build` starts after it.
- [ ] **Step 3:** Commit.

### Task 4: Hook tests beside restore and build (38)

**Files:** `.githooks/check`, `.githooks/test-check.sh`

**Interfaces:** In `check`, `run_in_one_piece <script>...` runs the scripts one after another with `env --default-signal=INT sh`, stops at the first failure and prints their output at its end. Three background jobs: `check-shell.sh` then `test-check.sh`; `test-pre-push.sh`; `test-block-merge.sh`. `trap 'wait' EXIT` before them. All are waited for after `dotnet msbuild`, before the tests start; one failure ends the check.

- [ ] **Step 1: Failing tests** in `test-check.sh`:
  - `expect_finding`: "dotnet ran" becomes "no `dotnet test` ran".
  - a broken hook test: also no `dotnet test` ran, and no Python tests: the mock `uv` leaves a mark, which must be absent.
  - everything beside everything: mocks leave mark files and wait for each other's. Mock restore waits for shellcheck and both hook tests; mock shellcheck (in a mock `XDG_CACHE_HOME`) waits for restore and both hook tests; both hook tests and the test of the check wait for the mock build, which waits for the test of the check. Passes, and each hook test's two output lines stay together. The mock shellcheck leaves an "ended" mark after its waits, and the mock test of the check fails if that mark is absent when it starts (it runs after shellcheck).
  - build error while a hook test still sleeps: refused, and that test has ended when the check has.
  - Ctrl-C to the process group while the hook tests sleep: none of them ends its sleep.
- [ ] **Step 2:** `sh .githooks/test-check.sh`: FAIL on the new cases.
- [ ] **Step 3: Implement.** **Step 4:** Same command: `all pass`. **Step 5:** Commit.
