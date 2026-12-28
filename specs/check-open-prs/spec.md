# check-open-prs

## Description
While CI is skipped, every open pull request that is ready (not a draft) and not from a fork is checked against current main after each merge. `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)`, run inside a clone, does it: it brings current main into each pull request in a temporary worktree of its own, runs `sh .githooks/check`, several pull requests side by side, and prints one line for each pull request it checks: its number, the commit checked, the result, and whether its review result and Proof of testing comments name that commit. Pull request numbers after `--` check only those. With `--update` and numbers, it also brings those branches up to date: it merges current main into each and pushes the result, and each check runs at most once: for a pushed branch, the run is the one of the pre-push hook. It never comments or fixes, and without `--update` it never pushes.

## Acceptance criteria

### Results
- [x] 1. Given open pull requests that merge with the current `origin/main` and pass the check, then it prints one line for each: its number, the first 7 characters of the commit checked, `check:passed`, and `review:` and `proof:` with `yes` or `no` for whether a review result or Proof of testing comment that counts as in `pr-status` (criteria 2 and 3) names that commit. Then one last line says how many were checked, against which main commit, and that all passed; it exits with 0. A failing pull request's line has the same fields, with `check:failed`, and its report after them (criteria 2, 3 and 6).
- [x] 2. Given one that conflicts with main, then it names the pull request and the conflicting files, and exits with 1.
- [x] 3. Given one whose check fails after the merge, then it names the pull request, the last 15 lines of the output and a log file with all of it, and exits with 1. The others are still checked.
- [x] 6. When main, the list or a pull request cannot be fetched, it says so and exits with 1; it never reports that one as passed. When the comments of a pull request cannot be read, it says so, exits with 1 and starts no further check, as criterion 12 says.

### Named pull requests
- [x] 13. Given pull request numbers as arguments, then only those are checked and get a line, in the order of the list, each once however often it is named, and the last line counts only them. A named fork is skipped as in criterion 4. Without numbers every one is checked, as before.
- [x] 14. Given a number that is no open ready pull request (closed, unknown or a draft), then a line before the others says so, the other named ones are still checked, and it exits with 1. The last line counts it neither as checked nor as failed: when a number is missing it ends with `<n> not checked`, or `<m> failed, <n> not checked` when a checked one failed; otherwise with `all pass` or `<m> failed`, as before.
- [x] 15. Given an argument that is no positive whole number, then one line names every such argument, nothing is checked and it exits with 1.

### Speed
- [ ] 10. Given several open pull requests and no `--update`, then their checks run side by side: as many at once as the machine has processors, at most 8. With `--update` they are handled one at a time.
- [x] 11. Given checks that end in another order than GitHub lists the pull requests, then the lines still come in the order of the list, as if one ran after the other.
- [x] 12. Given a problem that stops the whole run, such as a worktree that cannot be removed, then it starts no further check, waits for the running ones so that their worktrees are removed, prints the reason after the lines of the pull requests listed before, and exits with 1.

### Updating
- [ ] 16. Given `--update` and the numbers of pull requests whose branches merge with current `origin/main` and pass the check, then main is merged into each branch with a merge commit and pushed to it, never by force. Its line has the fields of criterion 1 for the head before the update, then `pushed <first 7 characters of the new head>`.
- [ ] 17. Given one that conflicts with main or fails the check, also when the conflict appears only because main moved during the run, then its branch is not pushed and its line says which, after `check:failed`: `not pushed, conflicts with main` with the files where the tool's own merge found them, or `not pushed, fails the check with main` with the last lines and log of criterion 3. The other fields are those of the head before the update, as in criterion 16. It exits with 1, and the other named ones are still updated.
- [ ] 18. With `--update`, the check runs at most once for each pull request, the pre-push hook's run included: a push leaves the run to the hook, which is never bypassed or changed. A conflict found before the push runs none.
- [ ] 19. Given a branch that already has current main, then the tool runs the check itself and pushes nothing. A passing line ends with `has main already, nothing pushed`.
- [ ] 20. Given a push that does not happen for another reason (git, the server or the hook refuses it, or the merged branch has no `global.json`, without which the hook checks nothing), then the line says `check:unknown`, `not pushed` and why, and it exits with 1. Such a line has the other fields of criterion 16, and the last line counts it in `<m> failed`.
- [ ] 21. Given that the pre-push hook git would run is missing, not executable or not the one on `origin/main`, then one line says so and how to install it from an up-to-date `main`, nothing is updated and it exits with 1.
- [ ] 22. Given `--update` without numbers, then one line says it needs them, nothing is checked or pushed and it exits with 1.
- [ ] 23. Given `--update` and a named pull request whose base is not `main`, then it is neither checked nor updated: a line names it as skipped, with its base. That alone does not change the exit code.

### What it leaves alone
- [ ] 4. A pull request from a fork, or whose source repository is deleted, is never checked out, run or updated: a line names it as skipped. That alone does not change the exit code.
- [ ] 5. The checkout, its local branches and uncommitted files stay unchanged, without `--update` nothing is pushed, and the temporary worktree is removed. The temporary folder stays only when it holds a log, also when a failure stops the run.
- [x] 8. Draft pull requests are not checked.
- [x] 9. A check gets an empty standard input: reading from it ends at once.

### Use
- [ ] 7. The coordinating-subagents skill says to use it, and that `--update` with numbers pushes main into those branches, after which no review result or Proof of testing comment names the new head.

## Design
- `--update` may stand anywhere among the arguments; the rest are read as numbers, as before (criterion 15).
- The update fetches the pull request's own branch (`refs/heads/<head.ref>`), not `refs/pull/<n>/head`, so it merges into what the branch holds now, and a deleted branch is not created again. Fetch failures are reported as in criterion 6.
- In the temporary worktree: `git merge --no-ff -m "Merge main into <branch>" <main>`, under the user's own git identity. An unchanged head means the branch has main already.
- The worktree is removed before the push, so a worktree that cannot be removed (criterion 12) never leaves a push unreported.
- The push runs from the clone, not from the worktree, so a pull request cannot bring its own hook: `git push --no-follow-tags origin <commit>:refs/heads/<branch>`, without any force option.
- A refused push is read from git's error output: the hook's line `pre-push: refused, <commit> does not pass with origin/main merged` is a failed check, `... does not merge with origin/main` a conflict, anything else is unknown.
- One at a time, because each hook run fetches into the clone and adds a worktree of its own.

## Slices
1. `--update` with the guard, the merge, the push and its report, and the sentence in the coordinating-subagents skill - tests: 4, 5, 10, 16 to 23.
