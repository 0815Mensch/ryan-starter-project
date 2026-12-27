# check-open-prs

## Description
While CI is skipped, every open pull request is checked against current main after each merge. `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)`, run inside a clone, does it: it brings current main into each pull request in a temporary worktree of its own, runs `sh .githooks/check`, several pull requests side by side, and reports only what fails. It never pushes, comments or fixes.

## Acceptance criteria

### Results
- [x] 1. Given open pull requests that merge with the current `origin/main` and pass the check, then it prints only one line with how many were checked, and exits with 0.
- [x] 2. Given one that conflicts with main, then it names the pull request and the conflicting files, and exits with 1.
- [x] 3. Given one whose check fails after the merge, then it names the pull request, the last 15 lines of the output and a log file with all of it, and exits with 1. The others are still checked.
- [x] 6. When main, the list or a pull request cannot be fetched, it says so and exits with 1; it never reports that one as passed.

### Speed
- [ ] 10. Given several open pull requests, then their checks run side by side: as many at once as the machine has processors, at most 8.
- [ ] 11. Given checks that end in another order than GitHub lists the pull requests, then the lines still come in the order of the list, as if one ran after the other.
- [ ] 12. Given a problem that stops the whole run, such as a worktree that cannot be removed, then it starts no further check, waits for the running ones so that their worktrees are removed, prints the reason after the lines of the pull requests listed before, and exits with 1.

### What it leaves alone
- [x] 4. A pull request from a fork, or whose source repository is deleted, is never checked out or run: a line names it as skipped. That alone does not change the exit code.
- [ ] 5. The checkout, its branches and uncommitted files stay unchanged, and the temporary worktrees are removed.
- [x] 8. Draft pull requests are not checked.
- [x] 9. A check gets an empty standard input: reading from it ends at once.

### Use
- [x] 7. The coordinating-subagents skill says to use it.

## Scope
In: running the checks side by side. Out: a change to what one check does (`.githooks/check`), reusing build output between checks, and skipping a pull request that passed before: the run follows a merge, so main has changed for all of them, and a check can fail anew for reasons outside both commits, such as a new warning about a package.
Assumptions: a check does not depend on being the only one on the machine. The limit of 8 is the most that was measured.

## Design
- `tools/shared/SideBySide.cs`: `static IEnumerable<TResult> Run<TItem, TResult>(IEnumerable<TItem> items, int atOnce, Func<TItem, TResult> work)` runs `work` on `atOnce` threads of its own, takes the items in order and gives the results in that order, each as soon as it and all before it are done. When `work` throws, no further item starts, and the enumeration throws that exception at the item's place after the running ones have ended.
- `CheckOpenPrs` gives it the pull requests that are not drafts; `atOnce` is the smaller of `Environment.ProcessorCount` and 8. Each has the worktree `tree-<number>` and the log `<number>.log` in the run's temporary folder.
- Git's shared state (`FETCH_HEAD`, the list of worktrees) is used by one thread at a time: fetch together with `worktree add`, and `worktree remove`.
- Performance, measured on 4 cores, every check passing: one check takes 45 s alone; 4 side by side take 77 s together and about 2 GB of memory; 8 side by side take 148 s and about 3.6 GB.

## Slices
1. `SideBySide` and `CheckOpenPrs` use it - tests: 5, 10, 11, 12.
