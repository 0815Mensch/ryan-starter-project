# Plan: word-for-word fix check (SFGR-261)

Criteria 86 to 92 of [with-skills.md](../with-skills.md), "Word-for-word fix check".

## Plan

**Design**

- `tools/fix-check/ReviewProposals.cs` reads a review's `diff` blocks under its findings; `WordForWord.cs` decides: it lists the change (`git diff --raw`, only changed files of the same mode), applies each file's blocks to the file as reviewed and compares the blob id with the file after the fix. It takes the function that runs git, and answers `WordForWordFix` or `OtherFix(reason)`.
- `tools/fix-check/FixCheck.cs -- <reviewed commit> <review file>...`: checks that commit against `HEAD`, prints one line, exits 0 (word for word) or 1 (no).
- The runner compiles both files too, and embeds them under names `RuleSource` counts for handoff runs only.
- Handoff: where `HandoffLoop` would demand a `fix` review, it first checks the change between the copy as reviewed and the copy now (the two commits that review would get) against the reviews still open. Confirmed: the last asked pass is marked in `RunRecord`, no review stays open, and `WorkflowFollowed` counts the marked review as clean.

**Slices**

1. The script and its tests in `tests/Starter.Tests` - tests: 86, 87, 88, 89.
2. The runner - tests: 90, 91.
3. The rule in `reviewing-work`, the block form in `review-pass`, criteria 37 and 41 - tests: 92.

**Files**

- Create: `tools/fix-check/FixCheck.cs`, `WordForWord.cs`, `ReviewProposals.cs`, `Directory.Build.targets`, `packages.lock.json`; `tests/Starter.Tests/WordForWordTests.cs`, `FixCheckTests.cs`.
- Change: `tests/Starter.Tests/Starter.Tests.csproj`, `ModelBench.csproj`, `Running/HandoffLoop.cs`, `Running/RunRecord.cs`, `Running/ReviewVerdicts.cs`, `Judging/WorkflowFollowed.cs`, `.claude/skills/reviewing-work/SKILL.md`, `.claude/skills/review-pass/SKILL.md`.
- Existing tests: `ModelBench.Tests/HandoffFixReviewTests.cs`, `HandoffLoopTests.cs`.
- Not changed, because pull request 337 changes it: `tools/model-bench/README.md`.
- Not changed, outside the ticket's files, named in the PR: `.claude/skills/spec-driven-development/SKILL.md` ("unless applied word for word"), and `.githooks/select-tests.sh`: its `model-bench` inputs do not list `tools/fix-check`, so a later change to only the script skips the runner's tests, and `SkillCopy.Paths` cannot gain that folder (`BenchTestSelectionTests`), so a benchmark copy holds no script.

**Steps**

- [ ] Tests of `WordForWord.Check`: accepted (a line replaced, lines added, two reviews) and one refused case per condition of criteria 87 to 89; then the code; then they pass.
- [ ] Tests that run `FixCheck.cs` in a temporary repository: exit 0 and 1; then the code; then they pass.
- [ ] `HandoffFixReviewTests`: a word-for-word fix gets no `fix` review and the run counts as followed; the same fix with one extra line gets one. Then the runner change.
- [ ] The skill texts.
