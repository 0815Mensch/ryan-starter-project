# model-bench: Review test and spec review test

Part of the [model-bench spec](spec.md): the tests of code review and spec review.

## Decided by the owner

- The review test runs with skills, and shows reviews without them apart, in no order, only where the fallback of criterion 62 ran (27 Dec 2026; SFGR-642). With skills a review gets the review prompt of a with-skills chain, not the bench prompt (30 Dec 2026).
- False alarms are punished (31 Dec 2026, SFGR-620): the leaderboards of both review tests order first by planted defects found, plus half of those rated too low, minus clean cases rejected; a failed review of a clean case counts as rejected. A clean case answered "Not clean" counts as rejected only where the judge finds none of the review's Critical and Important findings valid (a wrong or overvalued one is not): that is a false alarm. With a valid one it is not rejected. A Minor finding counts in no rank, except where only Minor findings name the planted defect.
- The judges tell more apart (1 Jan 2027, SFGR-684): a finding on a clean case that is not valid is either worth at most Minor or invented; on a planted case Minor findings are matched too, and a defect only a Minor one names stays not found, yet counts half a point in the order of both leaderboards; the matching judge sees the planted diff.
- The judges guess less (1 Jan 2027, SFGR-692): the judge of a finding on a clean change sees all files under `src/` and `tests/` with the change, not only the touched ones; unsure between valid and at most Minor, it says at most Minor; a finding that only says a test is missing or weak, without naming the wrong behaviour, does not match a planted defect.
- A review is not read as "found nothing" because of its format (1 Jan 2027, SFGR-690).
- Every ticket has planted defects for both review tests (2 Jan 2027, SFGR-703; only four tickets had review cases before): per ticket one clean case and two planted ones, of the code and of the spec. It means many more runs, and that is wanted.
- The code review test shows a finalized spec (2 Jan 2027, SFGR-261): finished code beside an unfinalized spec is a fault that reviewers rightly name, and they were counted as false alarms for it. `spec.md` of a ticket stays as approved, and writers and reference runs start from it. The finalized spec of the reference is stored beside it; Fable at high effort wrote those of the 15 references, each session briefed as the author of the change.

## Assumptions, for the owner to change

- A match of a finding stored before the judge got the planted diff is kept: only a changed finding, defect line or judge model asks again, so `Found` and `Unmatched` of judged reviews do not move. Deleting `scores/findings` in the results folder has them all judged again.
- The same holds for SFGR-692: new words of a judge's prompt, or more files shown to it, ask nothing again. Deleting `scores/findings` and `scores/clean-findings` in the results folder has everything judged again.
- The spec review test runs with skills only, for the reason the spec test does. Its reviewer gets the ticket beside the spec, as the spec test's reviewer does: without it a missing requirement cannot be seen.
- A planted defect of a spec is an error by the spec rubric. No test can show it, so a fresh reviewer's confirmation is all that checks it. The cases are those of all 15 tickets.
- The leaderboard of the spec review test orders by planted defects found, plus half of those rated too low, minus clean specs rejected (a false alarm or a failed review), then by fewer clean specs rejected, fewer failed reviews, fewer Critical and Important findings that name no planted defect, and fewer tokens. The review test's leaderboard is ordered the same way.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Review test
- [ ] 27. Given the review cases, then each of the 15 tickets has, beside its approved spec, three fixed changes: the reference (clean) and the reference with one of two planted defects, and with them the finalized spec of the reference (criterion 85). A planted one fails at least one hidden test, the self-test verifies this, and a fresh reviewer confirms the cases.
- [ ] 28. Given `--review-test` with a list of models, then each reviews each of the 45 cases 3 times with skills (criterion 34), each time in a fresh session. Nobody fixes anything.
- [ ] 29. Given the report, then it shows per model, level and wrapper: planted defects found (of 90), those found but rated too low (only a Minor finding names them; they count as not found), Critical and Important findings that name no planted defect, invented findings on clean cases, clean cases answered "Not clean" (of 45, those with a valid finding apart from the false alarms), failed reviews and tokens. Fable decides whether a finding of any severity names the planted defect, with the planted diff before it (one that only says a test is missing or weak, without naming the wrong behaviour, does not), and, on a clean case, whether each Critical or Important finding is valid, worth at most Minor or invented, with all files under `src/` and `tests/` before it for a change and, unsure between valid and at most Minor, saying at most Minor. With each of these answers the judge gives one sentence of reason, which is stored with it. The reviews with skills make the one leaderboard, ordered by the highest score, which is planted defects found plus half of those rated too low minus clean cases rejected (a false alarm, which is "Not clean" with no valid finding, or a failed review), then fewer clean cases rejected, fewer failed reviews, fewer Critical and Important findings that name no planted defect, and fewer tokens; a row with a review missing or not yet judged has no rank. Only where reviews without skills were made (criterion 62), their figures stand apart, in no order and without a rank. The owner picks the code reviewer of a chain from the leaderboard.
- [ ] 34. Given a review with skills, then it gets the reviewer prompt of a with-skills chain (criterion 37) instead of the bench review prompt: 135 reviews per model. A local model reviews in the wrapper of the recorded winner. (Number 34 follows criterion 33.)
- [ ] 62. (The number follows criterion 61.) Given a model whose 135 reviews with skills are all judged and find at most 17 of the 90 planted defects (fewer than 1 in 5: it fails nearly everything), then the next `--review-test` call also reviews each case 3 times without skills, each time in a fresh session that gets what a reviewer gets in a run, and the report shows both, never added up.
- [x] 85. (The number follows criterion 84.) Given a ticket with review cases, then its folder holds, beside the approved spec, the finalized spec of the reference as `final-spec.md`, with every criterion of the approved one under its number and in its words. The review test shows it to the reviewer of each of its cases, clean and planted, with skills or without, and the judge of a finding on a clean code case gets it too. No copy and no prompt of a writer, a spec writer, a spec reviewer or a reference's solving session holds it. A later `--reference` stores the finalized spec of its solving run with the reference.

### Spec review test
Numbers 54 to 56 follow criterion 53.
- [ ] 54. Given the spec review cases, then each of the 15 tickets has three fixed specs: its approved spec (clean) and that spec with one of two planted defects, each described in one line. A planted defect is a requirement of the ticket missing or contradicted, a criterion that cannot be tested, or behaviour out of scope. A fresh reviewer confirms the cases, and the self-test verifies that each still applies to the approved spec.
- [ ] 55. Given `--spec-review-test` with a list of models, then each reviews each of the 45 specs 3 times with skills (135 reviews per model), each time in a fresh session that gets the reviewer prompt a with-skills chain gives for a spec, the ticket, and a line that the spec has no design, slices or plan on purpose. Nobody fixes anything. A local model reviews in the wrapper of the recorded winner.
- [ ] 56. Given `--judge` and the report, then Fable decides about the findings as criterion 29 says, with the planted diff of the spec, and a leaderboard of its own shows per model, level and wrapper: planted defects found (of 90), those rated too low, Critical and Important findings that name no planted defect, invented findings, clean specs answered "Not clean" (of 45, those with a valid finding apart from the false alarms), failed reviews and tokens. It orders by the highest score, which is planted defects found plus half of those rated too low minus clean specs rejected (a false alarm or a failed review, as criterion 29), then fewer clean specs rejected, fewer failed reviews, fewer Critical and Important findings that name no planted defect, and fewer tokens; a row with a review missing or not yet judged has no rank. It is never added to the review test's figures. The owner picks the spec reviewer of a chain from it.

### Named tickets and repeats
Asked for by the owner on 2 Jan 2027 (SFGR-705). Numbers 79 to 84 follow criterion 78. Criteria 28, 34, 55 and 62 hold for a call without `--ticket`.

- [ ] 79. Given `--review-test` or `--spec-review-test` with `--ticket`, once for each ticket, then each model reviews the cases of the named tickets only.
- [ ] 80. Given such a call, then each of those cases is reviewed as many times as `--repeats` says, and 3 times without it. A number other than 3 without `--ticket` is refused, as for a run.
- [ ] 81. Given a named ticket that does not exist or has no cases of the test asked for, then the call is refused before any session.
- [ ] 82. Given a `--review-test` call with `--ticket`, then it makes no reviews without skills, as a run of named tickets has no fallback.
- [ ] 83. Given stored reviews of a repeat above 3, then they count with the others in the figures of the same leaderboards and of the table of reviews without skills (the totals of criteria 29 and 56 are those of 3 repeats).
- [ ] 84. Given a setup with a further repeat, then its score, and the counts that break a tie in the order, weigh each case the same, as 3 reviews of it.

### Reading a review
These hold for every review the runner reads: of the two review tests, of a run with a reviewer, inside a handoff or continuous run, and of `--reference` and `--reference-spec`.

- [ ] 69. (The number follows criterion 68.) Given a review, then a Critical, Important or Minor finding is read also where the severity stands in brackets, in a heading or label above list items, in a table row, or in brackets after the place.
- [ ] 70. Given a finding that goes on over further lines, then the judge gets all of them.
- [ ] 71. Given a line that says there is no finding of a severity (`Critical: none`), or prose that only starts with a severity word (`Important to note: ...`), then it is no finding.
- [ ] 72. Given a verdict line with words after `Not clean`, with punctuation and words after `Clean`, or with more text on later lines, then the verdict is read. `Clean or Not clean` stays unreadable.
- [ ] 73. Given a review that is "Not clean" or unreadable and from whose reply no finding is read, then the whole reply is judged as one finding. An unreadable review still counts as failed, and the findings read in it are judged too.

