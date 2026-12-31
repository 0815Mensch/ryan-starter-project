# Merging

Part of coordinating-subagents: which pull requests the coordinating session may merge, and how.

The coordinating session, and only it, may squash-merge two kinds of PR without the user: one that changes only files in `.claude/skills`, and one that changes only tests. All other sessions never merge.

## Checks before merging

Before merging, it reads the whole diff itself and checks, for the last commit:

- every changed file, also the old name of a moved one, is of that kind (tests: only files in the test projects; no product code, project or build files, workflows, specs, designs or other settings)
- CI ran and is green (no run for that commit, as with `[skip ci]`: the user merges; a job that the workflow itself leaves out does not count).
  - No run only because the workflow ignores every changed path is not the same as `[skip ci]`: it counts as green if the repo's check passed locally on the last commit with main merged in
  - In `0815Mensch/ryan-starter-project` only, the push leaves tests to CI. There no PR is merged, by this session or by the user on its advice, before CI is green on its head commit, and the line above does not apply. With no run, as with `[skip ci]`: get one first (start the CI workflow on the branch by hand, or push a commit without `[skip ci]`).
- the base is main, no comment from the user is open, and the description says all that changed
- independent `review-pass` runs are clean and together cover every commit up to the last one, a merge of main that needs no pass aside (reviewing-work, "The loop"); the author's own read-through does not count
- the description has the line "Merge: coordinating session may" with a reason. "Merge: user" or no line means the user merges. The coordinating session may change the line only towards the user
- in a skill, ask for every changed sentence: does it change what a session may do, must do, must ask, must report, or when it stops? If yes or unsure, the user merges. That it looks like an improvement does not matter

Right before merging, check with `get_session` that no session is still working on the PR, and that the PR's head is still the commit that was checked: the merge call names that sha, so GitHub refuses a later one.

- A pull request that the coordinating session may merge is frozen once reported ready: later changes go into a new one.
- The exceptions are merging main into it and retargeting.
- After either of them the same checks apply again.
- If it gets any commit other than a merge of main, also one for a review thread, the user merges it.

## What the user merges

The user merges everything else, also:

- anything mixed
- a PR without a CI run, as with `[skip ci]`, unless the only reason is that the workflow ignores every changed path ("Checks before merging"); in `0815Mensch/ryan-starter-project` only once CI is green
- a fix in the product code that came with a test
- a deleted or weakened test
- a new or changed approved picture
- a skill change that loosens or changes one of the user's rules, widens what Claude may do alone, or touches these merge rules (this file, or "Merging" in coordinating-subagents).

In any doubt: do not merge, ask the user.

## Merge, and afterwards

```bash
gh api repos/<owner>/<repo>/pulls/<n>/files --paginate --jq '.[]|"\(.status) \(.filename) \(.previous_filename//"")"'
gh api -X PUT repos/<owner>/<repo>/pulls/<n>/merge -f merge_method=squash -f sha=<checked sha>
```

After merging, tell the user in one line what went in. After a wrong merge, tell the user at once, offer to undo it, and merge nothing more until the cause is fixed.
