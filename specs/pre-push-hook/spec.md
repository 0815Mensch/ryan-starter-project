# pre-push-hook

## Description
A push that does not build fails in CI and costs minutes. A git pre-push hook finds that out before the push. The merge guard, a Claude Code hook, refuses a merge of a pull request by any session but the coordinating one. It guards against mistakes, not against intent.

The check takes long, so files that passed it with the current `origin/main` merged in are not checked a second
time. This trusts the computer: a check run by hand also sees ignored files, and a new NuGet advisory or a changed
tool is not noticed.

The first run of the check on a machine downloads the Python packages, and Python 3.11 if the machine has none.

## Scope
In: the check runs the Python tests beside the .NET tests; the classes of ModelBench tests that build a project
run beside each other and beside the other tests. Every check and test stays and runs on every run (SFGR-477).
Out: removing, skipping or weakening a check or test; running the hook tests, restore or build side by side;
the CI workflow.
Assumption: the computer has the memory and processors for both test runs at once; the check is timed on 4.

## Acceptance criteria
- [x] 1. Given a commit that builds and passes its tests once merged with the current `origin/main` (fetched by the hook), when it is pushed, then the push goes through. It runs the same check as CI, except as 30 says.
- [x] 2. Given a commit whose build or tests fail after that merge, when it is pushed, then the push is refused.
- [x] 3. Given a commit that conflicts with `origin/main`, or that has a `<<<<<<<`, `|||||||` or `>>>>>>>` conflict marker line, when it is pushed, then the push is refused and the file is named.
- [x] 4. Given `origin/main` cannot be fetched, when a commit is pushed, then the push is refused.
- [x] 9. Given a remote without a `main` branch yet, when a commit is pushed, then it is built and tested as it is.
- [x] 5. Deleting a branch, or pushing a commit without `global.json` (pictures only), builds nothing and goes through.
- [x] 6. Uncommitted files and the checkout are neither tested nor changed.
- [x] 7. After `./install.sh`, and at the start of a Claude cloud session in this repo, the hook is in git's hooks folder, so it also checks pushes of branches that do not have it yet.
- [x] 15. Given another pre-push hook is already in git's hooks folder, when ours is installed, then the other one is kept as `pre-push.old` and a message says so, and that it no longer runs. If `pre-push.old` exists too, nothing is changed and the install fails with a message.
- [x] 16. Given our hook, also an older version of it, is already in git's hooks folder, when ours is installed, then it is replaced and no copy is kept, and an existing `pre-push.old` stays unchanged. A hook is ours if it has the refusal line of `.githooks/pre-push`, so later versions keep that line.
- [x] 8. The skills say that a push goes through the hook and `--no-verify` is not used.

### A check that passed is not run again

- [x] 30. Given files that passed the check with the current `origin/main` merged in, when they are pushed, then the
  push goes through without running the check, and a message says so. The files are those of the pushed commit once
  merged, so another commit message alone changes nothing. The pass is from an earlier push or from a check run by
  hand, in this clone or one of its worktrees. Conflict markers are still refused.
- [x] 31. Given the files or `origin/main` changed since that pass, or a commit without
  `.githooks/passed-check.sh`, when it is pushed, then the check runs.
- [x] 32. Given a check run by hand, it counts for a later push only if, when it starts and when it ends, the same
  files are committed, the checked out commit has the last fetched `origin/main` in it (if there is one), and no file
  is changed (staged or not), untracked, or marked `skip-worktree` or `assume-unchanged`. Ignored files, such as build
  output, are no change.
- [x] 33. Given a check that fails or is interrupted, then it does not count. A check that starts as 32 says also
  withdraws an earlier pass of the same files with the same `origin/main`, until it passes and counts.

### The check

- [x] 10. Given a checkout that passes and has no NuGet advisory, when the check runs, then it prints at most 200 bytes.
- [x] 11. Given a build error, when the check runs, then it fails and prints the error once, with file and line.
- [x] 12. Given a failing test, when the check runs, then it fails and prints the test's name and message.
- [x] 13. Given a package missing from or left over in a `packages.lock.json`, when the check runs, then it fails with a message.
- [x] 14. Given a broken git hook or merge guard, when the check runs, also in CI, then it fails.
- [x] 22. Given a failing Python test in `tools/local-bridge`, when the check runs, also in CI, then it fails and prints
  the test's name and message.
- [x] 23. Given a machine without `uv`, when the check runs, then it fails with a message that says `uv` is missing and
  how to get it: `./install.sh` on Ubuntu, elsewhere the uv installation page.
- [x] 24. Given a `tools/local-bridge/uv.lock` that does not match its `pyproject.toml`, when the check runs, then it
  fails with a message.
- [ ] 34. Given a checkout that builds, when the check runs, then the Python tests of `tools/local-bridge` run at the
  same time as the .NET tests. It ends only after both have ended, and fails if either fails. Ctrl-C stops both.
- [ ] 35. Given the ModelBench tests, when they run, then the classes of tests that build a project run beside each
  other and beside the other tests. Only the tests that change the process environment run apart from all others.

### Shellcheck

- [x] 25. Given a shell script with a shellcheck finding of any severity, when the check runs, then it fails and prints the file, the line and the finding's code. A shell script is a file git tracks, or a new one it does not ignore, whose name ends in `.sh` or whose first line is a `#!` line that runs `sh`, `bash` or `dash`; so hooks without an extension count.
- [x] 26. Given the repository's own scripts, when the check runs, then shellcheck finds nothing.
- [ ] 27. Given a computer without the pinned shellcheck (Linux x86_64 with `curl`, `sha256sum`, `tar` and `xz`, or Windows with Git's `sh` and Windows' own `tar.exe`, with or without `unzip`), when the check runs, then it downloads it once into the user's cache folder, without a manual step, and uses that copy from then on. A shellcheck installed on the computer, and its settings (`.shellcheckrc`, `SHELLCHECK_OPTS`), change nothing.
- [x] 28. Given a download that fails or does not have the pinned checksum, or a system without a pinned shellcheck, when the check runs, then it fails with a message and keeps nothing of the download.
- [x] 29. Given `core.autocrlf` is `true`, as Git for Windows sets it, then the carriage returns of a checkout are no finding; without it they are one.

### The merge guard

A session is the coordinating one if its ID is in `MERGE_COORDINATOR_SESSION`.

- [x] 17. Apart from what 18 and 19 let through: given another session, when a command or tool call holds the words of a merge (`gh ... pr ... merge`, `pulls/<n>/merge`, `/merges`, `mergePullRequest`, `merge_pull_request`, `automerge` or `auto_merge`), then it is refused with a message, also when the same command holds words that criterion 18 lets through.
- [x] 18. Given a command whose only words of a merge are a read of what is merged or can be, when it runs, then it goes through. Such reads are `is:merged`, `--state merged` or `--state=merged`, and the `gh` fields `mergeable`, `mergeStateStatus`, `mergedAt`, `mergedBy`, `mergeCommit`, `potentialMergeCommit` and `autoMergeRequest`, in a `--json` list or after a dot as in `--jq .mergeable`. The same words anywhere else, such as in a label or after `-s`, are refused as before.
- [x] 19. Given the words of a merge only in the session's folder, its transcript path or the description of the command, when a command runs, then it goes through. In doubt it is refused: a path inside the command itself still counts.
- [x] 20. Given the coordinating session, when it merges, then the guard lets it.
- [x] 21. Given the guard cannot search the call, when a command runs, then it is refused with a message.

## Design
- `.githooks/check`: after the build, the Python tests start as a background job of the script and `dotnet test`
  runs in front of it. The check then waits for the job, whether `dotnet test` passed or not. A background job of a
  script ignores Ctrl-C, and `trap` in `dash` cannot undo that, so the job starts `uv` through
  `env --default-signal=INT`. The test sends Ctrl-C to the process group of a check run by `sh`. Each run
  prints only when it fails, as before.
- ModelBench tests: `GraderTests` is split by subject into several classes, and the collection that ran the
  project-building classes one after another, apart from all other tests, is removed. Each class keeps its own
  `GraderFixture`, so no two classes share files. The collection of the tests that change the
  process environment still runs alone.
- Proof of 35: a ModelBench test refuses a second collection that runs alone, and a `[Collection]` on any class that
  has the `GraderFixture`, so those classes share no collection.
- Performance: the measure is the time of a warm check, per step, before and after, in the PR.

## Slices
1. The Python tests run beside the .NET tests - tests: 34 (and 22) in `.githooks/test-check-side-by-side.sh`.
2. The ModelBench tests that build run side by side - tests: 35 (`ParallelTests` in ModelBench.Tests); the other
   ModelBench tests are the same as before.
