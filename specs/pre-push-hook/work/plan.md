# Push skips a passed check Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A push does not rerun the check on files that already passed it with the current `origin/main`.

**Architecture:** `.githooks/passed-check.sh` keeps one empty file per pass in the git common folder, named by tree and `origin/main` commit. `.githooks/check` writes it, `.githooks/pre-push` asks for it.

**Tech Stack:** POSIX `sh`, git

**Spec:** specs/pre-push-hook/spec.md

## Global Constraints

- Shell: `.claude/skills/coding-guidelines/clean-shell.md`; shellcheck finds nothing.
- A green check prints at most 200 bytes (criterion 10): recording is silent.
- The refusal line of `.githooks/pre-push` and its refusal texts stay (criterion 16, `tools/check-open-prs` reads them).
- The full check is run by the push only (writing-code-well, "The full check"); single test scripts may be run.

## Review Focus

- A commit without `.githooks/passed-check.sh` (older branch): the check runs, the push is not refused. Test in Task 1, step 1.
- An empty remote without `main`: the record is named `none`, the push works as before. Test in Task 1, step 1.
- A pass recorded in a linked worktree is found from the main one. Covered by the hook's own run, which is in a linked worktree.
- `status.showUntrackedFiles=no` in the user's git settings: an untracked file still blocks the record. Test in Task 1, step 2.

---

### Task 1: The check records its pass, the hook skips what is recorded

**Files:**
- Create: `.githooks/passed-check.sh`
- Modify: `.githooks/check`, `.githooks/pre-push`, `.claude/skills/writing-code-well/SKILL.md` ("The full check"), `README.md:25`
- Test: `.githooks/test-pre-push.sh`, `.githooks/test-check.sh`

**Interfaces:**
- `sh .githooks/passed-check.sh start`: prints `<tree of HEAD>-<origin/main commit or none>` if the run can count (criterion 32), else an empty line, and deletes that record. Exit 0.
- `sh .githooks/passed-check.sh record <name>`: writes `<git common folder>/passed-checks/<name>` if `<name>` is not empty and the checkout still gives it. Exit 0.
- `sh .githooks/passed-check.sh find <main commit or empty>`: exit 0 if `passed-checks/<tree of HEAD>-<commit or none>` exists, else 1. Prints nothing.
- An unknown first argument: message on stderr, exit 1.

- [ ] **Step 1: Failing hook tests** in `test-pre-push.sh`. The mock check becomes: `start`, one line into `$CHECK_LOG`, fail if `broken` exists, `record`. Copy `passed-check.sh` next to `pre-push`. Helpers: `expect_run <name> <refs>` and `expect_skip <name> <refs>` push and assert that `$CHECK_LOG` got one line or none, the latter also that the output says `not run again`. Cases:
  - a passed commit pushed to a second ref: skip (30)
  - the same files with another commit message: skip (30)
  - a branch behind main pushed, then pushed to a second ref: run, skip (30)
  - `sh .githooks/check` by hand on a clean branch with main in it, then push: skip (30)
  - the same hand run on a commit with a conflict marker line, then push: refused (3, 30)
  - another commit with other files: run (31)
  - an empty commit on `origin/main` after a pass: run (31)
  - a failing commit pushed, then pushed again (the refused ref does not exist): the check runs both times, both refused (33)
  - a commit that removed `passed-check.sh` and has a check that only logs, pushed to two refs: run, run (31)
  - empty remote: a commit pushed twice to two refs that are not `main`, the local `origin/main` ref deleted first: run, skip

- [ ] **Step 2: Failing check tests** in `test-check.sh`, which copies `passed-check.sh` too. Cases, each starting without records:
  - green on a clean checkout: recorded as `<tree>-none` (32)
  - an ignored file: recorded (32)
  - a changed file, a staged one, an untracked one (also with `status.showUntrackedFiles=no`), `assume-unchanged`, `skip-worktree`: not recorded (32)
  - the mock `dotnet test` edits a tracked file, or commits one: not recorded (32)
  - `refs/remotes/origin/main` not in HEAD: not recorded; in HEAD: recorded with its commit (32)
  - build error, failing test: not recorded, and an earlier record of the same files is gone (33)
  - an untracked file, or a changed one, at the start that the mock `dotnet test` removes or restores, so the end is clean: not recorded (32)
  - the check run as `env --default-signal=INT bash .githooks/check`, the mock `dotnet msbuild` sends `INT` to `$PPID` and exits 0: refused, not recorded. Only bash goes on without the trap; `env` makes the case work also where the test runs with `INT` ignored (33)

- [ ] **Step 3: Run both test scripts, see the new cases fail**

Run: `sh .githooks/test-pre-push.sh; sh .githooks/test-check.sh`
Expected: `FAIL` lines, exit 1

- [ ] **Step 4: Implement**
  - `passed-check.sh`: `set -eu`. Committed files only means: `git status --porcelain --untracked-files=normal --ignore-submodules=none` prints nothing and every line of `git ls-files -v` starts with `H`; a failing git command means no. With `refs/remotes/origin/main`, it must be an ancestor of HEAD (`git merge-base --is-ancestor`). The folder is under `git rev-parse --git-common-dir`.
  - `check`: `trap 'exit 1' INT TERM` after `set -eu`, with a comment that bash, the `sh` of Git for Windows, drops a Ctrl-C the running program handles; `start` before `check-shell.sh`, `record` as the last line.
  - `pre-push`: `find_base` sets `base` to the commit (`git rev-parse refs/remotes/origin/main`). In `check_commit`, after the two existing refusals: if the tree has `passed-check.sh` and `find "$base"` succeeds there, print `pre-push: <ref> already passed the check with this origin/main, not run again` to stderr, else run the check.

- [ ] **Step 5: Run both test scripts, see them pass**

Run: `sh .githooks/test-pre-push.sh && sh .githooks/test-check.sh`
Expected: `all pass` twice

- [ ] **Step 6: Docs.** writing-code-well "The full check": a run by hand on a committed checkout with `origin/main` merged in counts for the push; where the push says `not run again`, do not run it once more, and the Proof of testing quotes that message and, where its output is at hand, the run that passed. README line 25: add that files which passed with that `main` are not checked again. `docs/setup-guide.md` stays: it is outside the allowed paths, and `test-check.sh` fails for a rewritten check without the record lines; the PR names it under "Not included".

- [ ] **Step 7: Commit** `SFGR-514: A push does not rerun the check on files that already passed it`
