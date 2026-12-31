# model-bench: Review test and spec review test

Part of the [model-bench spec](spec.md): the tests of code review and spec review.

## Decided by the owner

- The review test runs with skills, and shows reviews without them apart, in no order, only where the fallback of criterion 62 ran (27 Dec 2026; SFGR-642). With skills a review gets the review prompt of a with-skills chain, not the bench prompt (30 Dec 2026).
- False alarms are punished (31 Dec 2026, SFGR-620): the leaderboards of both review tests order first by planted defects found minus clean cases rejected; a failed review of a clean case counts as rejected. A clean case answered "Not clean" counts as rejected only where the judge finds none of the review's Critical and Important findings valid (a wrong or overvalued one is not): that is a false alarm. With a valid one it is not rejected. Minor findings are not judged.

## Assumptions, for the owner to change

- The spec review test runs with skills only, for the reason the spec test does. Its reviewer gets the ticket beside the spec, as the spec test's reviewer does: without it a missing requirement cannot be seen.
- A planted defect of a spec is an error by the spec rubric. No test can show it, so a fresh reviewer's confirmation is all that checks it. The cases are those of the four review tickets.
- The leaderboard of the spec review test orders by planted defects found minus clean specs rejected (a false alarm or a failed review), then by fewer clean specs rejected, fewer failed reviews, fewer findings that name no planted defect, and fewer tokens. The review test's leaderboard is ordered the same way.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Review test
- [ ] 27. Given the review cases, then each of the four review tickets (tier 1 and `3-3-loan-limit`) has, beside its approved spec, three fixed changes: the reference (clean) and the reference with one of two planted defects. A planted one fails at least one hidden test, the self-test verifies this, and a fresh reviewer confirms the cases.
- [ ] 28. Given `--review-test` with a list of models, then each reviews each of the 12 cases 3 times with skills (criterion 34), each time in a fresh session. Nobody fixes anything.
- [ ] 29. Given the report, then it shows per model, level and wrapper: planted defects found (of 24), findings that name no planted defect, clean cases answered "Not clean" (of 12, those with a valid finding apart from the false alarms), failed reviews and tokens. Fable decides whether a finding names the planted defect and, on a clean case, whether each Critical or Important finding is valid. The reviews with skills make the one leaderboard, ordered by the most planted defects found minus clean cases rejected (a false alarm, which is "Not clean" with no valid finding, or a failed review), then fewer clean cases rejected, fewer failed reviews, fewer findings that name no planted defect, and fewer tokens; a row with a review missing or not yet judged has no rank. Only where reviews without skills were made (criterion 62), their figures stand apart, in no order and without a rank. The owner picks the code reviewer of a chain from the leaderboard.
- [ ] 34. Given a review with skills, then it gets the reviewer prompt of a with-skills chain (criterion 37) instead of the bench review prompt: 36 reviews per model. A local model reviews in the wrapper of the recorded winner. (Number 34 follows criterion 33.)
- [ ] 62. (The number follows criterion 61.) Given a model whose 36 reviews with skills are all judged and name at most 4 of the 24 planted defects (fewer than 1 in 5: it fails nearly everything), then the next `--review-test` call also reviews each case 3 times without skills, each time in a fresh session that gets what a reviewer gets in a run, and the report shows both, never added up.

### Spec review test
Numbers 54 to 56 follow criterion 53.
- [ ] 54. Given the spec review cases, then each of the four review tickets has three fixed specs: its approved spec (clean) and that spec with one of two planted defects, each described in one line. A planted defect is a requirement of the ticket missing or contradicted, a criterion that cannot be tested, or behaviour out of scope. A fresh reviewer confirms the cases, and the self-test verifies that each still applies to the approved spec.
- [ ] 55. Given `--spec-review-test` with a list of models, then each reviews each of the 12 specs 3 times with skills (36 reviews per model), each time in a fresh session that gets the reviewer prompt a with-skills chain gives for a spec, the ticket, and a line that the spec has no design, slices or plan on purpose. Nobody fixes anything. A local model reviews in the wrapper of the recorded winner.
- [ ] 56. Given `--judge` and the report, then Fable decides whether a finding names the planted defect and, on a clean spec, whether each Critical or Important finding is valid, and a leaderboard of its own shows per model, level and wrapper: planted defects found (of 24), findings that name no planted defect, clean specs answered "Not clean" (of 12, those with a valid finding apart from the false alarms), failed reviews and tokens. It orders by the most planted defects found minus clean specs rejected (a false alarm or a failed review, as criterion 29), then fewer clean specs rejected, fewer failed reviews, fewer findings that name no planted defect, and fewer tokens; a row with a review missing or not yet judged has no rank. It is never added to the review test's figures. The owner picks the spec reviewer of a chain from it.
