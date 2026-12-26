# Silent check Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `.githooks/check` prints only what is wrong and runs the hook tests.

**Architecture:** The check stays one `set -e` shell script. A shell test runs a copy of it in a temporary git repo with a mock `dotnet`.

**Tech Stack:** POSIX sh, git, .NET 10 SDK.

**Spec:** specs/pre-push-hook/spec.md

## Global Constraints
- A green check prints at most 200 bytes.
- `.github/workflows/ci.yml` is not changed.

## Review Focus
None found beyond the tests below.

---

### Task 1: Quiet check

**Files:**
- Create: `.githooks/test-check.sh`
- Modify: `.githooks/check`

**Interfaces:**
- Produces: `test-check.sh` exits 0 and prints `all pass`, or prints `FAIL <case>` and the output and exits 1.

- [ ] **Step 1: Write the failing test.** In a temporary folder (with `GIT_CONFIG_GLOBAL`, as `test-pre-push.sh` does): a git repo with a copy of `check` and a committed `tests/packages.lock.json`; a mock `dotnet` first on `PATH` that logs its arguments, prints noise unless its arguments make it quiet, and fails or changes the lock file as the environment variable `MOCK` says. Cases:
  - green: exit 0, at most 200 bytes, the log has `-p:Configuration=Release` for `msbuild` and `-c Release --no-build` for `test`
  - build error: not 0, the error line once, `test` not run
  - failing test: not 0, the output has the test's name and message
  - package missing (locked restore prints NU1004 and fails): not 0, output has `NU1004`
  - package left over (forced restore rewrites the lock file): not 0, output has the file's path and `commit the restored file`
- [ ] **Step 2: Run** `sh .githooks/test-check.sh`. Expected: FAIL (the green case prints noise, among others).
- [ ] **Step 3: Implement** the commands of the spec's Design in `check`: `export DOTNET_NOLOGO=1`; both restores with `-v q`; `git diff --name-only --exit-code -- '**/packages.lock.json'` or the message; `dotnet msbuild ...`; `output=$(dotnet test -c Release --no-build --no-progress --no-ansi 2>&1) || { printf '%s\n' "$output"; exit 1; }`.
- [ ] **Step 4: Run** `sh .githooks/test-check.sh` (Expected: `all pass`) and `sh .githooks/check` (Expected: exit 0, no output).
- [ ] **Step 5: See the real `dotnet` by hand.** Plant one fault at a time, run `sh .githooks/check`, record exit code and output, revert: a build error (once, with file and line), a failing test (name and message), a package added to a project file and a `PackageReference` removed from one (both fail with a message).
- [ ] **Step 6: Commit** `SFGR-306: Print only what is wrong in the check`

### Task 2: Run the hook tests

**Files:**
- Modify: `.githooks/check`, `.githooks/test-check.sh`, `docs/wiki/testing.md`

- [ ] **Step 1: Write the failing test.** The temporary repo gets mock `.githooks/test-pre-push.sh`, `.claude/hooks/test-block-merge.sh` and `.githooks/test-check.sh`; case per file: it prints `FAIL mock` and exits 1, then the check is not 0 and prints `FAIL mock`. The green case still is at most 200 bytes with all three printing `all pass`.
- [ ] **Step 2: Run** `sh .githooks/test-check.sh`. Expected: FAIL.
- [ ] **Step 3: Implement:** after the `dotnet` presence test, `sh .githooks/test-pre-push.sh`, `sh .claude/hooks/test-block-merge.sh`, `sh .githooks/test-check.sh`. In `testing.md`, the two "by hand after changing it" cells become "run by the check", a row for `test-check.sh` is added, and the "Lock files, build, tests" row also names the hook tests.
- [ ] **Step 4: Run** `sh .githooks/check`. Expected: exit 0, three lines `all pass`.
- [ ] **Step 5: Commit** `SFGR-306: Run the hook tests in the check`
