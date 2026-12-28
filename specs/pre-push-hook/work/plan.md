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
- Modify: `.githooks/check` (the last two `run_quietly` lines)
- Test: `.githooks/test-check.sh`

- [ ] **Step 1: Write the failing tests.** In `test-check.sh`, replace the one-line `uv` mock with:

```sh
cat > "$tmp/bin/uv" <<'MOCK'
#!/bin/sh
case $MOCK in
  side-by-side | test-early)
    : >"$MARKS/python-started"
    sh "$MARKS/await" dotnet-started || exit 1
    sleep 1
    : >"$MARKS/python-ended" ;;
  python) echo 'FAIL: test_probe'; exit 1 ;;
  ctrl-c)
    # An ignored signal does nothing here: the mock then lives on and says so.
    kill -INT $$
    : >"$MARKS/python-survived" ;;
esac
exit 0
MOCK
```

`$MARKS` is `$tmp/marks`; `$MARKS/await` waits at most 10 s for a mark:

```sh
mkdir "$tmp/marks"
export MARKS="$tmp/marks"
cat >"$MARKS/await" <<'MOCK'
tries=0
while [ ! -f "$MARKS/$1" ]; do
  tries=$((tries + 1))
  [ "$tries" -le 100 ] || exit 1
  sleep 0.1
done
MOCK
```

In the `dotnet` mock, under `*' test '*)`:

```sh
    case $MOCK in
      side-by-side) : >"$MARKS/dotnet-started"; sh "$MARKS/await" python-started || exit 1 ;;
      test-early) : >"$MARKS/dotnet-started"; echo 'failed Assert_probe'; exit 2 ;;
    esac
```

Cases, after `run test`:

```sh
run side-by-side
[ "$got" = 0 ] || fail 'tests side by side: want a pass'
rm -f "$MARKS"/*-started "$MARKS/python-ended"
run test-early
refuses 'a failing test beside slow Python tests'
says 'failed Assert_probe'
[ -f "$MARKS/python-ended" ] || fail 'a failing test: want an end only after the Python tests'
run python
refuses 'a failing Python test'
says 'FAIL: test_probe'
```

Ctrl-C, next to the existing interrupted-check case:

```sh
MOCK=ctrl-c env --default-signal=INT sh .githooks/check >"$tmp/out" 2>&1
[ ! -f "$MARKS/python-survived" ] || fail 'Ctrl-C: want the Python tests to get it'
```

and `python` joins the `for failure in build test` loop that expects no recorded pass.

- [ ] **Step 2: Run** `sh .githooks/test-check.sh`. Expected: `FAIL tests side by side: want a pass` (the check runs
them one after another, so the `dotnet` mock never sees `python-started`).

- [ ] **Step 3: Implement.** Replace the two test lines of `.githooks/check` with:

```sh
# A background job of a script ignores Ctrl-C, and dash cannot trap it again: env resets it.
run_quietly env --default-signal=INT uv run --directory tools/local-bridge --locked python -m unittest &
python_tests=$!
dotnet_failed=0
(run_quietly dotnet test -c Release --no-build --no-progress --no-ansi) || dotnet_failed=1
wait "$python_tests"
[ "$dotnet_failed" = 0 ] || exit 1
```

- [ ] **Step 4: Run** `sh .githooks/test-check.sh` (expected `all pass`) and `sh .githooks/check-shell.sh`.
- [ ] **Step 5: Commit** `SFGR-477: The Python tests run beside the .NET tests`.

### Task 2: The ModelBench tests that build run side by side

**Files:**
- Create: `tools/model-bench/ModelBench.Tests/ParallelTests.cs`
- Delete: `tools/model-bench/ModelBench.Tests/BuildTests.cs`
- Modify: `SelfTestBuildTests.cs`, `GradingCopyTests.cs` (remove `[Collection(BuildTests.Name)]`)
- Split: `GraderTests.cs` into the classes below; each is
  `public sealed class X(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable` with its own
  `_work` folder. `AssertPassed(Grade)` moves to `GraderFixture` as `public static`.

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
        Assert.All(building, type => Assert.Null(type.GetCustomAttribute<CollectionAttribute>()));
    }
}
```

Run it: it fails, naming the collection "Tests that build a project".

- [ ] **Step 3: Move the code** as the table says.
- [ ] **Step 4: Build and run** `dotnet build -c Release` and the ModelBench tests; compare the method list: same
  names, plus the one new one; 607 test cases instead of 606.
- [ ] **Step 5: Run the whole check three times** and time each step; no failure.
- [ ] **Step 6: Commit** `SFGR-477: The ModelBench tests that build run side by side`.
