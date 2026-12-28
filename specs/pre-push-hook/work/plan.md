# A faster check Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A warm `.githooks/check` is clearly faster and still runs every check and test.

**Architecture:** The Python tests become a background job of the check while `dotnet test` runs in front.
The ModelBench tests that build a project lose their shared, exclusive collection, and `GraderTests` is split so
xunit can run its parts side by side.

**Tech Stack:** POSIX sh (dash, bash, Git's sh), xunit v3 4.0.4.

**Spec:** specs/pre-push-hook/spec.md

## Global Constraints
- Every check and test still runs on every run; none is removed, skipped or weakened.
- A passing check prints at most 200 bytes (criterion 10).
- A failed or interrupted check records no pass (criterion 33).
- Files at most 300 lines of code, lines at most 120 characters.

## Review Focus
1. `dotnet test` fails while the Python tests still run: the check must not end before them.
2. The Python tests fail while `dotnet test` passes: the check must fail and record no pass.
3. Ctrl-C during the tests: the background job must get it too.
4. Test classes that now run side by side sharing a file, folder or process variable.
5. A test that only passed because it ran alone (time limits).

---

### Task 1: The Python tests run beside the .NET tests

**Files:**
- Create: `.githooks/test-check-side-by-side.sh` (`test-check.sh` is over 300 lines since SFGR-514, so the new
  cases get their own script)
- Modify: `.githooks/check` (the last two `run_quietly` lines, and one line that runs the new script)
- Modify: `.githooks/test-check.sh` (the new script's name in `hook_tests`, so its mock repository has it)

- [ ] **Step 1: Time the unchanged check.** On the base commit, warm, 4 processors, each step of the check on its own;
  keep the times for the PR. Done: shellcheck 0.6 s, hook tests 2.2 s + 0.3 s + 6.0 s, restore 2.6 s, build 1.2 s,
  `dotnet test` 124.2 s, local-bridge 37.6 s.
- [ ] **Step 2: Write the failing test** `.githooks/test-check-side-by-side.sh`: a mock repository with the real
  `check` and `passed-check.sh`, empty scripts in place of the others, and mocks of `dotnet` and `uv` that leave marks.
  One case each:

| Case | Mocks | Expected |
|---|---|---|
| both pass | each waits at most 10 s for the other's start mark | pass, and the pass is recorded |
| `dotnet test` fails at once | `uv` ends 1 s later with a mark | refused, message shown, `uv` has ended, no record |
| `uv` fails | prints `FAIL: test_probe` | refused, message shown, no record |
| Ctrl-C | both sleep 2 s, then leave a mark | refused, neither mark, no record |

  Ctrl-C goes to the whole process group, as a terminal sends it. A `uv` that ignores it lives on after the check
  has ended, so the case sleeps longer than the mocks before it looks for their marks:

```sh
MOCK=ctrl-c env --default-signal=INT bash -c '
  set -m
  sh .githooks/check &
  check_job=$!
  await-mark dotnet-started && await-mark python-started
  kill -INT -- "-$check_job"
  wait "$check_job"' >"$tmp/out" 2>&1
got=$?
sleep 3
```

- [ ] **Step 3: Run** `sh .githooks/test-check-side-by-side.sh`. Expected: `FAIL both pass` (the check runs the
  tests one after another).
- [ ] **Step 4: Implement.** Add `sh .githooks/test-check-side-by-side.sh` after `sh .githooks/test-check.sh`, and
  replace the two test lines of `.githooks/check` with:

```sh
run_quietly env --default-signal=INT uv run --directory tools/local-bridge --locked python -m unittest &
python_tests=$!
dotnet_failed=0
(run_quietly dotnet test -c Release --no-build --no-progress --no-ansi) || dotnet_failed=1
wait "$python_tests"
[ "$dotnet_failed" = 0 ] || exit 1
```

- [ ] **Step 5: Run** both test scripts (expected `all pass`) and `sh .githooks/check-shell.sh`. Without the `env`
  words the Ctrl-C case fails.
- [ ] **Step 6: Commit** `SFGR-477: The Python tests run beside the .NET tests`.

### Task 2: The ModelBench tests that build run side by side

**Files:**
- Create: `tools/model-bench/ModelBench.Tests/ParallelTests.cs`
- Delete: `tools/model-bench/ModelBench.Tests/BuildTests.cs`
- Modify: `SelfTestBuildTests.cs`, `GradingCopyTests.cs` (remove `[Collection(BuildTests.Name)]`)
- Split: `GraderTests.cs` into the classes below; each is
  `public sealed class X(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable` with its own
  `_work` folder. `AssertPassed(Grade)` moves to `GraderFixture` as `public static`; the classes that call it add
  `using static ModelBench.Tests.GraderFixture;`, and `GraderFixture.cs` adds `using ModelBench.Sessions;`.

| Class | Tests moved from GraderTests |
|---|---|
| `GraderTests` | right work passes both; old bin and obj; changed rule files; rightly changed test or signature |
| `GraderRestoreTests` | adds a locked package; CRLF lock file and hostile git config (with `_home`, `WriteHostileGitConfig`, `LocatePackages`, `AddLockedPackageAsync`) |
| `GraderFailureTests` | style fault; wrong work; missing src; found weakening; check for a reviewer; uncommitted and new files |
| `GraderStopTests` | hanging test (with `HangLimit`); program that does not start |

No test method changes its body or name.

- [ ] **Step 1: Count before.** `ModelBench.Tests -list methods` sorted, class names cut, saved to the scratchpad.
- [ ] **Step 2: Write the failing test** `ParallelTests.cs` (criterion 35):

```cs
using System.Reflection;
using Xunit.v3;

namespace ModelBench.Tests;

public sealed class ParallelTests
{
    [Fact]
    public void Assert_the_classes_that_build_a_project_run_side_by_side()
    {
        Type[] types = typeof(ParallelTests).Assembly.GetTypes();
        IEnumerable<string> runningAlone = types
            .Select(type => type.GetCustomAttribute<CollectionDefinitionAttribute>())
            .Where(definition => definition is { DisableParallelization: true })
            .Select(definition => definition!.Name!);
        Type[] building = [.. types.Where(typeof(IClassFixture<GraderFixture>).IsAssignableFrom)];

        Assert.Equal([ProcessEnvironment.Name], runningAlone);
        Assert.NotEmpty(building);
        Assert.All(building, type => Assert.Empty(type.GetCustomAttributes().OfType<ICollectionAttribute>()));
    }
}
```

Run it: it fails, naming the collection "Tests that build a project".

- [ ] **Step 3: Move the code** as the table says.
- [ ] **Step 4: Build and run** `dotnet build -c Release` and the ModelBench tests; compare the method list: same
  names, plus the one new one; 607 test cases instead of 606.
- [ ] **Step 5: Run the whole check three times** and time each step as in Task 1, Step 1; no failure. The PR names
  each step's time before and after.
- [ ] **Step 6: Commit** `SFGR-477: The ModelBench tests that build run side by side`.
