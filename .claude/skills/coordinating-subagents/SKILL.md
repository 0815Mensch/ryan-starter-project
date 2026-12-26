---
name: coordinating-subagents
description: Use when acting as the coordinating (master) session for this project, or asked to start as it - handing a full session over to a fresh one, splitting tracker stories, dispatching subagents or sessions, writing their prompts, handling their reports, or updating the user.
---

# Coordinating subagents

The master, the coordinating session, owns the plan, the issue tracker and the user. Its sessions open PRs without asking. It never merges them, except as "Merging" below allows. Every dispatch must earn its cost: even a trivial agent costs tens of thousands of tokens.

## Starting as the master session

1. Read the open tickets (see handling-tickets; key, summary, status), the open PRs of the project's repositories, and the running sessions (`list_sessions`, `mine`, `limit` 20).
2. Check the usage limits (see "Usage limits").
3. Tell the user in one line what is next.

## Working together

Never work around a refusal.

### Pull requests and branches

- A PR is stacked on another one only if it cannot build or make sense on main alone. Otherwise it goes straight onto main. Check this again whenever the stack changes, and move a PR that no longer needs the stack onto main.
- PRs are squash-merged, by the user unless "Merging" says otherwise. After a lower PR is merged: merge main into the next branch, retarget it, and check that it shows only its own files. Never force-push.
- While CI is skipped (`[skip ci]`), before a PR is reported ready or listed for the user: merge current main into it locally and run the repo's check. After any merge in that repo, repeat it for every open ready PR. GitHub's "mergeable" only means no text conflict. `dotnet run tools/check-open-prs/CheckOpenPrs.cs` does both for every open ready PR and prints only what fails.
- Delete branches that are not needed anymore; GitHub can do it on merge.
- A session's name starts with its PR number, as soon as it has one. Archive it after the PR is merged.

### Dispatching

- Work goes to sessions and subagents (small edits: see "Who does it"), at most 5 at a time, each with a model and effort ("Model and effort"). The coordinating session runs on the cheapest model that coordinates well.
- Work that ends in a PR goes to a session, which owns it including review and comments, not to the coordinating session or its own subagents.
- Work that does not depend on other work runs in parallel.

### Messages and reports

- A session sends the coordinating session one line, and only when it is ready (once per PR, again after a later change), blocked, the user decided something in it, or it handed over ("Handing over"). A question it cannot go on without counts as blocked; it goes to the coordinating session, not to the user. No messages about progress or subagents, no acknowledgements.
- The coordinating session answers only when an answer is needed, and collects follow-ups into one message.
- Check on a session with `get_session` (`status_bucket`), not its transcript: before a dispatch, and when its report is overdue.

### Usage limits

- Stay below 95% of the 5-hour and weekly usage limits.
- Check with `list_events`, `kinds: ["rate_limit_event"]`, `limit` 60-100, on a running session (or this one), before a dispatch and on a report.
- As it gets close, run fewer sessions. From about 90%, start no new work and ask sessions by message to push and pause. Interrupt only as the last resort: an interrupted session waits for the user.
- Go on after the reset, woken by a scheduled task.

## Context and tokens

Cost is calls times context.

- One session per story; the next story gets a fresh one.
- Over 150k tokens of context, a session, the coordinating one too, hands over to a fresh one by itself: "Handing over".
- Before giving a worker new work, the coordinating session reads `external_metadata.context_usage.used_tokens` with `get_session`; over 150k, it starts a fresh session instead.
- Combine independent commands in one call and trim output at the source (`--jq`, `tail`, `git diff --stat` before the diff).
- Never load whole session lists or transcripts when one field is needed.
- To change an artifact page, do not read all of it again: publish from its source kept as a file, with the version of your last publish as `base_version`, or read only the part (`read_artifact` with `offset` and `limit`) and use `edit_version`, then change the kept file too.
- Leave diffs to the reviewers: the coordinating session reads one only where "Merging" requires it, once per checked commit.

## Handing over

A session, never a subagent (`get_session` shows it its parent), checks its own size at each task boundary (a PR opened, a review or a comment handled and pushed), before the next step and with no subagent running: `get_session` without `session_id`, `external_metadata.context_usage.used_tokens`. The value is from the end of its last turn. When it reads 0, or the turn has run long, add up `input_tokens`, `cache_read_input_tokens` and `cache_creation_input_tokens` in `message.usage` of its newest own event instead (`list_events`, own ID, `kinds: ["assistant"]`, `limit` 10; skip events with a `parent_tool_use_id`). Over 150k, it hands over:

1. Commit and push. Name its scheduled tasks that are still needed in the prompt: they cannot move to another session.
2. `unsubscribe_pr_activity` for every PR it holds: a PR's events go to one session.
3. `create_session` with a title starting with the PR number, its own `model` and `effort` (`session_context.effort_level`; leave out if refused), the repo as `source_url`, the PR branch as `source_revision` and `outcome_branch`, and the prompt below. The repo is not inherited.
4. `get_session` on the new one: it must not be `failed`.
5. Send the coordinating session one line (without one, tell the user): `#<n> handed over to <new ID>`.
6. Delete its scheduled tasks and stop working on the PR: no commit, comment or subscription. If the new session fails later, only say so, to the same one.

The prompt, at most 15 lines, one per open point:

```
Take over <story key>, PR #<n> in <repo>, from a full session. Follow AGENTS.md.
Branch: <branch>. Other PRs, scheduled tasks to create again: <or none>. More repos (`add_repo`): <repos or none>
First: `subscribe_pr_activity`, then read CI and open comments: events may have been missed.
Open: <open points, with Done when and Edit only where still needed>
Reviews: <model, effort>
Report to: <coordinating session ID>, not your creator. One line, only when ready, blocked, handed over or the user decided something.
Leave to master: the tracker, merge. Over 150k tokens: coordinating-subagents, "Handing over"
```

**When it cannot create a session** (no such tool, refused, failed, or `get_session` shows `lineage.depth` at its `limit`): it sends the coordinating session the prompt above as its "blocked" message, unsubscribed, so that the successor can subscribe. Once the answer names that session, it does step 6. With no coordinating session, or when that one cannot either, it subscribes again, tells the user in one line and carries on.

The coordinating session hands over the same way, without a PR: the prompt is "Start as master session like the project says", the running sessions, the open PRs, the scheduled tasks to create again and what the user decided. It tells the user instead, with the new ID (to set as `MERGE_COORDINATOR_SESSION` where that is used), and sends each running session that ID.

## Lead developer

The user reviews only the spec files. The code is the coordinating session's responsibility, as lead developer.

- Before a PR goes to the user: an independent review of its current diff, fixes made after a review included, and a description, spec and docs that are up to date (nothing "not approved" or "stacked on" that is merged by now).
- When it or a subagent thinks code needs it: more reviews, also of code already on main. Real defects are fixed in a PR.
- New coding guidelines and rewrites are proposed to the user, not done without their OK.

## Merging

The user merges, except for two kinds of PR that the coordinating session, and only it, may merge: skills only and tests only. Read [merging.md](merging.md) before you merge any PR, decide its "Merge:" line, or change such a PR or ask for a change to it after it was reported ready, and after a wrong merge: it has the exact limits, the checks and the commands. In any doubt: do not merge, ask the user.

## Who does it

| Work | Who |
|---|---|
| Work that ends in a PR, a small edit too | Session |
| Small edit or new file following an existing pattern, without a PR; lookup of up to 3 commands or tracker calls | Master |
| Sweep over many files or long logs, only the answer needed | Agent, haiku |
| Unclear cause, or sonnet failed twice | Agent, opus |
| Running a check with long output | Agent `check-runner` (writing-code-well) |
| Tracker updates and lookups, more than 3 calls | Agent `ticket-keeper` (handling-tickets) |
| Any review | Fresh subagent (reviewing-work) |

- Stories sharing a file go to one worker, in sequence.
- Every agent that writes gets a worktree.
- Follow-ups on the same story go to the same agent via SendMessage, with only the failing output.

## Model and effort

The coordinating session chooses both for every dispatch: session, agent or review. The first row that fits, by what the work touches:

| Work | Model, effort |
|---|---|
| Sweep over many files or long logs, only the answer needed | haiku, low |
| Parsers, hooks into another program (such as in a game), security, unclear cause, or sonnet failed twice | opus, high |
| Docs or skills only | sonnet, low or medium |
| Anything else, ordinary code too | sonnet, high |

`check-runner` and `ticket-keeper` run on the model in their own file: pass none. A session's brief carries the model and effort for its reviews. A session without them, or without a coordinating session, picks them from this table.

## Prompt

Fill every line. Point to files; do not paste them.

```
Goal: <one sentence, story key>
Read: <paths, sections>
Edit only: <paths>
Done when: <observable behaviour>; `<check command>` passes
Stop and report if: the design is ambiguous or another file must change
Leave to master: the tracker, push, merge
Commit: "<KEY>: <summary>"
Reviews: <model, effort>
Over 150k tokens: hand over (coordinating-subagents, "Handing over"; sessions only)
Reply, max 6 lines: branch, commit, files changed, literal check result, open issues
```

A session is started with the chosen model and effort, gets the coordinating session's ID for questions and reports, and pushes and opens its PR itself: its `Leave to master` is the tracker and merge, and its `Reply` is "one line to the coordinating session, only when ready, blocked, handed over or the user decided something, nothing else". Once its PR is ready and subscribed, it schedules no `send_later` check: the subscription delivers the comments.

Research agents drop `Edit only`, `Commit` and `Reviews`, and reply with the answer plus its source (path:line or URL).

## On report

A session's PR: check CI, its review table comment and its Proof of testing comment for the last commit (reviewing-work, "Before calling a PR ready"), compare that table and the description with `Done when`, without reading the diff; if something is missing or unclear, send a fresh reviewer. Then step 4 of the list below. Do not run its reviews again.

A subagent's work:

1. Compare `git status --short` and `git diff --stat` with `Edit only`; revert anything outside it.
2. Run the check again (long output: through `check-runner`); do not take the worker's result.
3. One fresh reviewer (reviewing-work) gets `Done when` and the git range.
4. Comment commit and result on the story. Statuses: see handling-tickets.

## To the user

One line, only what the user needs to know: result, what was not verified, any decision needed.

## After each round

If a rule here cost tokens or missed a problem, propose the edit to the user in one line.
