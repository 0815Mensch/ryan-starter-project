# Side-by-side pull request tools Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `check-open-prs` runs its checks and `pr-status` reads its pull requests side by side, with the same results and output.

**Architecture:** One shared helper, `tools/shared/SideBySide.cs`, runs work on a fixed number of threads and gives the results in the order of the input. Both tools use it; nothing about what one check or one line does changes.

**Tech Stack:** C# on .NET 10 (`dotnet run <file>`), xUnit v3, shell mocks.

**Spec:** specs/check-open-prs/spec.md and specs/pr-status/spec.md

## Global Constraints

- Whatever fails today is still reported, with the same output.
- At most 8 at once in both tools; `check-open-prs` also no more than `Environment.ProcessorCount`.
- No `var`; no magic numbers; no flag parameters in test helpers; no `if` or loop in a test method.
- After a change in `tools/shared`, both tools carry the new `#:property SharedHash=` (the failing `SharedCodeHashTests` names the line).

## Review Focus

1. A check locks or damages its own worktree: the run stops with one line, other worktrees are removed (test in Task 1).
2. A fork or draft among the pull requests: never fetched or run, lines in list order (existing tests `Assert_a_fork_is_never_run`, `Assert_a_draft_is_not_checked`).
3. Two fetches at once would mix up `FETCH_HEAD`: fetch and `worktree add` are one locked step (conflict and failing-check tests with two pull requests, Task 1).
4. `gh` fails for every pull request: the line names the first of the list, not the first to fail (test in Task 2).

---

### Task 1: check-open-prs runs checks side by side

**Files:**
- Create: `tools/shared/SideBySide.cs`
- Modify: `tools/check-open-prs/CheckOpenPrs.cs`, `tools/pr-status/PrStatus.cs` (hash line only)
- Test: `tests/Starter.Tests/CheckOpenPrsTests.cs`

**Interfaces:**
- Produces: `internal static IEnumerable<TResult> SideBySide.Run<TItem, TResult>(IEnumerable<TItem> items, int atOnce, Func<TItem, TResult> work)`

- [ ] **Step 1: Write the failing tests**

Helpers: `PrepareRun()` (lists `_pulls`, puts the mock first on the path), `RunScriptOnProcessors(int processors)` (sets `DOTNET_PROCESSOR_COUNT`), `OpenPullRequests(int count)` (one own file each), and `_sync`, a folder under `_folder` the check scripts leave marker files in. Each check script is committed to main with `ChangeMain(file: CheckFile, ...)` before the pull requests are opened.

- `Assert_checks_run_side_by_side_and_their_lines_keep_the_order_of_the_list`: PR 4 adds `first`, PR 9 adds `second`; 2 processors. The check of `first` waits up to 30 s for the marker of `second`, sleeps 2 s, prints `saw the second` and fails; the other leaves the marker, prints `served` and fails. `Assert.Matches` on the whole output: `#4 fails ...:\nsaw the second\n#9 fails ...:\nserved\nChecked 2 ...: 2 failed.\n`. Delete the log folder.
- `Assert_no_more_checks_run_at_once_than_processors_and_never_more_than_eight` with `[InlineData(1, 1)]`, `[InlineData(16, 8)]` (processors, most): `most + 1` pull requests; the check leaves `_sync/$$`, sleeps 2, counts `_sync`, removes its marker and fails when the count is above `most`. Expect `: all pass.\n`.
- `Assert_a_worktree_that_cannot_be_removed_stops_the_run`: 2 processors; PR 4 adds `locks`, PR 9 `slow`, PR 12 `late`. `locks` waits for the marker of `slow` then runs `git worktree lock .`; `slow` leaves its marker and sleeps 3; else leaves `_sync/late`. Assert: one line starting `git failed: `, exit 1, no `_sync/late`, `git worktree list` has no `tree-9`. Delete the folder of the locked worktree.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test --filter-class Starter.Tests.CheckOpenPrsTests`
Expected: the side-by-side test and the 9-checks case fail or pass as the sequential code does (the order test fails: no `saw the second`; the worktree test fails: `tree-4` naming and `late`).

- [ ] **Step 3: Implement `SideBySide.Run`**

`Task<TResult>` objects made up front, not started; a `ConcurrentQueue` of them; `atOnce` threads that dequeue, call `RunSynchronously()` and clear the queue when the task is faulted. The iterator yields `task.GetAwaiter().GetResult()` in list order; its `finally` clears the queue and joins the threads.

- [ ] **Step 4: Use it in `CheckOpenPrs`**

`MostChecksAtOnce = 8`; `private static readonly Lock SharedGitState`. New: `int ReportEach(IReadOnlyList<PullRequest> pullRequests, string mainCommit, string folder)` returning the failed count (zips the pull requests with the results, switch on `Failed` and `Skipped`); `ICheckResult Check(PullRequest, string mainCommit, string folder)` (fork gives `Skipped`); `ICheckResult AddTree(int number, string tree)` (fetch and `worktree add` under the lock); `void RemoveTree(string tree)` (under the lock). Tree name `tree-{number}`. The summary counts the pull requests that are no fork.

- [ ] **Step 5: Run the tests until they pass, then set the hash lines and run all tests**

- [ ] **Step 6: Commit**

`SFGR-415: check-open-prs runs its checks side by side`

### Task 2: pr-status reads pull requests side by side

**Files:**
- Modify: `tools/pr-status/PrStatus.cs`
- Test: `tests/Starter.Tests/PrStatusTests.cs`, `tests/Starter.Tests/MockGh.cs`

**Interfaces:**
- Consumes: `SideBySide.Run` from Task 1.
- Produces in `MockGh`: `void HoldUntilAsked(string apiPath, string otherApiPath)` (the answer waits up to 30 s until the other path was asked, else `gh: asked alone: <path>` and exit 1), `void CountCallsAtOnce()` (each call then takes 0.5 s and notes how many run), `int ReadMostCallsAtOnce()`.

- [ ] **Step 1: Write the failing tests**

- `Assert_pull_requests_are_read_side_by_side_and_listed_in_their_order`: comments of 4 held until comments of 9 are asked; output has the line of #4, then of #9.
- `Assert_the_failure_of_the_first_pull_request_in_the_list_is_named`: the same hold, neither has comments; output is `gh failed: gh: Not Found: repos/acme/menu/issues/4/comments?per_page=100&page=1\n`, exit 1.
- `Assert_no_more_than_eight_pull_requests_are_read_at_once`: 9 pull requests, counting on; `Assert.InRange(_gh.ReadMostCallsAtOnce(), 2, 8)`.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test --filter-class Starter.Tests.PrStatusTests`
Expected: the three new tests fail (`asked alone`; most at once is 1).

- [ ] **Step 3: Implement**

`PullRequestsAtOnce = 8`; `pullRequests.Select(...)` becomes `SideBySide.Run(items: pullRequests, atOnce: PullRequestsAtOnce, work: ...)`, still `.ToList()` before writing.

- [ ] **Step 4: Run all tests, commit**

`SFGR-415: pr-status reads its pull requests side by side`
