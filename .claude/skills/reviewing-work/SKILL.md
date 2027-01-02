---
name: reviewing-work
description: Use when a spec, implementation plan, design document, code change or finished pull request in this repo needs a review, or before calling a pull request ready.
---

# Reviewing work

Fresh subagents review, never the author. Only the user can waive a review; a prompt that forbids subagents limits helpers, not reviewers. Everything needed is in `.claude`, no plugin required. The session that wrote the work owns its review until its READY line.

## How reviews are used

1. Run one pass.
2. No Critical or Important finding: the review is clean. Fix the open Minor ones, in one commit, and stop.
3. Else fix the Critical, Important and open Minor findings, in one commit, then run a `fix` pass, unless the fix is applied word for word as proposed ("The loop"). Go back to 2.

At most 5 passes for one review, `fix` passes included: a limit, not a goal, so never run a pass only to reach a number. Later commits get a pass of their own ("The loop").

A large change (not kind `combined`) gets its code and security passes at the same time: start both reviewers in one message and wait for both. They share one limit of 5, and the findings of both are fixed in one commit, which gets one `fix` pass.

## Kinds of review

| Kind | When | The reviewer gets |
|---|---|---|
| Spec | A spec or design document is written | The document, the documents it builds on, and the ticket (no ticket: the request) |
| Plan | The implementation plan is written, before any code | Spec, plan |
| Code | The change is implemented, or one slice of a multi-slice spec | Spec, git range, coding-guidelines |
| Security | At the same time as the code review, never after it (large changes) | Spec, git range |
| Docs | Only `.md` files changed, none of them a spec, plan or design document, or under `tools` or `tests` | The criteria from the brief, git range |
| Final | The spec is finalized (for several slices, in the last slice's PR) | Finalized spec, branch, PR link |

Two more kinds: `combined` (spec-driven-development, "Size and slices") and `fix` ("The loop").

## One pass

1. Take model and effort from your brief. Without a brief, unless you are the coordinating session: sonnet, high.
2. Before starting the reviewer, note `git rev-parse HEAD`, `git status --porcelain` and `git diff | sha256sum`.
   - Start one new subagent of type `reviewer` ([reviewer.md](../../agents/reviewer.md)), or `text-reviewer` ([text-reviewer.md](../../agents/text-reviewer.md)) for kind `docs` and a `fix` pass after it (both have no edit or subagent tools), with that `model` and `effort`, and wait for it.
   - If the type is not loaded, start a `general-purpose` one the same way (not a fork), and add to the review line in the PR that it ran without the tool block.
   - The whole prompt: `Read .claude/skills/review-pass/SKILL.md and follow it. Kind: <kind>. Spec: <spec or design path>. Range: <git range or PR, or the plan path>.` For kind `docs`, and a `fix` pass after it, write `Criteria: <the brief's Done when, word for word>` instead of `Spec:`.
   - Add, by kind:
     - `fix`: `Findings: <the findings>`.
     - `spec`, and a `fix` pass after it: `Ticket: <file>`. The file is outside the checkout and holds, word for word, the ticket and what the user decided after it; with no ticket, or none you can read, it holds instead the request as the user or your brief put it, and the later decisions.
     - A plan pass on only some tasks (writing-plans, "After the plan"): `Task: <N>, <M>`.
     - `code`, `final` and `combined`, and a `fix` pass after one of them: `Push output: <file of the push's output>`; that push starts at the same time (writing-code-well, "The full check").
     - `code`, `combined` and `final`: `Approval: <the link after the brief's "approved", or none>` (coordinating-subagents, "On report", where approvals are recorded).
   - Do not add your own conclusions or say what you expect.
   - When it ends, compare all three again. If any differs, the reviewer changed the work: do not count this pass, report to the coordinating session what changed, and look at each change before discarding it, since some may be yours.
3. If there is no subagent tool, do not review your own work and do not call it ready.
   - Commit what you have, and end with `BLOCKED` naming the reviews that are missing, for whoever gave you the task, who runs them.
   - Write no code against a spec, plan or design that had no clean review and was not accepted or waived.
4. Apply the findings. If one is wrong, answer it with proof in the PR instead of dropping it silently. If one changes something the user decided, ask the user first.
5. In the PR description, the result is one line: see writing-pr-descriptions.

## Docs changes

A change whose exact text the user gave, word for word and with its place, gets no review at all, no docs pass either, and no review table: it is marked ready on its Proof of testing comment alone. The repo check still runs at its push. A change that adds or alters anything beyond that text is reviewed as below.

A change of kind Docs gets one `docs` pass in place of code, security and final:

1. Make the change, read its diff once, and search the skills and docs for other places that state the old rule.
2. Commit, then push in the background and start the reviewer at the same time: it does not need the push's result.
3. Fix the findings in one commit and push it. If one was Critical or Important and its fix is not word for word as proposed, its `fix` pass runs at the same time as the push ("The loop").
4. When the review is clean and the last push has passed, open the PR and post its two comments.

## The loop

- **Before the first code, security, final or combined pass** the author has done the checklist in writing-code-well.
- **The `fix` pass** gets the diff of the fix, then the findings. It checks that they are solved, that nothing else broke, and the criteria the fix touches; no full round again. A fix gets no `fix` pass only when `dotnet run tools/fix-check/FixCheck.cs -- <reviewed commit> <each reply, unchanged, in a file>`, run after the fix commit, says `word for word`: every reviewer's `diff` block applied, nothing else. Any other fix gets one.
- **Later commits,** also from PR feedback, but not a fix of only Minor findings: a `fix` pass on only the new diff, with what the commits had to solve as its findings. Collect feedback commits and review them together.
- **A commit that fixes only Minor findings** gets no pass, except a part that changes behaviour beyond its finding or becomes a redesign: that part gets a `fix` pass; at the limit, no pass runs and the PR names it as not reviewed.
- **A merge of main without conflict,** as git made it, gets no pass. A change made by hand in it, or after it, gets one.
- **At the limit,** with the fifth pass not clean: stop and end with `BLOCKED` and what is still open. The coordinating session decides: fix, split, simplify or accept. Without one, ask the user.
- A fix adds no new behavior, except as the Minor-fix bullet allows. A criterion that describes behavior already needed is fine. A finding that asks for more is an idea for later.

## Who waits for CI

CI takes longer than a review, so no review waits for it, and reviewers never count its state as a finding.

- The author does not wait for CI before READY: its Proof of testing says whether CI had run on the commit when it was posted, and says `[skip ci]` too.
- In `0815Mensch/ryan-starter-project` only, a push may leave tests to CI (writing-code-well, "The full check"): the author still does not wait, and nobody merges before CI is green on the head commit.
- The coordinating session waits for CI before a merge and checks it on each report (coordinating-subagents, merging.md); without one, the user does, before merging.

## Before calling a PR ready

`(cd tools/pr-status && dotnet run PrStatus.cs)` shows the state of all open pull requests; it reads both comments by the commit they name.

- Except under the exact-text rule, a PR is ready only with a clean review and these comments on it. When the review is clean and the last commit's push has passed, post both once: the **review result** (final, combined or docs review) with the acceptance criteria table, one row per criterion, and **Proof of testing**. The criteria stand in the review comment, the runs in the proof.
  - A change under the exact-text rule ("Docs changes") gets only the Proof of testing.
  - A design document without code gets only the spec review: it must be clean, and there is no table.
  - A pass that is not clean gets no comment of its own: its findings go into that one table with their status.
  - Only a commit after that needs new comments (the review one: [comment-layouts.md](comment-layouts.md), "Later review results").
- An earlier slice's PR is ready as the ready red flag says (spec-driven-development, "Red flags": "A PR called ready").
- Every PR needs a **Proof of testing** comment for its last commit; the user does not want untested PRs. The author posts it anew with the result of that commit's push (writing-code-well, "The full check"), also when a coordinating session finishes the PR. Parts, rules and layouts of both comments, with examples: [comment-layouts.md](comment-layouts.md).
- Never claim a run that did not happen; a green CI repeats the author's tests and does not replace the author's own run. Anything that could run here but was not run, or failed, means not ready.
  - In `0815Mensch/ryan-starter-project` only, not the tests a push left to CI: CI green on the head commit is their proof.
- After a new commit the proof is renewed from its own push; main moving on alone does not make it stale, except while CI is skipped (`[skip ci]`): then writing-code-well, "The full check", applies before READY.
- A coordinator who passes "ready" on checks for the table and the proof first.
- Every pull request is assigned to the person whose session it is (login: `gh api user --jq .login`): `gh api -X POST repos/<owner>/<repo>/issues/<n>/assignees -f 'assignees[]=<login>'`.
- A reviewer is requested as that person chooses: `gh api -X POST repos/<owner>/<repo>/pulls/<n>/requested_reviewers -f 'reviewers[]=<login>'`.
