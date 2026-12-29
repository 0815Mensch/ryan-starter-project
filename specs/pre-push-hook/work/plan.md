# Skip tests of unchanged tools and hooks Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The check runs a tool's or hook's tests only when files they read differ from `origin/main` (SFGR-535).

**Architecture:** `.githooks/select-tests.sh` prints, on one line, the names of the tests that may be skipped, and nothing where that cannot be told. `.githooks/check` leaves those out: shell tests by script name, Python by name, .NET tests with `--filter-not-class`.

**Tech Stack:** POSIX sh, git, xunit v3 on Microsoft.Testing.Platform, GitHub Actions.

**Spec:** `specs/pre-push-hook/spec.md`, criteria 1, 14, 22, 34, 38, 40 to 45.

## Global Constraints

- Shell follows `.claude/skills/coding-guidelines/clean-shell.md`.
- A green check prints at most 200 bytes (criterion 10).
- Names: `test-check.sh test-select-tests.sh test-pre-push.sh test-block-merge.sh local-bridge model-bench jira pr-status check-open-prs wait-job tool-folders`.

## Review Focus

- A test reads a file that its list in `select-tests.sh` lacks: it is skipped wrongly until CI or a full run. Each list is checked against what the tests open.
- `CHECK_ALL_TESTS` set in the environment leaks into the tests of the check and of the selection: both unset it.
- A renamed or deleted file a test reads: `--no-renames` lists the old name, so the test runs.
- All .NET tests of a module filtered out: `--ignore-exit-code 8` keeps the run green.

---

### Task 1: Selection

**Files:**
- Create: `.githooks/select-tests.sh`
- Test: `.githooks/test-select-tests.sh`

**Interfaces:**
- Produces: `sh .githooks/select-tests.sh`, run from the top folder: exit 0, one line with the space-separated names of the tests to skip, in the order of Global Constraints, or nothing.

**Inputs** (patterns of `case`, where `*` also matches `/`):

| Name | Files it reads |
|---|---|
| test-check.sh, test-select-tests.sh, test-pre-push.sh | `.githooks/*` |
| test-block-merge.sh | `.claude/hooks/*` `.claude/settings.json` |
| local-bridge | `tools/local-bridge/*` `.claude/skills/coding-guidelines/*` `.claude/skills/writing-pr-descriptions/*` `.githooks/pre-push` `.claude/hooks/block-merge.sh` `src/Starter.Core/Greeting.cs` |
| model-bench | `tools/model-bench/*` `tools/shared/*` |
| jira | `tools/jira/*` `tools/shared/*` `tests/Starter.Tests/*` |
| pr-status | `tools/pr-status/*` `tools/shared/*` `tests/Starter.Tests/*` |
| check-open-prs | `tools/check-open-prs/*` `tools/shared/*` `tests/Starter.Tests/*` `.githooks/*` |
| wait-job | `tools/wait-job/*` `tools/shared/*` `tests/Starter.Tests/*` |
| tool-folders | `tools/pr-status/*` `tools/check-open-prs/*` `tools/shared/*` `tests/Starter.Tests/*` `skills/*` `.claude/skills/*` `.agents/skills/*` `specs/pr-status/*` `specs/check-open-prs/*` |

Read by every test: `.githooks/check` `.githooks/select-tests.sh` `install.sh` `global.json` `Directory.*` `*.slnx` `.editorconfig` `.gitattributes` `.gitignore` `Analyzers.globalconfig` `CodeMetricsConfig.txt` `SonarLint.xml`

- [ ] **Step 1: Write the failing test** `test-select-tests.sh`, in the style of `test-pre-push.sh` (temporary folder, own git config, local git variables and `CHECK_ALL_TESTS` unset). A repo on a branch (and once with a detached `HEAD`) with `origin/main` set by `git update-ref`. One case per row of the table (a changed file, then the exact line wanted); a committed, a staged, an untracked, an ignored, a deleted and a renamed file; a file every test reads (all run: no output); a file of `tools/shared` (`model-bench` not named); and no output on `main`, without `origin/main`, with nothing different, with a marked file, with a quoted name (a mock `git`), with a failing `git diff` (a mock `git`), outside a repository, and with `CHECK_ALL_TESTS=yes`.
- [ ] **Step 2: Run it.** `sh .githooks/test-select-tests.sh`. Expected: FAIL, no script.
- [ ] **Step 3: Implement** with `set -eu` and `set -f`: `list_changed_files` (returns 1 where it cannot be told: `git branch --show-current`, `git rev-parse --verify --quiet refs/remotes/origin/main`, `git ls-files -v`, `git diff --name-only --no-renames refs/remotes/origin/main --` and `git ls-files --others --exclude-standard`, both with `core.quotePath=false`, each checked by hand), `list_inputs <name>`, `is_any_changed <pattern>...`.
- [ ] **Step 4: Run it.** Expected: `all pass`.

### Task 2: The check leaves them out

**Files:**
- Modify: `.githooks/check`, `.githooks/test-check.sh`, `.githooks/test-check-run-beside.sh` if a case needs it, `.github/workflows/ci.yml`

**Interfaces:**
- Consumes: the line of `select-tests.sh`.

- [ ] **Step 1: Write the failing tests** in `test-check.sh`: copy `select-tests.sh` into the mock repo, add `.githooks/test-select-tests.sh` to `hook_tests`, unset `CHECK_ALL_TESTS`. New cases on a branch with `origin/main` set: only `tracked.txt` differs (pass, the line `Skipped, same as origin/main: <all names>`, no hook test output, no Python tests, `test` gets the filters and `--ignore-exit-code 8`, at most 200 bytes); a file of `tools/jira` differs (no filter for Jira); a file of `tools/local-bridge` differs (Python tests run); only a file of `.claude/hooks` differs (`test-block-merge.sh` runs and a broken one fails the check, the other shell tests are left out); `CHECK_ALL_TESTS=yes` (everything, no filter). In `test-check-run-beside.sh`, the mock of `test-select-tests.sh` fails unless `test-check.sh` has left its ended mark; in the `beside` case every mock leaves that mark, so the order is asserted there.
- [ ] **Step 2: Run** `sh .githooks/test-check.sh`. Expected: the new cases fail.
- [ ] **Step 3: Implement.** In `check`: `skipped_tests=$(sh .githooks/select-tests.sh)`, printed if not empty as `Skipped, same as origin/main: $skipped_tests`; `is_due <name>`; `run_in_one_piece` passes over a script whose name is not due; `test-select-tests.sh` runs after `test-check.sh`; the Python tests only if due; `dotnet test` gets `--filter-not-class` with `Starter.Tests.Jira*`, `Starter.Tests.PrStatusTests`, `Starter.Tests.CheckOpenPrsTests`, `Starter.Tests.WaitJobTests`, `Starter.Tests.ToolFolderTests`, `ModelBench.*`, `Toolshed.*` for the skipped names, and then `--ignore-exit-code 8`. In `ci.yml`: triggers `schedule` (`cron: '23 4 * * 1'`) and `workflow_dispatch`, and `CHECK_ALL_TESTS: yes` in the `env` of the workflow.
- [ ] **Step 4: Run** `sh .githooks/test-check.sh`. Expected: `all pass`.

### Task 3: Docs

**Files:**
- Modify: `docs/wiki/testing.md`, `README.md`, `docs/setup-guide.md`, `.claude/skills/writing-code-well/SKILL.md` ("The full check"; criterion 45 too)

- [ ] Say in each that the check skips the tests of unchanged tools and hooks, that `CHECK_ALL_TESTS=yes sh .githooks/check` runs all, and, in `testing.md`, that CI runs all, also weekly (GitHub turns the schedule off after 60 days without activity). In the setup guide: four tests and `select-tests.sh` in "Keep in the new check", and the sample's path in `select-tests.sh`.
- [ ] Commit `SFGR-535: The check runs a tool's or hook's tests only when their files differ from main`.
