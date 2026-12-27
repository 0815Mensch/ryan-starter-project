# check-open-prs

## Description
While CI is skipped, every open pull request that is ready (not a draft) and not from a fork is checked against current main after each merge. `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)`, run inside a clone, does it: it brings current main into each pull request in a temporary worktree and runs `sh .githooks/check`. It prints one line for each pull request it checks: its number, the commit checked, the result, and whether its review result and Proof of testing comments name that commit. It never pushes, comments or fixes.

## Acceptance criteria

### Results
- [x] 1. Given open pull requests that merge with the current `origin/main` and pass the check, then it prints one line for each: its number, the first 7 characters of the commit checked, `check:passed`, and `review:` and `proof:` with `yes` or `no` for whether a review result or Proof of testing comment that counts as in `pr-status` (criteria 2 and 3) names that commit. Then one last line says how many were checked, against which main commit, and that all passed; it exits with 0. A failing pull request's line has the same fields, with `check:failed`, and its report after them (criteria 2, 3 and 6).
- [x] 2. Given one that conflicts with main, then it names the pull request and the conflicting files, and exits with 1.
- [x] 3. Given one whose check fails after the merge, then it names the pull request, the last 15 lines of the output and a log file with all of it, and exits with 1. The others are still checked.
- [x] 6. When main, the list or a pull request cannot be fetched, it says so and exits with 1; it never reports that one as passed. When the comments of a pull request cannot be read, it says so, exits with 1 and checks no pull request after it.

### What it leaves alone
- [x] 4. A pull request from a fork, or whose source repository is deleted, is never checked out or run: a line names it as skipped. That alone does not change the exit code.
- [x] 5. The checkout, its branches and uncommitted files stay unchanged, and the temporary worktree is removed. The temporary folder stays only when it holds a log, also when a failure stops the run.
- [x] 8. Draft pull requests are not checked.
- [x] 9. A check gets an empty standard input: reading from it ends at once.

### Use
- [x] 7. The coordinating-subagents skill says to use it.
