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
- [x] 10. Given several open pull requests, then their checks run side by side: as many at once as the machine has processors, at most 8.
- [x] 11. Given checks that end in another order than GitHub lists the pull requests, then the lines still come in the order of the list, as if one ran after the other.
- [x] 12. Given a problem that stops the whole run, such as a worktree that cannot be removed, then it starts no further check, waits for the running ones so that their worktrees are removed, prints the reason after the lines of the pull requests listed before, and exits with 1.

### What it leaves alone
- [x] 4. A pull request from a fork, or whose source repository is deleted, is never checked out or run: a line names it as skipped. That alone does not change the exit code.
- [x] 5. The checkout, its branches and uncommitted files stay unchanged, and the temporary worktrees are removed.
- [x] 8. Draft pull requests are not checked.
- [x] 9. A check gets an empty standard input: reading from it ends at once.

### Use
- [x] 7. The coordinating-subagents skill says to use it.
