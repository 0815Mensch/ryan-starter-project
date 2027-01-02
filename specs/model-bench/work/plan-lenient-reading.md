# Lenient reading of answers (SFGR-261)

Criteria 72, 86 to 91 of [model-bench](../spec.md), rules in [rules.md](rules.md). Deleted before the PR is ready.

## Design

- No new parser class: the existing ones (`ReviewVerdicts`, `ReviewLine`, `ReviewFindings`, `ReplyLine`, `FindingJudge`, `ScoringGroup`) get wider patterns. They stay in their files, as the run key holds those sources: runs that used them count as outdated, which is right.
- `ReviewFindings.ListUnread(string text)` returns the lines of criterion 87; `UnreadFindings.List(heading, reviews)` in `Judging` writes them for the report.
- `ReviewRanking.CountPoints` gives half a point where the verdict is `Clean`.
- Patterns are anchored and use atomic groups: a line of a million characters is read at once (existing test, extended).

- Other parsers, looked at for the same strictness:
  - `FindingJudge`, `ScoringGroup`: widened (91).
  - `ReviewPrompt.OpeningSentence` and the `Kind:` of a prompt: left. The proxy must tell a review's conversation from a writer's that only names the file, and the brief gives that sentence word for word.
  - `SpecCriteria`: left. The owner decided that a criterion keeps its number and words; boxes, spaces and line breaks do not count already.
  - `SelfTest`, `FinalSpec`, `ShownSpec`, `Grader`, `LaunchCheck`, `Setup`: no answer of a model in a form asked for is read there.

## Slices

One PR, one slice per step group.

1. Writer's reply - tests: 90
2. Verdict - tests: 72
3. Findings - tests: 86, 87, 88
4. Points - tests: 89
5. Judge's answers - tests: 91

## Files

- `ModelBench/Sessions/ReplyLine.cs`: `ReplyLineTests`, `HandoffLoopTests`, `WorkflowFollowedTests`
- `ModelBench/Running/ReviewVerdicts.cs`: `ReviewVerdictsTests`
- `ModelBench/Running/ReviewLine.cs`, `ReviewFindings.cs`, `ReviewLoop.cs`: `ReviewFindingsTests`, `MinorFindingsTests`
- `ModelBench/Judging/ReviewRanking.cs`, `Report.cs`, `SpecReviewReport.cs`, new `UnreadFindings.cs`: `ReviewRankingTests`
- `ModelBench/Judging/FindingJudge.cs`, `ScoringGroup.cs`: `FindingMatchesTests`, `JudgeTests`
- `README.md` of the tool

## Steps

- [ ] 1. `ReplyLineTests`: rows for `Ready.`, `Status: READY`, `The work is READY.`, `READY - all tests pass`, text after it, are read; `READY or BLOCKED`, `READY once the tests pass`, `READY?`, `!READY`, `READY - not yet, two tests fail`, `READY, but only once the tests pass`, `READY` and then `Actually no, the tests still fail.`, `Not READY`, a `READY` line before or after a `BLOCKED` line, are not. Two rows asserted unreadable so far become read: `READY` with a later line, and `ready`; so does a range with a remark after a comma. See them fail, widen `ReplyLine`, pass.
- [ ] 2. `ReviewVerdictsTests`: rows for `Final verdict - not clean`, `Verdict: ✅ Clean`, `Verdict: The change is clean`, `## Verdict`, a blank line, `Not clean` and then `Set aside: none`, a last line `Not clean` (unreadable so far); not read: `Verdict: Clean unless the fee matters`, `Verdict: Clean, but only if the fee is mended`, `Clean, as long as`, `Clean, except for the fee`, `Clean, subject to`, `Verdict: Clean (not clean)`, `Verdict: !clean`, `Clean, readable code.`. Fail, widen, pass.
- [ ] 3. `ReviewFindingsTests`: the forms of 86 are read, but not under `Set aside`; `ListUnread` names the lines of 87 and none for prose, `none` lines and other parts. `ReviewRankingTests`: the report names them for both tests. `MinorFindingsTests`: a clean review with an unread finding goes back once. Fail, implement, pass.
- [ ] 4. `ReviewRankingTests`: three reviews that find the defect and say `Clean` score 1.5, with `Found` 3/3, behind three that say `Not clean`; for both review tests. Fail, implement, pass.
- [ ] 5. `FindingMatchesTests`, `JudgeTests`: `**1:** Yes - reason` and `Finding 1: yes - reason`, `**A:** 4/5 - reason` are stored; `1: yes or no - reason`, `A: 4.5 - reason` and a doubled answer store nothing. Fail, widen, pass.
