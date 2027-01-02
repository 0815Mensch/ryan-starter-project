# Four tests report and count alike Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox
> (`- [ ]`) syntax for tracking.

**Goal:** The four tests of `tools/model-bench` report and count alike (SFGR-261).

**Architecture:** The report keeps one writer per part (`Judging/`). What the parts now share (weighting of further
repeats, the local-models table, the detail table) gets one class each, used by all four. `--repeats` reaches the
ladder, and each leaderboard reads every stored repeat, while passes and fallbacks read repeats 1 to 3. A review of
a review test is started as one session without a subagent tool.

**Tech Stack:** C# on .NET 10, xunit.v3.

**Spec:** `specs/model-bench/spec.md`; criteria in `running.md` (92 to 94), `judging-report.md` (57, 88 to 91),
`review-tests.md` (28, 29, 56, 62, 80, 86, 87), `spec-test.md` (52); key rules in `specs/model-bench/work/rules.md`
under the same numbers.

## Global Constraints

- Edit only `tools/model-bench` and `specs/model-bench`. PR 337 is merged, and `origin/main` with it is merged
  into the branch, so no file is barred.
- Each task also changes the statements of `tools/model-bench/README.md` that it makes untrue (its README step), in
  the same commit.
- Methods at most 30 lines, files at most 300 code lines, lines at most 120 characters.
- Test names start with `Assert_`. No bare `true`, `false` or `null` in a call.
- A test that encodes behaviour the spec changed is rewritten to the new behaviour, never skipped.
- Check: `sh .githooks/check` passes.
- Commits: `SFGR-261: <summary>` with the session's attribution lines.

## Design

**Weighting (`Judging/RepeatWeighing.cs`, new).** A unit is a ticket (writing, spec) or a case (reviews).

```csharp
internal static class RepeatWeighing
{
    // The weight of each run of a unit: 1 while the unit has at most 3 runs, else 3 / its runs.
    public static Func<T, decimal> WeighBy<T>(IReadOnlyCollection<T> runs, Func<T, string> unit);
    public static bool HasFurther(IEnumerable<int> repeats);   // any repeat above Ladder.RunsPerTicket
    public static string Note(string weighed);                  // weighed: "ticket as 3 runs" / "case as 3 reviews"
}
```

`Note` is `Rows with further repeats: order, score and tie tokens weigh each {weighed} of it; the counts and the
token figure are of all runs.` Weighted sums are rounded with `JudgedScore.RoundSum`.

**Repeats.** `SetupRuns.ClimbAsync(setups, tickets, repeats)` and `Ladder.RunAsync(setup, repeats)`. A new
`LadderResult`, `Undecided`, is what a call with fewer than 3 repeats ends a setup with: it runs tier 1 alone, is
done, and has no fallback. The review test's fallback reads `ReviewRuns.ReadDecidingAsync(setup)`: the stored,
current reviews of repeats 1 to 3 of every case, and none at all while one is missing.

**One-session reviews.** `RoleStart.IsOfOneSession` (init property) and `RunKeys.IsOfOneSession` (init property):
with either, the limits are `options.Limits`, not `ForSkills()`.

**Report.** Per part, in this order at its end: the local-models table of that part, then its detail table.

```csharp
internal sealed record LoadedRun(string Setup, string Named, IReadOnlyList<LocalLoad> Loads);
// LocalRunNotes: public static IEnumerable<string> ListLoads(string heading, IEnumerable<LoadedRun> runs);

internal sealed record DetailLine(
    string Setup, string Ticket, string Case, int Run, string Result, string Score,
    TimeSpan WallTime, long Tokens, string Judge, BuildPlace Place, string Shared);
// DetailTable: public static string[] Write(string heading, IEnumerable<DetailLine> lines);  // [] without lines
```

Data flow: `ReportInputs` already holds runs, scores, reviews, matches and checks; nothing new is read from disk.
Performance: no session is added except the ones `--repeats` asks for; the fallback reads at most 135 small files
per model once a call.

## Review Focus

- A writing row whose stored runs are all on a tier its ladder did not reach (named runs only) has no run in the
  row: the token cell is `-`, with no division by zero (test in Task 3).
- A `--review-test --repeats 1` call, after 135 stored and judged reviews of a model that fails nearly everything,
  still reviews it without skills, once per case (test in Task 4).
- Further reviews made by a `--repeats 4` call do not hold back the fallback that repeats 1 to 3 decide (test in
  Task 4).
- A row that has repeat 4 of a ticket but lacks repeat 3 has no rank, in the writing and the spec leaderboard
  (tests in Task 5).
- A refused prompt of a local review is named with its case in its own part, not in the writing test's table (test
  in Task 8).

---

### Task 1: The review leaderboards tie within 0.3

**Slice:** both review leaderboards take the tie band of the other leaderboards (item 3) - tests: criteria 29, 56.

**Files:**
- Modify: `tools/model-bench/ModelBench/Judging/ReviewRanking.cs`
- Test: `tools/model-bench/ModelBench.Tests/ReviewRankingTests.Repeats.cs`
- Existing tests: `ReviewRankingTests`, `ReportTests`, `SpecReviewReportTests`

**Interfaces:**
- Consumes: `ScoreTies.Split<T>(rows, sum, count)` with `count: 1` (the sum is the score itself).
- Produces: nothing new.

- [ ] Failing test `Assert_scores_within_0_3_tie_in_both_review_leaderboards` in `ReviewRankingTests.Repeats.cs`.
  `haiku@low+skills` (tokens 100): 5 `Found`, 3 `Quiet` (score 3.0). `sonnet@low+skills` (tokens 0): 4 `Found`,
  1 `RatedTooLow`, 3 `Quiet` (score 2.7). Same reviews with `IsOfSpec`. Expect in both parts the order
  `sonnet`, `haiku` and the scores `2.7`, `3.0`. Add a second case: `sonnet` with 3 `Found`, 2 `RatedTooLow`
  (2.4) ranks behind.
- [ ] Run: `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*ReviewRankingTests'`. Expect
  the new test to fail on the order.
- [ ] In `ReviewRanking.Rank`, split the ranked rows with `ScoreTies.Split(isRanked[true], Score, count: 1)` and
  order each group by rejected, failed, unmatched and tokens.
- [ ] Run the same command. Expect PASS.
- [ ] README: the `Rank` row of the review test's columns names the tie band of 0.3 ahead of the four tie-breakers.
- [ ] Commit: `SFGR-261: the review leaderboards tie within 0.3`.

### Task 2: The spec leaderboard waits only for scores that count

**Slice:** a run that counts 0 needs no score (item 10) - tests: criterion 52.

**Files:**
- Modify: `tools/model-bench/ModelBench/Judging/SpecLeaderboard.cs`
- Test: `tools/model-bench/ModelBench.Tests/SpecLeaderboardTests.cs`
- Existing tests: `SpecLeaderboardTests`, `SpecReportTests`

- [ ] Failing test `Assert_a_run_that_counts_0_needs_no_score_for_a_rank`: `haiku` with repeats 1 and 2 scored (5),
  `--judge`, then add repeat 3 with `HasFinishedSpecReview = false`, which stays unscored. Expect rank `1`,
  `Specs not scored` `0`, mean `3.33`.
- [ ] Run with `--filter-class '*SpecLeaderboardTests'`. Expect rank `-`.
- [ ] In `SumRow`, count as not scored only a run with `Reason == FailReason.None`, `HasFinishedSpecReview` and no
  score.
- [ ] Run. Expect PASS.
- [ ] The other tests have no such mismatch: the writing test waits only for scores of counted runs, and a failed
  review is not waited for (`JudgedReview.IsUnjudged` reads its findings, of which a failed review has none).
  Check the second claim in `Running/ReviewRuns.cs` (`Text: ""` for a failed review) and name it in the PR.
- [ ] README: the row `Specs not scored` leaves out the runs that count 0 (the spec review not finished).
- [ ] Commit: `SFGR-261: the spec leaderboard waits only for scores that count`.

### Task 3: The writing leaderboard shows tokens over all runs

**Slice:** one token figure in every leaderboard (item 11) - tests: criterion 91.

**Files:**
- Modify: `tools/model-bench/ModelBench/Judging/WritingLeaderboard.cs`
- Test: `tools/model-bench/ModelBench.Tests/WritingLeaderboardTests.cs`
- Existing tests: `WritingLeaderboardTests`, `ReportTests`, `LadderTests`, any test that names the old header
  (`grep -rn "Tokens per counted run" tools/model-bench`)

- [ ] Rewrite `Assert_setups_are_ordered_by_counted_runs_then_tokens_over_those_runs` to
  `Assert_setups_are_ordered_by_counted_runs_then_tokens_over_all_runs`: same runs, header `Tokens per run`,
  order `opus`, `sonnet`, `haiku`, figures `900`, `20,155`, `0`.
- [ ] Failing test `Assert_a_row_without_a_run_on_its_ladder_shows_no_tokens`: one setup with passed runs of tier 3
  only. Expect `Tokens per run` `-`.
- [ ] Run with `--filter-class '*WritingLeaderboardTests'`. Expect both to fail.
- [ ] Rename the header to `Tokens per run`; `Row.Tokens` sums over `Runs`; the cell is `-` while `Runs` is empty,
  else `Tokens / Runs.Count`.
- [ ] Run. Expect PASS.
- [ ] The spec and review leaderboards already average over all their runs; name that in the PR.
- [ ] README: the writing leaderboard's row `Tokens per run` (mean over all runs of the tiers reached, `-` without a
  run), and its order paragraph (the fewest tokens per run, no longer over the counted runs).
- [ ] Commit: `SFGR-261: every leaderboard's tokens are the average over all runs`.

### Task 4: Every test takes `--repeats`, 3 by default

**Slice:** all four tests make as many runs as `--repeats` says, with or without `--ticket`; passes and fallbacks
read repeats 1 to 3 (item 12, first half) - tests: criteria 92, 94, 80, 62.

**Files:**
- Modify: `ModelBench/CommandLine.cs` (help text; pass `command.Repeats` to `ClimbAsync`),
  `ModelBench/CommandLine.Checks.cs` (drop `HasRepeatsWithoutTicket` and its refusal),
  `ModelBench/CommandLine.ReviewTest.cs` (drop `ThrowIfRepeatsWithoutTicket`), `ModelBench/Running/Ladder.cs`,
  `ModelBench/Running/SetupRuns.cs`, `ModelBench/Running/ReviewRuns.cs`, `ModelBench/Running/ReviewTest.cs`
- Test: `ModelBench.Tests/LadderTests.cs`, `ModelBench.Tests/ReviewTestTests.Named.cs`,
  `ModelBench.Tests/ReviewTestTests.Fallback.cs`, `ModelBench.Tests/CommandLineTests.cs`
- Existing tests: `LadderTests`, `ReviewTestTests`, `SpecReviewTestTests`, `SpecTestCommandTests`,
  `CommandLineTests`, `ScreenTests`, `RehearsalCommandTests`

**Interfaces:**
- Produces: `Task<LadderResult> Ladder.RunAsync(Setup setup, int repeats)`;
  `sealed record Undecided() : LadderResult("No tier is decided: that takes a call of 3 or more repeats.")`;
  `Task<bool> SetupRuns.ClimbAsync(IReadOnlyList<Setup>, IReadOnlyList<Ticket>, int repeats)`;
  `Task<IReadOnlyList<ReviewResult>> ReviewRuns.ReadDecidingAsync(Setup setup)`.

Rules: with `repeats < 3` the ladder runs tier 1 alone (a tier without its 3 tickets still halts, a short result
is still `Interrupted`) and returns `Undecided`, which counts as done and has no fallback. With `repeats > 3` it
runs all of them, and `passed`, `Climbed.Passed` and `Climbed.Runs` are of repeats 1 to 3. In `ReviewTest`,
`_fallback.Judge` gets `ReadDecidingAsync(skilled)`, and `ReviewsMade.HasNewReview` is set only by a new review of
repeat 1 to 3. `ReadDecidingAsync` and `FinishAsync` share one "stored and current" read (same key and
`JudgedBy`), so neither has its own copy of it. Remove the two test rows that expect `--repeats needs --ticket`.

- [ ] Failing tests:
  - `LadderTests.Assert_with_fewer_than_3_repeats_only_tier_1_runs_and_none_is_decided`: 1 and 2 repeats give
    3 and 6 runs, result `Undecided`, no `tier 1:` pass line.
  - `LadderTests.Assert_further_repeats_are_run_but_do_not_decide_the_tier`: 4 repeats, the sessions of two runs of
    repeats 1 to 3 fail: `Climbed(0, Passed: 7, Runs: 9)` after 12 sessions; with the two failures in repeat 4
    the tier passes.
  - `ReviewTestTests.Assert_a_call_with_1_repeat_reviews_a_failing_model_without_skills_once_a_case`: 3 repeats,
    judged to fail nearly everything, then `--repeats 1`: one review without skills per case.
  - `ReviewTestTests.Assert_further_reviews_do_not_hold_back_the_fallback`: the same with `--repeats 4`: 4
    reviews without skills per case in that same call.
  - `CommandLineTests`: `--repeats 2` without `--ticket` runs for the writing test and `--review-test`.
- [ ] Run the classes. Expect failures (no such overload, refusal message, no review without skills).
- [ ] Implement the signatures and rules above. Help text: `--repeats <n>  runs or reviews of each ticket or case,
  usually 3`.
- [ ] Run the whole test project. Expect PASS.
- [ ] README: the option row `--repeats` (every test, with or without `--ticket`, usually 3); "The ladder" (with
  fewer than 3 repeats tier 1 alone, no pass or stop, no fallback; further repeats decide nothing); the review
  test's row under "Runs without skills" (as many reviews as `--repeats` says), and the same "3 times" in the text
  of "The review test" and "The spec review test".
- [ ] Commit: `SFGR-261: every test takes --repeats`.

### Task 5: Every leaderboard counts further repeats, each ticket weighing as 3

**Slice:** stored repeats above 3 count and show in the run count (item 12, second half) - tests: criteria 93, 94,
52, 57, 84.

**Files:**
- Create: `ModelBench/Judging/RepeatWeighing.cs`
- Modify: `Judging/WritingLeaderboard.cs`, `Judging/SpecLeaderboard.cs`, `Judging/ReviewRanking.cs`,
  `Judging/SpecReviewReport.cs` (only if the note is not part of `FormatLeaderboard`), `Judging/ScoreTies.cs`
  (`count` becomes `decimal`)
- Test: `ModelBench.Tests/WritingLeaderboardTests.cs`, `SpecLeaderboardTests.cs`, `ReviewRankingTests.Repeats.cs`
- Existing tests: `WritingLeaderboardTests`, `SpecLeaderboardTests`, `ReviewRankingTests`, `ReportTests`,
  `SpecReportTests`, `LadderTests`

**Interfaces:**
- Produces: `RepeatWeighing` as in Design.

Writing, per row: `Runs` are all repeats of the tiers reached, which repeats 1 to 3 decide. With
`weigh = RepeatWeighing.WeighBy(Runs, run => run.Ticket)`: weighted counted = sum of `weigh` over counted runs
(groups the rows); score = sum of `weigh × mean` over counted runs / weighted counted (ties:
`ScoreTies.Split(group, thatSum, weightedCounted)`); tie tokens = sum of `weigh × tokens` over all runs / sum of
`weigh`. The cells show the counts of runs themselves (`14 of 15`) and `Tokens / Runs.Count`.

Spec, per row: all runs. `Points` = sum of `weigh × mean` over finished, scored runs; `RunsDue` = tickets × 3;
tie tokens = sum of `weigh × tokens`; shown tokens = all tokens / all runs. The runs cell is
`{runs of repeats 1 to 3} of {RunsDue}`, with `, +{further}` where there are any. A rank needs all of repeats 1
to 3 and no run with a finished spec review unscored.

The note line (`RepeatWeighing.Note`) follows each of the writing, writing-without-skills, spec, review and spec
review leaderboards that has a row with a further repeat.

- [ ] Failing tests (every ladder here stops at tier 1, and every counted run is scored):
  - writing `Assert_further_repeats_count_and_each_ticket_weighs_as_3_runs`. Row A: ticket 1 has 6 runs, repeats 1
    to 3 failed, 4 to 6 passed and followed and scored 5; ticket 2 has 2 of 3 passed, scored 2; ticket 3 has 3 of
    3, scored 2. Row B: 7 of 9 passed. A's 8 counted runs weigh 6.5, so B ranks first: cells `7 of 9`, `8 of 12`,
    A's score `2.69` (unweighted it would be 3.13), its `Tokens per run` over 12 runs, and the note.
  - writing `Assert_the_tie_tokens_weigh_each_ticket_as_3_runs`. Row C: ticket 1 has 6 of 6 passed at 100 tokens,
    ticket 2 3 of 3 at 400, ticket 3 1 of 3 at 400. Row D: 7 of 9 passed at 270 tokens. Both weigh 7 counted runs
    and score 3. D ranks first (270 against 300), though C's plain mean is lower (250).
  - writing and spec `Assert_a_further_repeat_does_not_stand_in_for_repeat_3`: repeats 1, 2, 4: rank `-`.
  - spec `Assert_further_runs_count_and_each_ticket_weighs_as_3`, two tickets. Row X: ticket 1 has 6 runs scored 4
    at 100 tokens, ticket 2 3 runs scored 1 at 400. Row Y: 3 runs scored 3 and 3 scored 2, all at 220 tokens. Both
    means are `2.50` (X unweighted 3.00); Y ranks first (220 against 250), though X's `Tokens per run` is lower
    (`200`). X's runs cell is `6 of 6, +3`, and the note follows.
  - spec `Assert_a_further_run_not_yet_scored_takes_the_rank`.
  - reviews `Assert_a_further_review_brings_the_note`: with repeats 1 to 4 the note is under both review
    leaderboards, without them not.
- [ ] Run the classes. Expect failures (further repeats left out, no note).
- [ ] Implement `RepeatWeighing` and the three leaderboards.
- [ ] Run the whole test project. Expect PASS.
- [ ] README: the writing and spec leaderboard paragraphs and their `Rank` and runs rows (further repeats count,
  each ticket weighing as 3 runs; a rank needs repeats 1 to 3), and the review test's "Further repeats" paragraph
  (`--repeats`, with or without `--ticket`); the rows `Score of counted runs` and `Mean score` (weighted with
  further repeats).
- [ ] Commit: `SFGR-261: every leaderboard counts further repeats`.

### Task 6: A review of a review test is one session without subagents

**Slice:** 200 turns and 60 minutes a review, no subagent tool (items 4, 5) - tests: criteria 86, 87, 4.

**Files:**
- Modify: `ModelBench/Running/FreshReviewer.cs`, `Running/RoleSessions.cs`, `Running/RunKeys.cs`,
  `Running/ReviewRuns.cs`, `Running/ReviewTest.cs` (`SkillSets`), `Running/StartCheck.cs`
- Test: `ModelBench.Tests/ReviewTestTests.cs`, `SpecReviewTestTests.cs`
- Existing tests: `ReviewTestTests` (also `.Chain`, `.Reuse`), `SpecReviewTestTests`, `StartCheckTests`,
  `StartCheckCallTests`, `ReviewLimitsTests`, `RunKeyTests`

**Interfaces:**
- Produces: `bool RoleStart.IsOfOneSession { get; init; }`, `bool RunKeys.IsOfOneSession { get; init; }`.

`FreshReviewer` starts its session with `Skills = SkillSet.WithoutSubagents, IsOfOneSession = true`.
`ReviewRuns` makes its keys with `IsOfOneSession = true`. The start checks of both review tests try
`SkillSet.WithoutSubagents` in place of `SkillSet.Full`. Existing assertions on `SkillSet.Full` of a reviewer
change to `SkillSet.WithoutSubagents`, the `DoesNotContain` ones too, else they can no longer fail.

- [ ] Failing tests, one in each review test class:
  `Assert_a_review_with_skills_is_one_session_without_subagents`: every request has `TurnsLeft ==
  ReviewLimits.Turns`, `TimeLeft <= TimeSpan.FromMinutes(ReviewLimits.SessionMinutes)` and
  `Skills == SkillSet.WithoutSubagents`; the stored key equals the one of a `RunKeys` with `IsOfOneSession`.
- [ ] Run with `--filter-class '*ReviewTestTests'`. Expect 6 times the turns and `Full`.
- [ ] Implement as above.
- [ ] Run the whole test project. Expect PASS.
- [ ] The writing and spec tests need no change: their reviewers are part of a run, with the run's limits, and a
  handoff reviewer already has no subagent tool. Name that in the PR.
- [ ] README: the row `--max-turns` and the bullet "The limits hold for the whole run" (a review of a review test
  is one session with the limits of one), and the review test's bullet on the with-skills folder (no subagent tool).
- [ ] `specs/model-bench/work/rules.md`, rule 47, "Trial sessions": the start checks of both review tests try the
  mode with skills without subagents, no longer the continuous one.
- [ ] Commit: `SFGR-261: a review of a review test is one session without subagents`.

### Task 7: Minutes and judge in every setup table

**Slice:** every part's setup tables show mean minutes and the judge (item 8) - tests: criterion 89.

**Files:**
- Modify: `Judging/RunFigures.cs` (`FormatMeanMinutes(IEnumerable<TimeSpan> times)`), `Judging/Report.cs`,
  `Judging/SpecReport.cs`, `Judging/FindingMatches.cs` (`JudgedReview`), `Judging/CleanFindingChecks.cs`
  (`CleanChecks`)
- Test: `ModelBench.Tests/SpecReportTests.cs`, `SpecReviewReportTests.cs`, `ReviewRankingTests.cs`
- Existing tests: `ReportTests`, `SpecReportTests`, `SpecReviewReportTests`, `ReviewRankingTests`,
  `CleanFindingChecksTests`, `FindingMatchesTests`

**Interfaces:**
- Produces: `IReadOnlyList<string> JudgedReview.JudgeModels { get; init; }`: the judge models of the matches (on a
  planted case) or checks (on a clean one) of this review's findings.
  `IEnumerable<string> CleanChecks.FindJudgeModels(ReviewResult review, IEnumerable<string> findings)`.
- Columns: `Minutes per run`, `Judge` in `### Spec runs per tier`; `Minutes per review`, `Judge` in `ReviewColumns`
  (both review leaderboards and the reviews without skills). A judge cell is `none` while nothing is judged, else
  the distinct models, sorted.

- [ ] Failing tests: `Assert_the_spec_tiers_show_minutes_and_judge` (2 runs of 60 s and 120 s: `1.5`; the judge
  model of their scores; `none` without scores), `Assert_the_review_leaderboards_show_minutes_and_judge` (a
  planted match by `judge-a` and a clean check by `judge-b`: `judge-a, judge-b`; a row without findings: `none`;
  both review tests).
- [ ] Run the classes. Expect the columns to be missing.
- [ ] Implement.
- [ ] Run the whole test project. Expect PASS.
- [ ] README: rows for the minutes and the judge in the column descriptions of the spec test's runs per tier and of
  the review test.
- [ ] Commit: `SFGR-261: minutes and judge in every setup table`.

### Task 8: Local-model details in every part

**Slice:** each part with a local-model run shows its own table and refused prompts (item 8) - tests: criteria 88,
64.

**Files:**
- Modify: `Judging/LocalRunNotes.cs`, `Judging/Report.cs`, `Judging/SpecReport.cs`, `Judging/SpecReviewReport.cs`
- Create: `Judging/ReviewReport.cs`: takes `WriteReviews`, `SayLeftOutReviews` and `WriteReviewTables` out of
  `Report.cs` (near its limit of 300 code lines) as
  `public static IEnumerable<string> Write(ReportInputs inputs)`
- Test: `ModelBench.Tests/ReportTests.LocalRuns.cs`
- Existing tests: `ReportTests`, `SpecReportTests`, `SpecReviewReportTests`, `ReviewRankingTests`,
  `StageReportTests`, `FinalsReportTests`

**Interfaces:**
- Produces: `LoadedRun` and `ListLoads(heading, runs)` as in Design. `Named` is `setup, ticket, run N` for a run
  and `setup, ticket, case, run N` for a review.
- Headings: `## Local models` (writing), `### Local models of the spec test`, `## Local models of the review
  test`, `### Local models of the spec review test`.

- [ ] Failing test `Assert_each_part_shows_the_local_models_of_its_own_runs`: one local writing run, spec run,
  review and spec review, each with a load, the two reviews with a refused prompt: four tables, each with its own
  setup; the refused lines of the review tables name the case; the writing table names neither.
- [ ] Run with `--filter-class '*ReportTests'`. Expect three headings to be missing.
- [ ] Implement.
- [ ] Run the whole test project. Expect PASS.
- [ ] README: the "Local models" sentence under the report says each part has its own table.
- [ ] Commit: `SFGR-261: every part shows its local-model details`.

### Task 9: One line per run in every part

**Slice:** each part ends with a detail table (item 8) - tests: criterion 90.

**Files:**
- Create: `Judging/DetailTable.cs` (`DetailLine`, `DetailTable`, and the makers of the lines of a writing run, a
  spec run and a judged review)
- Modify: `Judging/Report.cs`, `Judging/SpecReport.cs`, `Judging/ReviewReport.cs`, `Judging/SpecReviewReport.cs`,
  `Judging/ReviewRanking.cs` (`CountPoints` becomes `internal`)
- Test: Create `ModelBench.Tests/DetailTableTests.cs`
- Existing tests: `ReportTests`, `SpecReportTests`, `SpecReviewReportTests`, `ReviewRankingTests`,
  `WritingLeaderboardTests`, `SpecLeaderboardTests`

**Interfaces:**
- Consumes: `JudgedReview.JudgeModels` (Task 7).
- Produces: `DetailTable.Write(heading, lines)` as in Design. Columns: `Setup`, `Ticket`, `Case` (only where a line
  has one), `Run`, `Result`, `Score`, `Minutes`, `Tokens`, `Judge`, `Built`, `Key`. Order: setup, ticket, case,
  run, place, key.
- Headings: `## Every run`, `### Every spec run`, `## Every review`, `### Every spec review`.

| Line | Result | Score | Judge |
|---|---|---|---|
| writing | `passed`, `passed, not followed` (with skills only), `failed: <reason>` (`failed` for reason `None`) | change mean `0.00`, `-` without | its score's model, else `none` |
| spec | `spec`, `spec, review not finished`, `failed: <reason>` | `0.00` where the run counts 0, else spec mean, `-` without | as above |
| review | the verdict, `failed: <reason>` (`failed: Unreadable`) | points `0.0#`, `-` while not judged | `JudgeModels`, `none` |

Only current runs and reviews, the ones the part counts. Tokens: all four kinds of every role added up.

- [ ] Failing tests in `DetailTableTests`, through `Report.Write`:
  `Assert_the_writing_part_lists_every_run` (a passed and followed run, a passed and not followed one, a failed one
  of tier 2 that the leaderboard does not count, order and every cell),
  `Assert_the_spec_part_lists_every_run` (the three results and `0.00`),
  `Assert_both_review_tests_list_every_review` (found, rated too low, clean rejected, unjudged, failed: points
  `1.0`, `0.5`, `-1.0`, `-`, `0.0`),
  `Assert_a_run_left_out_of_a_part_has_no_line`.
- [ ] Run with `--filter-class '*DetailTableTests'`. Expect no table.
- [ ] Implement.
- [ ] README: a paragraph in the report section on the detail table of each part, with its columns.
- [ ] Run the whole test project. Expect PASS.
- [ ] Commit: `SFGR-261: one line per run in every part`.
