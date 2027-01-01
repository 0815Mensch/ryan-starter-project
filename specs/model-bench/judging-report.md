# model-bench: Reference, judging and report

Part of the [model-bench spec](spec.md): the reference, the judge, the report and the writing leaderboard.

## Decided by the owner

- The judge is not told which change is the reference. It scores every change, the reference too, against a solution it would accept unchanged (29 Dec 2026, SFGR-560).
- The writing test and the code review test each have an ordered leaderboard too, like the spec test and the spec review test (31 Dec 2026, SFGR-620). The code review one is ordered as the spec review one; the writing one as the wrappers are (criterion 21), as far as that applies. Winners, screen and finals stay as they are.

## Assumptions, for the owner to change

- The writing leaderboard orders setups by counted runs, then fewer tokens; the rule of criterion 21 on free wrappers does not apply to setups. No order of the full run existed before. It counts only the tiers the ladder reaches, and a setup whose ladder is not finished has no rank.
- In every leaderboard the tokens are all four kinds added up (input, output, cache write and cache read), since a Claude session reads much of its input from the cache. Each report has its own leaderboards; the comparison puts the rows of both parts of the full run into one order by the same rule.
- A run that passed but did not follow the workflow still passes its tier (criterion 5): the flag decides rankings only.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Reference, judging, report
- [ ] 13. Given `--reference`, then Fable at high effort solves the ticket with its approved spec, with skills and without the hidden tests, and fresh Fable sessions at high effort review it until one finds nothing Critical or Important, at most 4 rounds. Its solving session gets the brief of criterion 35, as a continuous worker, and a last reply of `BLOCKED` stores no reference. Otherwise no reference is stored and the ticket is not used until a person has looked. A stored solving run whose run key still matches (criterion 11; this key covers the review prompt and the review rules too) is checked again with its stored reviews, with no new solving or review session. A rejection from the stored reply, result or review verdict stays until its run folder under `bench-results/references/` is deleted; the grade of the change alone is measured anew. A solving run with a hole in the guard (criterion 12) judges nothing: the stored reference is left as it was, and the next call solves the ticket again.
- [ ] 14. Given `--judge`, then Fable scores passing changes from 1 to 5 by the rubric, blind, with the ticket and its approved spec, in groups of at most 4 that always include the reference. With each change's diff it gets the files under `src/` and `tests/` that the change touches, as they are after it, under the same letter. The judge is not told which change that is. A change is scored once, and again only when it, the ticket, the approved spec, the reference, the rubric, the fixed words around them in the judge's prompt, the judge model or its effort changed.
- [ ] 15. Given the report, then it shows per setup and tier: passes out of the runs made, runs with a call for a path outside that was refused or has no result, failures per reason, the last replies of writers with skills (`READY`, `BLOCKED`, none readable), the runs that passed but did not follow the workflow, with skills the review method and the number of reviews, the mean score beside the reference's, and per role and model the tokens per run with one weighted figure (cost at API prices; none for local models). It names those calls for each run that has any, and each hole in the guard, those of reference runs too.
- [ ] 16. Given resumed sessions, then their running totals are counted once.
- [ ] 58. (The number follows criterion 57.) Given a screen report or a finals report, then it has the heading `## What the tickets test` and under it, for every ticket in the report, one line with the abilities the ticket tests, taken from reading the ticket and its hidden tests, and how likely such a request is in real work (common, occasional or rare). Scoring, ranking and the tickets do not change. The lines:
  - `2-1-opening-hours` (occasional request): Write a new class from a stated text format: one opening day per line, open from the opening time up to but not at the closing time, closed on a day without a line, LF and CR LF read alike, any other line refused with an error that names its number.
  - `3-1-tool-condition` (common request): Carry a new field through existing code: a tool's condition is saved and read back, a file from before the field still loads, and lending a damaged tool is refused with a new result while a worn one is lent.
  - `3-3-loan-limit` (common request): Add one rule across two classes: a member holds at most 3 tools, open loans and reservations together, checked on borrowing and on reserving, without counting returned loans, other members' tools or a reserved tool twice.
  - `4-1-reservation-queue` (occasional request): Turn one reservation per tool into a queue with deadlines: served in order with no member twice, 3 days to collect from a return at the desk, the following days for each next member worked out from the date, lapsed places dropped, cancelling moves the next up, other tools untouched. This ticket is bigger than a normal story (likely two): failing it does not show that a model fails smaller stories.

### Writing leaderboard
Number 57 follows criterion 56.
- [ ] 57. Given the report, then one leaderboard of the writing test shows one row per setup with skills and place, ordered by counted runs of repeats 1 to 3 (passed and followed the workflow), then by fewer tokens over the counted runs. A setup whose ladder is not finished has no rank. Only where a fallback ran (criterion 61), its runs without skills stand apart, in no order and without a rank. It names no winner and changes no recorded winner, screen order or finals.
