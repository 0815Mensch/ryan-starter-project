# model-bench: Approved specs and the spec test

Part of the [model-bench spec](spec.md): the approved spec of each ticket and the test of spec writing.

## Decided by the owner

- The ticket rule, for the approval of the reference specs (31 Dec 2026, SFGR-620): could a good writer have got the approved spec from the ticket alone? Where the spec the user wants needs something the ticket neither says nor implies (a preference, a scope call), the ticket is changed and Fable makes that reference spec again from the new ticket. Where the ticket said it and Fable only wrote it badly, only the spec is edited.

## Assumptions, for the owner to change

- The approved spec is the reference spec: one file per ticket, `tools/model-bench/tickets/<name>/spec.md`. The user approves it by merging the pull request that adds it, and may have it changed there first, by the ticket rule under "Decided by the owner".
- A reference spec says what must be true: description, scope and acceptance criteria with their edge cases. It holds no design, no file, class or method name that neither the ticket nor the project already has, and for a tier 5 ticket no cause of the bug, so that finding the cause stays part of the writing test.
- A writing run writes no spec and has no spec review. It may write a plan under `specs/` as the skills say.
- The spec test takes setups with skills only: the skills' spec phase with its review, by handoff or as a continuous worker, with or without a separate reviewer. It runs on all tickets or the named ones, 3 repeats, with no ladder.
- The judge of specs gets the approved spec unnamed among the specs it scores, as the judge of code gets the reference. The approved spec's score stands beside the others as a yardstick.
- The leaderboard of the spec test orders setups by their mean score over all 15 tickets; a failed run or one with an unfinished spec review counts 0, and fewer tokens break a tie. No winner is recorded. The spec test is no part of the screen, the finals or the trial; the full run has it for the setups the owner names.
- The check of the approved criteria reads the spec file as the run ends.
- A part of a spec is left out (criteria 49 and 51) when the first word of its `##` heading is Design, Slices or Plan. So `## Implementation plan` is shown, though a heading such as `## Plan limits` is cut.

## Open decisions
- SFGR-688: do the scores of code changes (criterion 14) also follow the prompt's fixed words and the judge's effort, as those of specs do (criterion 51)? Default: yes, as the request speaks of stored scores. Code changes scored before are then scored again.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Approved specs and the spec test
Numbers 48 to 53 follow criterion 47.
- [ ] 48. Given a ticket, then its approved spec is `spec.md` in its ticket folder. Every writing run of the ticket, a fallback run without skills too, the reviewers of a fallback run, its judge and its reference solution get that same text. With skills the reviewers read the spec file in the copy as the writer left it, as in real work. Without it, no writing run, `--reference` or review of that ticket is made.
- [ ] 49. Given `--reference-spec`, then Fable at high effort writes the ticket's spec with skills, as a spec test run does but told to write no design, slices or plan, to name nothing new and, for a tier 5 ticket, no cause, and fresh Fable sessions at high effort review it until one finds nothing Critical or Important, at most 4 rounds. Else no spec is stored and the ticket is not used until a person has looked. An existing `spec.md` is never overwritten.
- [ ] 50. Given `--spec-test` with setups, each with skills, then each writes a spec from each named ticket, else from all tickets, 3 repeats, in a copy of the ticket's start that holds the ticket and no approved spec, hidden test or reference. Its spec reviews get the ticket. No code is built or graded. A run whose session ends with no spec file is stored as failed, and so is one that reaches a cap or time limit; a failed run is not judged. Its results are kept apart from the writing runs'. A setup without skills is refused.
- [ ] 51. Given `--judge`, then Fable at high effort also scores the specs of the spec test from 1 to 5 by a rubric of their own, blind as in criterion 14: in groups of at most 4 that always include the ticket's approved spec, under letters and not told which that is, each spec without its design, slices and plan. A spec is scored again only when it, the ticket, the approved spec, the rubric, the fixed words around them in the judge's prompt, the judge model or its effort changed.
- [ ] 52. Given the report, then a part of its own shows the spec test. Its leaderboard orders the setups by mean score over 3 runs of all 15 tickets, a failed run or one without a finished spec review counting 0, then by fewer tokens; a setup with a run missing or unscored has no rank, and the approved specs' mean score stands beside. Per setup and tier it shows runs made, runs with a spec, the mean score and how many are scored, the runs whose spec review was not finished, and tokens, calls for a path outside and holes in the guard as in criterion 15. No winner is recorded, and nothing is added to the writing test's figures.
- [ ] 53. Given the 15 approved specs, then all 15 code references are made new from them (criterion 13). No earlier reference solution is kept or compared, and the planted review cases are made new on top of the new references (criterion 27).

## Plan
SFGR-688, criteria 14 and 51. Removed before the pull request is ready.

**Design:**
- One rule says which parts of a spec are left out, in `ShownSpec`, used by the spec judge and by `--reference-spec`: a part under a `##` heading whose first word is Design, Slices or Plan, in any case, up to the next `#` or `##` heading outside a code fence. `## Planning` is kept.
- A stored score, of a change and of a spec, also holds the judge's effort and a hash of the prompt's fixed words. The hash is made from the prompt as it is written, with fixed placeholders for the rubric, what the texts are judged against, the marker of a spec prompt and one scored text, so no number has to be raised by hand. A score stored without the two is made again.

**Slices:**
1. One rule for the left out parts - tests: 51 (parts left out), 49 (no design, slices or plan stored)
2. Effort and fixed words in the basis of both scores (after criteria 14 and 51 are approved) - tests: 14 and 51 (scored again)

**Files:**
- `tools/model-bench/ModelBench/Judging/ShownSpec.cs`, `Authoring/ReferenceSpec.cs` (slice 1)
- `ModelBench/Judging/SpecScore.cs`, `SpecJudge.cs`, `Score.cs`, `ScoringBasis.cs`, `Judge.cs`, `RunScores.cs`, `JudgeSession.cs` (slice 2)
- `tools/model-bench/README.md`, "Write a reference spec" (slice 1), "Score the changes" (slice 2), "Score the specs" (both)
- Tests: `ModelBench.Tests/SpecJudgeTests.cs`, `ReferenceSpecTests.cs` (slice 1), `JudgeTests.cs`, `JudgeReportTests.cs`, `FinalsReportTests.cs` (slice 2)

**Steps:**
- [x] `SpecJudgeTests.Assert_the_judge_sees_no_left_out_part_whatever_follows_its_first_word` (`## Plan (short)`, `## design notes`, `## Slices:` do not reach the judge; `## Planning` does); it fails.
- [x] `ReferenceSpecTests.Assert_a_heading_quoted_in_a_code_block_is_stored` (a `## Plan` line inside a fence under Scope stays); it fails.
- [x] Use the one rule in both places; `--filter-class '*SpecJudgeTests' '*ReferenceSpecTests'` passes; README.
- [ ] `SpecJudgeTests.Assert_a_score_of_another_effort_or_other_fixed_words_is_made_again` (theory: the stored effort or hash is changed, then a second call judges again); it fails.
- [ ] `SpecJudgeTests.Assert_the_stored_hash_of_the_fixed_words_follows_the_sent_prompt` (with one run spec equal to the approved one, so that one spec is sent: the prompt with its rubric, ticket, marker and spec replaced by the placeholders hashes to the stored value); it fails.
- [ ] The same two tests for a change in `JudgeTests`; they fail.
- [ ] Add both to the two scores and their bases; `--filter-class '*JudgeTests' '*SpecJudgeTests' '*JudgeReportTests' '*FinalsReportTests'` passes; README.
