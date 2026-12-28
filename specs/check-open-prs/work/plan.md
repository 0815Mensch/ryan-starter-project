# check-open-prs --update Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `--update <numbers>` merges current main into named pull request branches and pushes those that pass.

**Architecture:** The tool keeps its flow (worktree per pull request, one line each). With `--update` it commits the merge and leaves the check to the pre-push hook of the push; a guard refuses to start unless that hook is installed. The entry file would pass the build's 300-line limit, so the tool gets two more files in its folder, compiled by its `Directory.Build.targets`; the entry file carries their hash (`ToolHash`), kept by a test, so `dotnet run` rebuilds. No shared file changes.

**Tech Stack:** .NET file-based program, git, `gh api`, xunit.

**Spec:** `specs/check-open-prs/spec.md`

## Global Constraints

- Never force: no `--force`, `--force-with-lease` or `+` in the push refspec. `.githooks/pre-push` is not changed and never bypassed.
- Without `--update` the output and behaviour are as before.
- Edit only `tools/check-open-prs/**`, `tests/Starter.Tests/CheckOpenPrsTests*.cs`, `tests/Starter.Tests/MockPulls.cs`, `tests/Starter.Tests/SharedCodeHashTests.cs`, the spec, one sentence in `.claude/skills/coordinating-subagents/SKILL.md`.
- coding-guidelines and clean-csharp.md apply; complexity at most 10.

## Review Focus

- A check whose own output holds hook refusal lines (this repository's hook tests): only the line naming the pushed commit counts. Covered by the exact-line match in the failing-check test (see its row).
- A branch deleted after the pull request list was read: it is not created again (test).
- Main moving between the tool's fetch and the hook's fetch (test).
- `core.hooksPath` pointing elsewhere: the guard asks git for the path it will run (test).
- The tool started from its own folder, not the clone's root: paths from git are absolute (guard test runs from a subfolder).

---

### Task 1: `--update`

**Files:**
- Modify: `tools/check-open-prs/CheckOpenPrs.cs` (list, choose, report, comments, worktrees)
- Create: `tools/check-open-prs/TreeCheck.cs` (verdicts, merging main into a worktree, running the check, writing a log)
- Create: `tools/check-open-prs/BranchUpdate.cs` (the hook guard, the merge commit, the push and reading a refusal)
- Modify: `tools/check-open-prs/Directory.Build.targets` (compile the two files)
- Modify: `tests/Starter.Tests/SharedCodeHashTests.cs`
- Modify: `tests/Starter.Tests/MockPulls.cs`
- Create: `tests/Starter.Tests/CheckOpenPrsTests.Update.cs`
- Modify: `.claude/skills/coordinating-subagents/SKILL.md` ("Pull requests and branches")

**Interfaces:**
- `MockPulls.Add(int number, bool isDraft, string? headRepository, string sha, string baseBranch = "main")`; `ListedBranch(ListedRepository? Repo, string Sha, string Ref)`, head ref `pull-<number>`.
- In the tool: `PullRequest` gains `string Branch` (`head.ref`) and `string BaseBranch` (`base.ref`). In `TreeCheck.cs`: `abstract record Verdict(string State, string Report)` with `Passed(string Report = "")`, `Failed(string Report)`, `MergeRefused(string Report)` (state `failed`: git stopped the merge without a conflict) and `Unknown(string Report)` (state `unknown`); a line appends the report, and everything but `Passed` counts as failed. With `--update`, `MergeRefused` becomes `Unknown("not pushed, cannot take main: …")`; without it the line is as before.
- `static bool BranchUpdate.IsHookInstalled(string mainCommit)`: `git rev-parse --path-format=absolute --git-path hooks/pre-push`; the file exists, is executable (not asked on Windows) and equals `git show <mainCommit>:.githooks/pre-push`, line endings normalised.
- `static Verdict BranchUpdate.Push(string commit, string branch, string log)`: `git push --no-follow-tags origin <commit>:refs/heads/<branch>`, run in the clone. Exit 0: `Passed("pushed <7>")`. Error line exactly `pre-push: refused, <commit> does not pass with origin/main merged`: `Failed("not pushed, fails the check with main, …")`; `… does not merge with origin/main`: `Failed("not pushed, conflicts with main, …")`; else `Unknown("not pushed, the push was refused, …")`. Each with the log file and last 15 lines, as the check writes them (one method in `TreeCheck`).
- The entry file has `#:property ToolHash=<hash>` over the other `.cs` files of its folder, computed as `SharedHash` is. New test `Assert_each_tool_with_more_files_carries_their_hash` in `SharedCodeHashTests`.

- [ ] **Step 1: Write the failing tests** in `CheckOpenPrsTests.Update.cs`. Setup helper: main gets `global.json` (`{}`), the repository's real `.githooks/pre-push`, and a check that appends a line to `<markers>/checks` and then does what `Check` does; the hook is copied to the clone's `.git/hooks/pre-push`, executable; `user.name`/`user.email` set in the clone. A helper opens a pull request and pushes its branch `pull-<n>` to origin.

| Test | Assertions |
|---|---|
| `Assert_an_update_merges_main_and_pushes_after_one_check` | line `#4 <old> check:passed review:no proof:no pushed <new>`; origin `pull-4` has parents old head and main; one line in `checks`; with an uncommitted file in the clone, its branches, HEAD, status and worktrees are as before; no `check-open-prs-*` folder is left; exit 0 |
| `Assert_a_conflicting_branch_is_neither_checked_nor_pushed` | `check:failed … not pushed, conflicts with main: menu.txt`; origin branch unchanged; no `checks` file; exit 1 |
| `Assert_a_branch_that_fails_the_check_is_not_pushed_and_the_next_one_is` | the check also echoes `pre-push: refused, x does not merge with origin/main`; checkout and worktrees as before, the folder with the log stays; `check:failed … not pushed, fails the check with main, all output in `; log holds `step 1`; #4 unchanged, #9 pushed; two lines in `checks`; `: 1 failed.` |
| `Assert_a_branch_that_has_main_is_checked_once_and_not_pushed` | ends `check:passed review:no proof:no has main already, nothing pushed`; one line in `checks` |
| `Assert_without_the_option_nothing_is_pushed` | origin refs equal before and after |
| `Assert_updates_run_one_at_a_time` | `DOTNET_PROCESSOR_COUNT=2`; check does `mkdir <markers>/running || exit 1; sleep 1; rmdir` it; two branches, both `pushed` |
| `Assert_the_option_without_numbers_does_nothing` | output `--update needs pull request numbers\n`; exit 1; origin refs equal |
| `Assert_a_fork_and_a_branch_on_another_base_are_left_alone` | `#4 skipped: from a fork`, `#9 skipped: its base is lower, not main`; `Checked 0`; no `checks`; exit 0 |
| `Assert_nothing_is_updated_without_the_hook_of_main` (theory: missing, changed, not executable, `core.hooksPath` elsewhere; tool started in a subfolder) | one line starting `Nothing updated: `, naming `sh .githooks/install`; exit 1; origin refs equal |
| `Assert_the_hook_of_main_is_found_from_a_subfolder` | started in a subfolder, `pushed` |
| `Assert_a_push_the_server_refuses_is_unknown` | origin `pre-receive` exits 1; `check:unknown … not pushed, the push was refused`; `: 1 failed.`; exit 1 |
| `Assert_a_branch_without_global_json_is_not_pushed` | `check:unknown … not pushed, without global.json the pre-push hook would not check it` |
| `Assert_main_moving_during_the_run_is_reported_as_a_conflict` | a `post-merge` hook in the clone moves origin's main to a conflicting commit; `check:failed … not pushed, conflicts with main`; branch unchanged |
| `Assert_a_merge_git_stops_is_unknown` | a `pre-merge-commit` hook in the clone exits 1; `check:unknown … not pushed, cannot take main`; branch unchanged |
| `Assert_a_deleted_branch_is_not_created_again` | `could not be fetched: `; origin has no `pull-4` branch |

- [ ] **Step 2: Run** `dotnet test -c Release` — the new tests fail.
- [ ] **Step 3: Implement** in the tool folder:
  - `Main` takes `--update` out of the arguments before `PullRequestNumbers.Run`.
  - `CheckAll`: without numbers print `--update needs pull request numbers`, return 1, before any fetch. After fetching main: without the hook print `Nothing updated: the pre-push hook git would run is not main's, so a push would not be checked. On an up-to-date main, run: sh .githooks/install`, return 1.
  - Skipped outcomes carry their reason; `Checked <n>` counts the outcomes that are not skipped. With `--update` one at a time.
  - Update: fetch `refs/heads/<Branch>`; `git merge -q --no-ff -m "Merge main into <branch>"` under the user's identity; head unchanged: `RunCheck`, pass report `has main already, nothing pushed`; no `global.json` in the new head: `Unknown`; else remove the worktree, then `BranchUpdate.Push`. Failures found before the push get the prefix `not pushed, `.
- [ ] **Step 4: Run** `dotnet test -c Release` — PASS.
- [ ] **Step 5: Add the skill sentence:** ``With `--update` before the numbers it also merges main into those branches and pushes each one that passes, so no review or proof comment names their new head.``
- [ ] **Step 6: Run** `sh .githooks/check`, **commit** `SFGR-494: check-open-prs brings named pull requests up to date with main`.
