[Wiki home](../README.md) / Testing

# Testing

Run the .NET tests with `dotnet test` and the Python tests with
`uv run --directory tools/local-bridge --locked python -m unittest`. CI and the pre-push hook run
[the same check](../../.githooks/check), which runs both, except as below.

The check skips the tests of a tool or hook when no file they read differs from `origin/main`, and names what it skipped. [`.githooks/select-tests.sh`](../../.githooks/select-tests.sh) lists the files each of them reads: add a new one there when a test starts to read it. It skips nothing on `main`, without `origin/main`, or when it cannot tell what differs. `CHECK_ALL_TESTS=yes sh .githooks/check` runs every test. CI runs every test, except that a pull request into `main` which changes no file the model benchmark's tests read skips those tests. It also runs every Monday on `main` and when started by hand; GitHub turns the schedule off after 60 days without activity.

In `0815Mensch/ryan-starter-project` only, the push of a branch other than `main` leaves the slow tests to CI, so that nobody waits for the same tests twice: those of the check, of `tools/local-bridge`, of the model benchmark and of the tools. It names those it would have run (`Left to CI: ...`), and such a push is not recorded as a pass. CI runs them on the pull request, so merge only once it is green. Shellcheck, restore, build, the other .NET tests and, when their files differ, the tests of the hook, the merge guard and the selection still run at the push. A push to `main`, from Windows or to any other repository, also from a project copied from the starter, runs the whole check, and so does `sh .githooks/check` by hand. A hook installed before this existed runs the whole check until `sh .githooks/install` is run again.

CI runs the check in parts beside each other, three of them for the ModelBench tests: the lists at the top of [the check](../../.githooks/check) say which classes run in which, and [`BenchPartsTests`](../../tools/model-bench/ModelBench.Tests/BenchPartsTests.cs) fails when a class runs in no part or in two. Those three parts build without the analyzers: the part `rest`, which CI never skips, builds the whole solution with them.

The slowest classes of the ModelBench tests start first, so that none of them runs on alone at the end: add a new one that takes over 30 seconds to [`SlowestClassesFirst.cs`](../../tools/model-bench/ModelBench.Tests/SlowestClassesFirst.cs).

A push that changes only the text of documents (`.md` files under `.claude/skills`, `docs` or `specs`, or at the top of the repository) runs only the .NET tests of [tests/Starter.Tests](../../tests/Starter.Tests) and the test of the coordinating skill's text, through [`.githooks/check-docs.sh`](../../.githooks/check-docs.sh), when everything else already passed the check. The pre-push hook says so when it does this.

| Check | Where |
|---|---|
| Unit tests | [tests/Starter.Tests](../../tests/Starter.Tests) |
| Python tests | [tools/local-bridge](../../tools/local-bridge), run by the check |
| Shell scripts, hooks, lock files, build, .NET and Python tests | [CI workflow](../../.github/workflows/ci.yml) |
| Wiki: no broken relative link, every `.md` file listed | [WikiTests](../../tests/Starter.Tests/WikiTests.cs), [spec](../../specs/docs-wiki/spec.md) |
| `CLAUDE.md` only imports `AGENTS.md`, which links every skill | [AgentInstructionsTests](../../tests/Starter.Tests/AgentInstructionsTests.cs), [spec](../../specs/agent-instructions/spec.md) |
| Copied superpowers skills unchanged upstream: monthly, or started by hand. GitHub turns the schedule off after 60 days without activity. After a red run, review the changes and update `reviewed` in the script | [workflow](../../.github/workflows/upstream-skills.yml), [script](../../.github/check-superpowers.sh), [spec](../../specs/upstream-skills/spec.md) |
| Shell scripts and hooks: no shellcheck finding, with the pinned version it downloads | [`.githooks/check-shell.sh`](../../.githooks/check-shell.sh), run by the check, [spec](../../specs/pre-push-hook/spec.md) |
| The pre-push hook | [`.githooks/test-pre-push.sh`](../../.githooks/test-pre-push.sh), run by the check |
| The merge guard | [`.claude/hooks/test-block-merge.sh`](../../.claude/hooks/test-block-merge.sh), run by the check |
| Which tests the check skips | [`.githooks/test-select-tests.sh`](../../.githooks/test-select-tests.sh), run by the check, [spec](../../specs/pre-push-hook/spec.md) |
| The check: quiet when green, fails with a message | [`.githooks/test-check.sh`](../../.githooks/test-check.sh), run by the check |

The ModelBench tests run side by side, also those of one class, twice as many as there are processors ([`xunit.runner.json`](../../tools/model-bench/ModelBench.Tests/xunit.runner.json)). So a test writes only to folders and fixtures that no other running test reads. A test that needs the usual port of the proxy takes it with [`UsualProxyPort`](../../tools/model-bench/ModelBench.Tests/UsualProxyPort.cs), and a class whose tests change the process environment joins [`ProcessEnvironment`](../../tools/model-bench/ModelBench.Tests/ProcessEnvironment.cs), which runs alone.

[Writing code well](../../.claude/skills/writing-code-well/SKILL.md) says which test layer a change needs.

[Back to wiki home](../README.md)
