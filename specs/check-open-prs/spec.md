# check-open-prs

## Description
While CI is skipped, every open pull request that is ready (not a draft) and not from a fork is checked against current main after each merge. `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)`, run inside a clone, does it: it brings current main into each pull request in a temporary worktree of its own, runs `sh .githooks/check`, several pull requests side by side, and prints one line for each pull request it checks: its number, the commit checked, the result, and whether its review result and Proof of testing comments name that commit. Pull request numbers after `--` check only those. It never pushes, comments or fixes.

## Acceptance criteria

### Results
- [x] 1. Given open pull requests that merge with the current `origin/main` and pass the check, then it prints one line for each: its number, the first 7 characters of the commit checked, `check:passed`, and `review:` and `proof:` with `yes` or `no` for whether a review result or Proof of testing comment that counts as in `pr-status` (criteria 2 and 3) names that commit. Then one last line says how many were checked, against which main commit, and that all passed; it exits with 0. A failing pull request's line has the same fields, with `check:failed`, and its report after them (criteria 2, 3 and 6).
- [x] 2. Given one that conflicts with main, then it names the pull request and the conflicting files, and exits with 1.
- [x] 3. Given one whose check fails after the merge, then it names the pull request, the last 15 lines of the output and a log file with all of it, and exits with 1. The others are still checked.
- [x] 6. When main, the list or a pull request cannot be fetched, it says so and exits with 1; it never reports that one as passed. When the comments of a pull request cannot be read, it says so, exits with 1 and starts no further check, as criterion 12 says.

### Named pull requests
- [ ] 13. Given pull request numbers as arguments, then only those are checked and get a line, in the order of the list, each once however often it is named, and the last line counts only them. A named fork is skipped as in criterion 4. Without numbers every one is checked, as before.
- [ ] 14. Given a number that is no open ready pull request (closed, unknown or a draft), then a line before the others says so, the other named ones are still checked, and it exits with 1. The last line counts it neither as checked nor as failed: when a number is missing it ends with `<n> not checked`, or `<m> failed, <n> not checked` when a checked one failed; otherwise with `all pass` or `<m> failed`, as before.
- [ ] 15. Given an argument that is no positive whole number, then one line names every such argument, nothing is checked and it exits with 1.

### Speed
- [x] 10. Given several open pull requests, then their checks run side by side: as many at once as the machine has processors, at most 8.
- [x] 11. Given checks that end in another order than GitHub lists the pull requests, then the lines still come in the order of the list, as if one ran after the other.
- [x] 12. Given a problem that stops the whole run, such as a worktree that cannot be removed, then it starts no further check, waits for the running ones so that their worktrees are removed, prints the reason after the lines of the pull requests listed before, and exits with 1.

### What it leaves alone
- [x] 4. A pull request from a fork, or whose source repository is deleted, is never checked out or run: a line names it as skipped. That alone does not change the exit code.
- [x] 5. The checkout, its branches and uncommitted files stay unchanged, and the temporary worktree is removed. The temporary folder stays only when it holds a log, also when a failure stops the run.
- [x] 8. Draft pull requests are not checked.
- [x] 9. A check gets an empty standard input: reading from it ends at once.

### Use
- [x] 7. The coordinating-subagents skill says to use it.

## Design
As in [pr-status](../pr-status/spec.md), "Design": both tools share the rule for the numbers. This tool chooses from the list after the drafts are left out.

## Slices
1. Both tools take pull request numbers - tests: criteria 13 to 15 here; 7 and 10 to 12 of pr-status
