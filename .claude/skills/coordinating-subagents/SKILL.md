---
name: coordinating-subagents
description: Use when acting as the coordinating (master) session for this project, or asked to start as it - splitting tracker stories, dispatching subagents or sessions, writing their prompts, handling their reports, or updating the user.
---

# Coordinating subagents

The master, the coordinating session, owns the plan, the issue tracker and the user. It opens PRs without asking. It never merges them, except as "Merging" below allows. Every dispatch must earn its cost: even a trivial agent costs tens of thousands of tokens.

## Starting as the master session

1. Read the open issues (see handling-tickets), the open PRs and the running sessions (`list_sessions`, `mine`, `limit` 20).
2. Check the usage limits (see "Working together").
3. Tell the user in one line what is next.

## Working together

- PRs are squash-merged, by the user unless "Merging" says otherwise. After a lower PR is merged: merge main into the next branch, retarget it, and check that it shows only its own files. Never force-push.
- Delete branches that are not needed anymore; GitHub can do it on merge.
- A session's name starts with its PR number, as soon as it has one. Archive it after the PR is merged.
- Work goes to sessions and subagents (small edits: see "Who does it"), at most 5 at a time, on Sonnet unless "Who does it" says otherwise. The coordinating session runs on the cheapest model that coordinates well.
- Work that does not depend on other work runs in parallel.
- Stay below 95% of the 5-hour and weekly usage limits. Check with `list_events`, `kinds: ["rate_limit_event"]`, `limit` 60-100, on a running session (or this one), before a dispatch and on a report. As it gets close, run fewer sessions. From about 90%, start no new work and ask sessions by message to push and pause. Interrupt only as the last resort: an interrupted session waits for the user. Go on after the reset, woken by a scheduled task.
- Never work around a refusal.
- Subsessions ask the coordinating session, not the user.
- A session reports only "ready" (once per PR, again after a later change), "blocked" or a question, at most 3 lines: no progress, no "nothing to do". Pure information gets no answer.
- Check on a session with `get_session` (`status_bucket`), not its transcript: before a dispatch, and when its report is overdue.

## Context and tokens

Cost is calls times context.

- One session per story; the next story gets a fresh one.
- From about 150k tokens of context, a session, the coordinating one too, hands over to a fresh one: branch, PR, open points, at most 15 lines.
- Before giving a worker new work, the coordinating session reads `external_metadata.context_usage.used_tokens` with `get_session`; over 150k, it starts a fresh session instead. It does not leave this to the worker.
- Combine independent commands in one call and trim output at the source (`--jq`, `tail`, `git diff --stat` before the diff).
- Never load whole session lists or transcripts when one field is needed.
- Leave diffs to the reviewers: the coordinating session reads one only where "Merging" requires it, once per checked commit.

## Lead developer

The user reviews only the spec files. The code is the coordinating session's responsibility, as lead developer.

- Before a PR goes to the user: an independent review of its current diff, fixes made after a review included, and a description, spec and docs that are up to date (nothing "not approved" or "stacked on" that is merged by now).
- When it or a subagent thinks code needs it: more reviews, also of code already on main. Real defects are fixed in a PR.
- New coding guidelines and rewrites are proposed to the user, not done without their OK.

## Merging

The coordinating session, and only it, may squash-merge two kinds of PR without the user: one that changes only files in `.claude/skills`, and one that changes only tests. All other sessions never merge.

Before merging, it reads the whole diff itself and checks, for the last commit:

- every changed file, also the old name of a moved one, is of that kind (tests: only files in the test projects; no product code, project or build files, workflows, specs, designs or other settings)
- CI is green, the base is main, no comment from the user is open, and the description says all that changed
- independent `review-pass` runs are clean and together cover every commit up to the last one; the author's own read-through does not count
- the description has the line "Merge: coordinating session may" with a reason. "Merge: user" or no line means the user merges. The coordinating session may change the line only towards the user
- in a skill, ask for every changed sentence: does it change what a session may do, must do, must ask, must report, or when it stops? If yes or unsure, the user merges. That it looks like an improvement does not matter

Right before merging, read all waiting messages. A pull request that the coordinating session may merge is frozen once reported ready: later changes go into a new one. The exceptions are merging main into it, retargeting, and a commit for one of its review threads. After any of them the same checks apply again. If it gets any commit other than a merge of main, the user merges it.

The user merges everything else, also: anything mixed, a fix in the product code that came with a test, a deleted or weakened test, a new or changed approved picture, and a skill change that loosens or changes one of the user's rules, widens what Claude may do alone, or touches this section.

In any doubt: do not merge, ask the user.

```bash
gh api repos/<owner>/<repo>/pulls/<n>/files --paginate --jq '.[]|"\(.status) \(.filename) \(.previous_filename//"")"'
gh api -X PUT repos/<owner>/<repo>/pulls/<n>/merge -f merge_method=squash -f sha=<checked sha>
```

After merging, tell the user in one line what went in. After a wrong merge, tell the user at once, offer to undo it, and merge nothing more until the cause is fixed.

## Who does it

| Work | Who |
|---|---|
| Small edit or new file following an existing pattern; lookup of a few commands | Master |
| New component with its own tests | Agent, sonnet |
| Sweep over many files or long logs, only the answer needed | Agent, haiku |
| Unclear cause, or sonnet failed twice | Agent, opus |
| Any review | Fresh subagent, opus (reviewing-work) |

- Stories sharing a file go to one worker, in sequence.
- Every agent that writes gets a worktree.
- Follow-ups on the same story go to the same agent via SendMessage, with only the failing output.

## Prompt

Fill every line. Point to files; do not paste them.

```
Goal: <one sentence, issue>
Read: <paths, sections>
Edit only: <paths>
Done when: <observable behaviour>; `<check command>` passes
Stop and report if: the design is ambiguous or another file must change
Leave to master: the tracker, push, merge
Commit: "<issue>: <summary>"
Reply, max 6 lines: branch, commit, files changed, literal check result, open issues
```

A session is started with model `sonnet`, gets the coordinating session's ID for questions and reports, and pushes and opens its PR itself: its `Leave to master` is the tracker and merge, and its `Reply` is as in "Working together". Once its PR is ready and subscribed, it schedules no `send_later` check: the subscription delivers the comments.

Research agents drop `Edit only` and `Commit`, and reply with the answer plus its source (path:line or URL).

## On report

A session's PR: check CI, its review table comment and its Proof of testing comment for the last commit (reviewing-work, "Before calling a PR ready"), compare that table and the description with `Done when`, without reading the diff; if something is missing or unclear, send a fresh reviewer. Then step 5. Do not run its reviews again.

A subagent's work:

1. Compare `git status --short` and `git diff --stat` with `Edit only`; revert anything outside it.
2. Run the check command yourself, output trimmed with `tail`.
3. Code changes: run the reviewer passes that spec-driven-development requires, with `Done when` among the spec's criteria; add no others unless the user asks. Other work: one fresh opus reviewer gets `Done when` and the git range.
4. Merge worker branches into the story's branch one at a time, re-running the check after each.
5. Comment commit and result on the story. Statuses: see handling-tickets.

## To the user

One line, only what the user needs to know: result, what was not verified, any decision needed.

## After each round

If a rule here cost tokens or missed a problem, propose the edit to the user in one line.
