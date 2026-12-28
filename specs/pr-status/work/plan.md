# Named pull requests Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `pr-status` and `check-open-prs` report only on the pull requests named by number.

**Architecture:** one shared file holds the rule for the numbers; each tool chooses from its own list and prints its own line for a missing number. `check-open-prs` already takes numbers (commit f61392e): its own parsing and choosing move to the shared file.

**Tech Stack:** C# file-based apps, xunit.v3, the mock `gh` of the tests.

**Spec:** specs/pr-status/spec.md and specs/check-open-prs/spec.md

## Global Constraints

- Without numbers both behave as before.
- No other option or filter.
- A tool that uses `tools/shared` carries the folder's current `SharedHash`.

## Review Focus

None found beyond the tests below: repeated number, draft, fork, unknown number, no open pull request, non-number and too large number each have one.

---

### Task 1: Both tools take pull request numbers

**Files:**
- Create: `tools/shared/PullRequestNumbers.cs`
- Modify: `tools/pr-status/PrStatus.cs`, `tools/check-open-prs/CheckOpenPrs.cs`
- Modify: `.claude/skills/coordinating-subagents/SKILL.md` (lines 24 and 45), `docs/wiki/specs.md` (the two rows)
- Create: `tests/Starter.Tests/PrStatusTests.Named.cs`, `tests/Starter.Tests/CheckOpenPrsTests.Named.cs`
- Modify: `tests/Starter.Tests/PrStatusTests.cs` (`partial`; `RunScript` and `PrepareRun` take `params string[] arguments`), `tests/Starter.Tests/CheckOpenPrsTests.cs` (`PrepareRun` takes them)

**Interfaces:**
- Produces, in `namespace Tools`:
  - `static int PullRequestNumbers.Run(string[] arguments, Func<List<int>, int> report)`
  - `static PullRequestChoice<T> PullRequestNumbers.Choose<T>(List<T> listed, List<int> numbers, Func<T, int> readNumber)`
  - `record PullRequestChoice<T>(List<T> Chosen, List<int> Missing)`

- [ ] **Step 1: Write the failing tests**

In `PrStatusTests.Named.cs` (`#N` lines as in the existing tests):
  - `Assert_only_the_named_pull_requests_get_a_line`: open 4, draft 9, 12; only 9 and 12 have answers; arguments `12 9 12` give the lines of 9 then 12, exit 0.
  - `Assert_a_number_that_is_not_open_is_said_before_the_others`: open 4; `99 4 98` gives `#99 is not an open pull request: not listed`, the same for 98, then the line of 4; exit 1.
  - `Assert_only_missing_numbers_give_only_their_lines` (theory, 0 and 1 other open): `99` gives just its line; exit 1.
  - `Assert_an_argument_that_is_no_number_reads_nothing`: `4 abc -3 0 99999999999` gives `Not a pull request number: abc, -3, 0, 99999999999`; exit 1.
  - `Assert_a_failed_read_gives_only_its_reason_also_with_a_missing_number`: open 4 without answers; `4 99` gives one `gh failed:` line; exit 1.

In `CheckOpenPrsTests.Named.cs`:
  - `Assert_only_the_named_pull_requests_are_checked`: open 4, 9 (fails the check, no comments answer), 12; `12 4 12` gives lines 4 then 12 and `Checked 2 ... : all pass.`; exit 0.
  - `Assert_a_number_that_is_not_open_and_ready_is_said_and_the_others_are_checked`: open 4, draft 9; `4 9 99` gives `#9 is not an open ready pull request: not checked`, the same for 99, the line of 4, `Checked 1 ...: 2 not checked.`; exit 1.
  - `Assert_a_failed_check_and_a_missing_number_are_counted_apart`: 4 fails; `4 99` ends `: 1 failed, 1 not checked.`
  - `Assert_a_named_fork_is_skipped`: `4` on a fork gives the skipped line and `Checked 0 ...: all pass.`; exit 0.
  - `Assert_an_argument_that_is_no_number_checks_nothing`: `4 abc 0` with no list answered gives `Not a pull request number: abc, 0`; exit 1.

- [ ] **Step 2: Run the tests to see them fail**

Run: `dotnet test -c Release`
Expected: the new pr-status tests fail, and the check-open-prs tests that expect `not checked` in the last line.

- [ ] **Step 3: Implement**

`PullRequestNumbers` as in "Interfaces" (the message and the number rule move from `CheckOpenPrs`). `PrStatus.Main(string[] arguments)` calls `Run` inside its `try`; it chooses before `SideBySide.Run`, exits 1 when `Missing` is not empty. `CheckOpenPrs` calls `Run` and `Choose` (from the ready ones), drops `IsPullRequestNumber`, `ParseNumber`, `ChooseChecked`, `NotReady`; its last line comes from `static string Summarize(int failedCount, int missingCount)`, a switch over the pair; `CheckAndReport` counts only failed checks. Write the new `SharedHash` the hash test names into both tools.

- [ ] **Step 4: Run the check**

Run: `sh .githooks/check`
Expected: PASS

- [ ] **Step 5: Update the usage lines and commit**

`SKILL.md` line 24 keeps its text; line 45 says that numbers after `--` list only those and what exits with 1. `docs/wiki/specs.md` rows mention named numbers. Commit: `SFGR-416: The scripts report only on the pull requests named by number`
