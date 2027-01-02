# Plan: word-for-word fix check (SFGR-261)

Criteria 86 to 92 of [with-skills.md](../with-skills.md), "Word-for-word fix check".

## Plan

**Design**

- `tools/fix-check/WordForWord.cs` decides: `WordForWord.Check(string change, string review)` returns `WordForWordFix` or `OtherFix(string Reason)`; `WordForWord.BuildDiffArguments(string from, string to)` gives the `git diff` that makes `change` (no context lines, no renames, no textconv).
- `tools/fix-check/FixCheck.cs -- <reviewed commit> <review file>...`: diffs that commit with `HEAD`, prints one line, exits 0 (word for word), 1 (not) or 2 (cannot tell).
- The runner compiles `WordForWord.cs` too, and embeds it as a rule source of handoff runs, so a run's key changes with it.
- Handoff: where `HandoffLoop` would demand a `fix` review, it first checks the change between the copy as reviewed and the copy now (the two commits that review would get) against the findings still open. Confirmed: the last asked pass is marked in `RunRecord`, no finding stays open, and `WorkflowFollowed` counts the marked review as clean.

**Slices**

1. The script and its tests in `tests/Starter.Tests` - tests: 86, 87, 88, 89.
2. The runner - tests: 90, 91.
3. The rule in `reviewing-work`, and criteria 37 and 41 in the model-bench spec - tests: 92.

**Files**

- Create: `tools/fix-check/FixCheck.cs`, `WordForWord.cs`, `Directory.Build.targets`, `packages.lock.json`; `tests/Starter.Tests/WordForWordTests.cs`, `FixCheckTests.cs`.
- Change: `tests/Starter.Tests/Starter.Tests.csproj`, `ModelBench.csproj`, `Running/HandoffLoop.cs`, `Running/RunRecord.cs`, `Running/ReviewVerdicts.cs`, `Running/RunKey.cs` (`RuleSource.IsOfTheHandoff` also matches the embedded `WordForWord.cs`, so it changes only the key of handoff runs; with a key test), `Judging/WorkflowFollowed.cs`, `.claude/skills/reviewing-work/SKILL.md`.
- Existing tests: `ModelBench.Tests/HandoffFixReviewTests.cs`, `HandoffLoopTests.cs`.
- Not changed, because pull request 337 changes it: `tools/model-bench/README.md`.
- Not changed, outside the ticket's files, named in the PR: `.claude/skills/spec-driven-development/SKILL.md` ("unless applied word for word"), `SkillCopy.Paths` with `.githooks/select-tests.sh` (a benchmark copy holds no `tools/fix-check`).

**Steps**

- [ ] Tests of `WordForWord.Check`: accepted (a line replaced, a block added, two review texts) and one refused case per condition of criteria 87 to 89; then the code; then they pass.
- [ ] Tests that run `FixCheck.cs` in a temporary repository: exit 0, exit 1, exit 2; then the code; then they pass.
- [ ] `HandoffFixReviewTests`: a word-for-word fix gets no `fix` review and the run counts as followed; the same fix with one extra line gets one. Then the runner change.
- [ ] The skill and spec text.
