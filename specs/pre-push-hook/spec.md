# pre-push-hook

## Description
A push that does not build fails in CI and costs minutes. A git pre-push hook finds that out before the push. The merge guard, a Claude Code hook, refuses a merge of a pull request by any session but the coordinating one. It guards against mistakes, not against intent.

The check takes long, so files that passed it with the current `origin/main` merged in are not checked a second
time. Outside a checkout of `main`, it also skips the tests of a tool or hook that read no file that differs from `origin/main`; CI runs every test, also once a week. This trusts the computer: a check run by hand also sees ignored files, and a new NuGet advisory or a changed
tool is not noticed.

The first run of the check on a machine downloads the Python packages, and Python 3.11 if the machine has none.

## Acceptance criteria
- [x] 1. Given a commit that builds and passes its tests once merged with the current `origin/main` (fetched by the hook), when it is pushed, then the push goes through. It runs the same check as CI, except as 30 and 40 say.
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
  `.githooks/passed-check.sh`, when it is pushed, then the check runs, except as 34 says.
- [x] 32. Given a check run by hand, it counts for a later push only if, when it starts and when it ends, the same
  files are committed, the checked out commit has the last fetched `origin/main` in it (if there is one), and no file
  is changed (staged or not), untracked, or marked `skip-worktree` or `assume-unchanged`. Ignored files, such as build
  output, are no change.
- [x] 33. Given a check that fails or is interrupted, then it does not count. A check that starts as 32 says also
  withdraws an earlier pass of the same files with the same `origin/main`, until it passes and counts.

### Only the text of docs changed

Docs are the `.md` files in the top folder and anywhere under `.claude/skills`, `docs` and `specs`. Of the check, only
the tests in `tests/Starter.Tests` and `.githooks/test-coordinating-subagents.sh` check their text. One exception is
accepted: a doc whose first line is a `#!` line of a shell gets its shellcheck only in the whole check, such as in CI.

- [x] 34. Given files that differ only in the text of docs from files that passed the check, when they are pushed, then
  the push runs only the tests in `tests/Starter.Tests` and `.githooks/test-coordinating-subagents.sh`, not the whole
  check, and a message says so. The files are those of the pushed commit once merged, so a new `origin/main` that
  changed only the text of docs counts too. If one of these tests fails, the push is refused. Conflicts and conflict
  markers are still refused.
- [x] 35. Given any other difference, also a doc that was added, deleted or renamed, or another `.md` file, or a commit
  without `.githooks/check-docs.sh`, when it is pushed, then the whole check runs.
- [x] 36. Which passes count for 34 is as 30 and 32 say. A whole check that starts as 32 says withdraws for 34, until it
  passes and counts, every earlier pass of files that differ from its own at most in the text of docs, with any
  `origin/main`. For 30, what is withdrawn stays as 33 says. A push that ran only the docs tests is not recorded as a
  pass.
- [x] 37. The skills say that a push that ran only the docs tests is the passing result for its commit: nobody runs the
  whole check for it once more, and the Proof of testing quotes the push's message.

### The check

- [x] 10. Given a checkout that passes and has no NuGet advisory, when the check runs, then it prints at most 200 bytes.
- [x] 11. Given a build error, when the check runs, then it fails and prints the error once, with file and line.
- [x] 12. Given a failing test, when the check runs, then it fails and prints the test's name and message.
- [x] 13. Given a package missing from or left over in a `packages.lock.json`, when the check runs, then it fails with a message.
- [x] 14. Given a broken git hook or merge guard, when the check runs its tests (40 to 43), as CI always does, then it fails.
- [x] 22. Given a failing Python test in `tools/local-bridge`, when the check runs these tests (40 to 43), as CI always does, then it fails and prints
  the test's name and message.
- [x] 23. Given a machine without `uv`, when the check runs, then it fails with a message that says `uv` is missing and
  how to get it: `./install.sh` on Ubuntu, elsewhere the uv installation page.
- [x] 24. Given a `tools/local-bridge/uv.lock` that does not match its `pyproject.toml`, when the check runs, then it
  fails with a message.
- [x] 34. Given a checkout that builds, when the check runs the Python tests of
  `tools/local-bridge` (40 to 43), then they run at the same time as the .NET tests. It ends only after both have ended, and fails if either fails. Ctrl-C stops both.
- [x] 35. Given the ModelBench tests, when they run, then the classes of tests that build a project run beside each
  other and beside the other tests. Only the tests that change the process environment run apart from all others.
- [x] 38. Given the check runs, then shellcheck and those of the tests of the hooks, the check and the selection that are due
  (40 to 43) run beside restore and
  build and beside each other, except that the test of the check runs after shellcheck, so that a new computer still
  downloads it once, and the test of the selection runs after the test of the check, in the same job. Each prints its output in one piece. The .NET and Python tests start only after all of them and
  the build have passed. The check fails if any of them fails, and ends only after all it started have ended, also
  when restore or the build fails. Ctrl-C stops them all.
- [x] 39. Given the tests in `tests/Starter.Tests`, when they run, then they run beside each other, also those of one
  class. The sample programs that `test_answer_checks_tell_right_answers_from_wrong_ones` in
  `tools/local-bridge/test_bench.py` compiles are compiled at the same time.

- [ ] 46. Given the ModelBench tests, when they run, then the classes that take longest are first in the order the classes
  are queued, so that no long class still runs alone at the end while the other processors wait. The other classes keep
  the order xunit passes them in.
- [ ] 47. Given the CI workflow, then `/tmp` lies in memory during its check, so that the tests do not wait for the disk
  when they make copies, repositories and builds. Its job is stopped only after 15 minutes.

### Only the tests whose files differ

The tests of a tool or hook are: the four tests of the hooks, the check and this selection, the Python tests of
`tools/local-bridge`, the tests of the model benchmark, of the Jira, PR status, open-PR check and wait-job tools, and
the tool folder tests. `.githooks/select-tests.sh` lists the files each of them reads. Shellcheck, restore, build and
all other tests, such as those of the repository's own rules and skills, always run.

- [x] 40. Given a tool or hook whose tests read no file that differs from `origin/main`, when the check runs, then its tests do not
  run, and one line of the output names all skipped tests. A difference is a committed, staged, unstaged or untracked file that Git does not
  ignore; a renamed file counts under both names.
- [x] 41. Given a file one of them reads differs, then its tests run. Given a file differs that every test reads (the
  check, the selection, `install.sh`, `global.json` and the other build settings in the top folder), then all run.
- [x] 42. Given it cannot be told, then every test runs: the checked out branch is `main` (a detached `HEAD`, as in the
  pre-push hook, is no checkout of `main` and skips by the same comparison), there is no `origin/main`,
  nothing differs from it, a file is marked `skip-worktree` or `assume-unchanged`, a file name can only be printed
  quoted, or a Git command fails.
- [x] 43. Given `CHECK_ALL_TESTS` is set and not empty, when the check runs, then every test runs.
- [ ] 44. Given the CI workflow, then its check runs every test. Besides each pull request and push to `main`, it runs
  every Monday on `main`, and it can be started by hand.
- [x] 45. The skills say that a check that skipped tests this way is the passing result for its commit: nobody runs every
  test for it once more.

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


## Scope of the change for 46 and 47

In scope: the order of the ModelBench test classes, `/tmp` and the time limit in the CI workflow. Out of scope: which
tests run, what they check, `.githooks/check` itself, `/tmp` on the user's computer, and the last CI step, which runs the
bubblewrap tests a second time to show in the log that they ran.

Assumptions: the memory of the CI machine (16 GB) holds what the tests write to `/tmp`; the mount takes at most half
of it. The list of slow classes is written by hand; when it is out of date, only time is lost.

## Design

Measured on CI in one job per machine, the same commits on 6 machines, each time in another order (Probe run
52825643984). The check spends about 80 percent of its time in `dotnet test`: the ModelBench tests, while the Starter tests
and the Python tests beside them end early. It keeps the 4 processors busy for 1,000 to 1,900 processor seconds, so its
time follows the speed of the machine GitHub happens to give: the unchanged check took 309 s on the fastest and 512 s
on the slowest.

Two waits can go without dropping a test:

- `ReviewTestTests` takes longest of all classes and started late, so the end of the run used 1 of 4 processors for a
  minute. An `ITestCollectionOrderer` for the assembly puts the slow classes first. Rejected: running all tests of a
  class beside each other (`ParallelMode.All`), because the tests that listen on the usual port of the proxy then
  clash.
- The tests start tens of thousands of `git` processes that wait for the disk. A `tmpfs` on `/tmp` takes that wait
  away.

Both together: 346 s on average instead of 403 s. Tried without a clear gain, so left out: `DOTNET_TieredPGO=0`, a shared
compiler server for the small test projects.

## Slices

1. The order, `/tmp` in memory and the time limit, one pull request - tests: 46 by
   `Assert_the_slowest_classes_start_before_the_others_which_keep_their_order`, 47 by the log line of
   `findmnt` in the pull request's own CI run and the `timeout-minutes` line in `ci.yml`.

## Plan

**Goal:** the check waits less on CI and the job is not cut off.

**Architecture:** one xunit orderer in the ModelBench test project; two settings in the CI workflow.

**Tech Stack:** xunit.v3 4.0.4 (`ITestCollectionOrderer`, `TestCollectionOrdererAttribute`), GitHub Actions.

**Global Constraints:** no test and no safeguard dropped; no new package.

**Review Focus:** none beyond the criteria. An outdated list only costs time, and a full `/tmp` fails the check loudly.

### Task 1: Slow classes first, `/tmp` in memory

**Files:**
- Create: `tools/model-bench/ModelBench.Tests/SlowestClassesFirst.cs`
- Test: `tools/model-bench/ModelBench.Tests/SlowestClassesFirstTests.cs`
- Modify: `.github/workflows/ci.yml`, `docs/wiki/testing.md`

**Interfaces:**
- Produces: `public sealed class SlowestClassesFirst : ITestCollectionOrderer`, set for the assembly with
  `[assembly: TestCollectionOrderer(typeof(SlowestClassesFirst))]`

- [ ] **Step 1: Write the failing test** `Assert_the_slowest_classes_start_before_the_others_which_keep_their_order`. It
  takes the running assembly from `TestContext.Current.TestAssembly`, makes the real collections of `WritablePathsTests`,
  `GraderTests`, `CommandLineTests` and `ReviewTestTests` with `CollectionPerClassTestCollectionFactory`, gets the
  orderer with `RegisteredEngineConfig.GetAssemblyTestCollectionOrderer` and asserts, for that input order:

```csharp
Assert.NotNull(orderer);
Assert.Equal([slowest, slow, quick, alsoQuick], orderer.OrderTestCollections([quick, slow, alsoQuick, slowest]));
```

- [ ] **Step 2: Run it.** `ModelBench.Tests -class ModelBench.Tests.SlowestClassesFirstTests`. Expected: `Assert.NotNull`
  fails.
- [ ] **Step 3: Implement** `SlowestClassesFirst`. The list holds, as `typeof`, the classes that took over 30 s, slowest
  first: `ReviewTestTests`, `BubblewrapRunTests`, `GraderTests`, `FirstStageTests`, `GraderFailureTests`,
  `BubblewrapProjectTests`, `SkilledShellRulesTests`, `SelfTestBuildTests`, `GraderRestoreTests`. A stable `OrderBy` on the
  place in the list; a class that is not listed gets the place after the last. xunit puts the full class name between
  spaces in the name of a class's collection.
- [ ] **Step 4: Run it.** Expected: PASS.
- [ ] **Step 5: Workflow.** `timeout-minutes: 15`. Before the step that installs bubblewrap, a step
  `sudo mount --types tmpfs --options mode=1777,nosuid,nodev tmpfs /tmp`, then
  `findmnt --types tmpfs /tmp`, with a comment that says why.
- [ ] **Step 6: Wiki.** `docs/wiki/testing.md` says where a new slow ModelBench class is listed.
- [ ] **Step 7: Commit** `SFGR-604: The check in CI is faster and its job may take 15 minutes`, push, open the draft pull
  request. Expected: its CI run is green; the check step's time is compared with the runs before.
