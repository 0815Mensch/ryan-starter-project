# check-open-prs

## Description
While CI is skipped, every open pull request is checked against current main after each merge. One script does it and reports only what fails.

## Scope
In: `dotnet run tools/check-open-prs/CheckOpenPrs.cs`, run inside a clone; fetches, merges in a temporary worktree, runs `sh .githooks/check`.
Out: pushing, commenting, fixing, parallel checks, cleaning up when the script itself is killed.
Assumption: draft pull requests are not checked (they are not ready).

## Acceptance criteria
- [ ] 1. Given open pull requests that merge with the current `origin/main` and pass the check, then it prints only one line with how many were checked, and exits with 0.
- [ ] 2. Given one that conflicts with main, then it names the pull request and the conflicting files, and exits with 1.
- [ ] 3. Given one whose check fails after the merge, then it names the pull request, the last 15 lines of the output and a log file with all of it, and exits with 1. The others are still checked.
- [ ] 4. A pull request from a fork, or whose source repository is deleted, is never checked out or run: a line names it as skipped. That alone does not change the exit code.
- [ ] 5. The checkout, its branches and uncommitted files stay unchanged, and the temporary worktree is removed.
- [ ] 6. When main, the list or a pull request cannot be fetched, it says so and exits with 1; it never reports that one as passed.
- [ ] 7. The coordinating-subagents skill says to use it.
- [ ] 8. Draft pull requests are not checked.

## Design
One file-based C# app with `#:property PublishAot=false`, so its lock file holds no SDK-bound packages. List from `gh api repos/<owner>/<repo>/pulls?state=open`, paged; head from `git fetch origin refs/pull/<n>/head`. Tests use a local bare repository as origin and a stand-in `gh` on PATH (skipped on Windows).

## Slices
1. Script, tests, skill line - tests: 1-6, 8
