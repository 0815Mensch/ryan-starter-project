---
name: reviewing-work
description: Use when a spec, implementation plan, design document, code change or finished pull request in this repo needs a review, or before calling a pull request ready.
---

# Reviewing work

Reviews are done by fresh subagents, never by the author. Everything needed is in `.claude`, no plugin required. The session that wrote the work owns its review until its READY line.

## How reviews are used

1. Run one pass.
2. No Critical or Important finding: the review is clean. Fix or leave the Minor ones, and stop.
3. A Critical or Important finding: fix it, then run another pass, of kind `fix`, unless the fix is applied word for word as proposed (see The loop). Go back to 2.

At most 5 passes for one review, the first and its `fix` passes counted together. That is a limit, not a goal: never run a pass only to reach a number. Later commits, such as from PR feedback, get a pass of their own ("The loop").

## Kinds of review

| Kind | When | The reviewer gets |
|---|---|---|
| Spec | A spec or design document is written | The document and the documents it builds on |
| Plan | The implementation plan is written, before any code | Spec, plan |
| Code | The change is implemented, or one slice of a multi-slice spec | Spec, git range, coding-guidelines |
| Security | Together with or after the code review | Spec, git range |
| Docs | Only `.md` files changed, none of them a spec, plan or design document, or under `tools` or `tests` | The criteria from the brief, git range |
| Final | The spec is finalized (for several slices, in the last slice's PR) | Finalized spec, branch, PR link |

Two more kinds: `combined` ("Small changes") and `fix` ("The loop").

## One pass

1. Take model and effort from your brief. Without them, pick by the first row that fits what the review covers: security, an unclear cause, or sonnet failed twice: opus, high; parsers, or hooks into another program: opus, medium; docs or skills only: haiku, low; a small change with clear criteria and an existing pattern (trial): its reviews are sonnet, medium; anything else, ordinary code too: sonnet, high.
2. Before starting the reviewer, note `git rev-parse HEAD`, `git status --porcelain` and `git diff | sha256sum`. Start one new subagent of type `reviewer` ([reviewer.md](../../agents/reviewer.md)), or `text-reviewer` ([text-reviewer.md](../../agents/text-reviewer.md)) for kind `docs` and a `fix` pass after it (both have no edit or subagent tools), with that `model` and `effort`, and wait for it. If the type is not loaded, start a `general-purpose` one the same way (not a fork), and add to the review line in the PR that it ran without the tool block. The whole prompt: `Read .claude/skills/review-pass/SKILL.md and follow it. Kind: <kind>. Spec: <spec or design path>. Range: <git range or PR, or the plan path>.` For kind `docs`, and a `fix` pass after it, write `Criteria: <the brief's Done when, word for word>` instead of `Spec:`. For kind `fix`, add `Findings: <the findings>`. For kinds code, final and combined, and a `fix` pass after one of them, add `Push output: <file of the push's output, or none yet>` (writing-code-well, "The full check"). Do not add your own conclusions or say what you expect. When it ends, compare all three again. If any differs, the reviewer changed the work: do not count this pass, report to the coordinating session what changed, and look at each change before discarding it, since some may be yours.
3. If there is no subagent tool, do not review your own work and do not call it ready. Commit what you have, and end with `BLOCKED` naming the reviews that are missing, for whoever gave you the task, who runs them. Write no code against a spec, plan or design that had no clean review and was not accepted or waived.
4. Apply the findings. If one is wrong, answer it with proof in the PR instead of dropping it silently. If one changes something the user decided, ask the user first.
5. In the PR description, the result is one line: see writing-pr-descriptions.

## Small changes

Under about 200 changed lines, tests not counted, one reviewer does code, security and final together after finalize: kind `combined`. Larger changes get separate reviews. An earlier slice of a multi-slice spec is not finalized yet: its PR gets code and security on its own diff, as one `combined` pass under the same size, with no final part. Larger slices get separate code and security reviews.

## Docs changes

A change whose exact text the user gave, word for word and with its place, gets no review at all: no pass of any kind, the docs pass included. The repo check still runs at its push. Such a PR has no review table; it is marked ready on its Proof of testing comment alone. A change that adds or alters anything beyond that text is reviewed as below.

A change of kind Docs gets one `docs` pass in place of code, security and final:

1. Make the change, read its diff once, and search the skills and docs for other places that state the old rule.
2. Commit, then push in the background and start the reviewer at the same time: it does not need the push's result.
3. Fix the findings in one commit and push it. If one was Critical or Important and its fix is not word for word as proposed, its `fix` pass runs at the same time as the push (see The loop).
4. When the review is clean and the last push has passed, open the PR and post its two comments.

## The loop

- **Before the first code, security, final or combined pass** the author has done the checklist in writing-code-well.
- **The `fix` pass** gets the diff of the fix and, after it, the findings. It checks that they are solved, that nothing else broke, and the criteria the fix touches. No full round again. A fix applied word for word as the review proposed it gets no `fix` pass; any other fix gets one.
- **Later commits,** also from PR feedback, but not a fix of only Minor findings: a `fix` pass on only the new diff, with what the commits had to solve as its findings. Collect feedback commits and review them together.
- **At the limit,** with the fifth pass not clean: stop and end with `BLOCKED` and what is still open. The coordinating session decides: fix, split, simplify or accept. Without one, ask the user.
- A fix adds no new behavior. A criterion that describes behavior already needed is fine. If a finding asks for more than that, it is an idea for later.

## Before calling a PR ready

The state of all open pull requests in one call: `(cd tools/pr-status && dotnet run PrStatus.cs)`. It reads both comments by the commit they name.

Post both comments once, when the review is clean and the push of the last commit has passed. For a change under the exact-text rule ("Docs changes"), only the Proof of testing comment is posted. A pass that is not clean gets no comment of its own: its findings go into that one table with their status. Only a commit after that needs new comments. Each result stands in one of them: the criteria in the review comment, the runs in the proof.

Unless the change is under the exact-text rule ("Docs changes"), the final, combined or docs review is clean, and its **review result** comment is on the PR, with the acceptance criteria table (one row per criterion). A design document without code gets only the spec review: it must be clean, and there is no table. An earlier slice's PR is ready after its clean combined pass; its boxes stay `[ ]` until the last slice's PR.

Every PR also needs a **Proof of testing** comment for its last commit. The user does not want untested PRs. The author posts a new comment with the result of its push (writing-code-well, "The full check"), also when a coordinating session finishes the PR. Its parts, its rules, and the layouts of both comments with filled examples are in [comment-layouts.md](comment-layouts.md).

Never claim a run that did not happen. Anything that could run here but was not run, or failed, means not ready. After a new commit the proof is renewed from its own push; main moving on alone does not make it stale, except while CI is skipped (`[skip ci]`): then writing-code-well, "The full check", applies before READY. A coordinator who passes "ready" on checks for the table and the proof first.

Just before its `READY` line, the session unsubscribes from the PR (`unsubscribe_pr_activity`) and stays unsubscribed.

Every pull request is assigned to the person whose session it is. Their login is `gh api user --jq .login`; assign with `gh api -X POST repos/<owner>/<repo>/issues/<n>/assignees -f 'assignees[]=<login>'`. A reviewer is requested as that person chooses, with `gh api -X POST repos/<owner>/<repo>/pulls/<n>/requested_reviewers -f 'reviewers[]=<login>'`.

## Excuses

| Excuse | Reality |
|---|---|
| "I can check this diff myself" | You are anchored on what you wrote. Start a reviewer. |
| "The last commit is tiny" | Then its review is tiny too. |
| "My prompt says no subagents" | That limits helpers, not reviewers. Only the user can waive a review. |
| "All boxes are ticked" | The author ticked them. The final review proves them. |
| "CI is green, that is the proof" | CI repeats the author's tests. Run it yourself, try the edges, write down what happened. |
| "One more pass can't hurt" | It costs time and invites gold-plating. Stop at a clean pass. |
