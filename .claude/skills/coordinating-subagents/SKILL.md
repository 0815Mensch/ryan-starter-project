---
name: coordinating-subagents
description: Use when acting as the coordinating (master) session for this project, or asked to start as it - splitting tracker stories, dispatching subagents or sessions, writing their prompts, handling their reports, or updating the user.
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
- While CI is skipped (`[skip ci]`), before a PR is reported ready or listed for the user: merge current main into it locally and run the repo's check. After any merge in that repo, repeat it for every open ready PR. GitHub's "mergeable" only means no text conflict. `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)` does both for every open ready PR and prints one line per PR (number, head commit, check result, whether its review and proof comments name that commit), with the last lines of each failure. Give pull request numbers after `--` (`dotnet run CheckOpenPrs.cs -- 4 9`) to check only those; a number that is no open ready pull request, or an argument that is no number, exits with 1. With `--update` before the numbers it also merges main into those branches and pushes each one that passes, so no review or proof comment names their new head.
- Delete branches that are not needed anymore; GitHub can do it on merge.
- A session's name starts with its PR number, as soon as it has one.
- The coordinating session archives a session as soon as it is idle: its last turn ended with READY ("Messages and reports"). A session whose last turn ended with BLOCKED is not idle: it waits for an answer. DECIDED is idle once the coordinating session has recorded the decision. It does not wait for the PR to merge and does not ask first. An archived session gets no more work: later comments go to a fresh session ("Comments on open pull requests").

### Dispatching

- Work goes to sessions and subagents (small edits: see "Who does it"), at most 5 at a time, each with a model and effort ("Model and effort"). The coordinating session runs on the cheapest model that coordinates well.
- Work that ends in a PR goes to a session, which owns it including its review until its READY line, not to the coordinating session or its own subagents. Comments after that go to a small fresh session ("Comments on open pull requests").
- Work that does not depend on other work runs in parallel.

### Messages and reports

- A session sends no messages to the coordinating session: no `send_message`, no progress, no subagent reports, no acknowledgements. Its last turn ends with one line: `READY <PR URL>; <what matters, such as a split or a decision, if any>` (once per PR, again after a later change), `BLOCKED <what it needs>` (a question it cannot go on without counts here; the answer comes by `send_message`), or `DECIDED <what the user decided>`. Nothing follows that line.
- Sessions write only what matters: no progress, no list of what was tried. The Proof of testing and the review table stay as reviewing-work requires.
- A session subscribes to its PR (`subscribe_pr_activity`) when it opens it, takes it over, or works on it again. Right before its READY line, it unsubscribes (`unsubscribe_pr_activity`) and stays unsubscribed: it watches its PR only while it works on it.
- The coordinating session answers only when an answer is needed, and collects follow-ups into one message.
- The coordinating session checks on its sessions, not on their transcripts. How: `list_sessions` with `children` true, paged with `after_id` until `has_more` is false (it lists only sessions this session created). How a session's last turn ended: `list_events` with `kinds` `["result"]` and `limit` 100, which holds its line. `status_bucket` from `get_session` says working, blocked, review_ready, completed or failed. How often: before each dispatch, at the daily check, and, while any session runs, a `send_later` check about every 5 minutes while the user is working with the session and every 30 minutes otherwise, overnight too, so that an idle session is archived soon after it ends. A session whose `status_bucket` is `blocked` or `failed` gets an answer or a fresh session at once, and so does a session that is not running and whose last result holds no line.

### Comments on open pull requests

- The daily check: once a day, the coordinating session lists the open pull requests with `(cd tools/pr-status && dotnet run PrStatus.cs)` (it prints no comments; pull request numbers after `--` list only those, and a number that is no open pull request, or an argument that is no number, exits with 1), then reads the comments of each with `gh api --paginate`: `repos/<owner>/<repo>/pulls/<n>/comments` (comments on the diff), `repos/<owner>/<repo>/issues/<n>/comments` (the conversation) and `repos/<owner>/<repo>/pulls/<n>/reviews` (the review summaries). It also reads them when the user says they commented on one. The sessions' review table and Proof of testing comments are not feedback.
- Only comments by the owner, a member or a collaborator of the repository count; the coordinating session tells the user about any other comment and starts no session for it. A comment already answered in its thread, or already given to a session whose last line is not yet READY, is left to that session.
- A comment that needs a change goes to a small fresh session, not to the session whose last line was READY. A PR with a session still working on it goes to that session, not to a new one. The fresh session's start names the PR's branch as `source_revision` and `outcome_branch`, and the repo as `source_url`; its prompt uses the Prompt template, with the PR and the comment's link as the goal, the change asked for, and `Done when` as "each thread answered as handling-pr-feedback says; the full check passes at its push (writing-code-well, \"The full check\")". Its model and effort come from "Model and effort".
- That session subscribes to the PR while it works, and unsubscribes just before its READY line when the PR is ready again. Its one commit per thread and its reply in the thread follow handling-pr-feedback.
- A question-only comment goes to a small fresh session too, started with the same repo and branch as above (or to the session still working on the PR), which answers it in the thread with no commit (handling-pr-feedback). A comment that needs no reply at all is left as it is.

### Usage limits

- Stay below 95% of the 5-hour and weekly usage limits.
- Check with `list_events`, `kinds: ["rate_limit_event"]`, `limit` 60-100, on a running session (or this one), before a dispatch and on a report.
- As it gets close, run fewer sessions. From about 90%, start no new work and ask sessions by message to push and pause. Interrupt only as the last resort: an interrupted session waits for the user.
- Go on after the reset, woken by a scheduled task.

## Context and tokens

Cost is calls times context.

- Read a session's state and context size with `get_session`; use `list_events` only when `get_session` does not give what is needed.
- Load a skill from one repository only: that repository's copy, not every copy of it.
- Read large output in parts (`offset` and `limit`, or the lines needed by search), not whole.
- One session per story; the next story gets a fresh one.
- A session's context is compacted automatically when it fills: no session hands over to a fresh one.
- Combine independent commands in one call and trim output at the source (`--jq`, `tail`, `git diff --stat` before the diff).
- Never load whole session lists or transcripts when one field is needed.
- To change an artifact page, do not read all of it again: publish from its source kept as a file, with the version of your last publish as `base_version`, or read only the part (`read_artifact` with `offset` and `limit`) and use `edit_version`, then change the kept file too.
- Leave diffs to the reviewers: the coordinating session reads one only where "Merging" requires it, once per checked commit.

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
| Tracker updates and lookups, any number | Session, which makes them itself (handling-tickets) |
| Any review | Fresh subagent (reviewing-work) |

- Stories sharing a file go to one worker, in sequence.
- Every agent that writes gets a worktree.
- Follow-ups on the same story go to the same agent via SendMessage, with only the failing output.

## Model and effort

The coordinating session chooses both for every dispatch: session, agent or review. The first row that fits, by what the work touches:

| Work | Model, effort |
|---|---|
| Sweep over many files or long logs, only the answer needed | haiku, low |
| Security, unclear cause, or sonnet failed twice | opus, high |
| Parsers, hooks into another program (such as in a game) | opus, medium |
| Docs or skills only | haiku, low |
| Small code change: clear criteria, existing pattern (trial) | haiku, high |
| Anything else, ordinary code too | sonnet, high |

The small code change row is a trial. Its reviews are sonnet, medium. If haiku fails twice on the same work, it goes to sonnet, high. After a few dispatches, the coordinating session proposes the outcome to the user.

A session's brief carries the model and effort for its reviews. A session without them, or without a coordinating session, picks them from this table.

## Worker environments

- A cloud environment can block tools that a kind of work does not need (setup: [docs/wiki/setup.md](../../../docs/wiki/setup.md), "Worker environment"). Blocking is per kind of work, not all or nothing: several environments are fine, one for each set of tools.
- Start a worker in the environment that blocks the tools its work does not use. Work that uses a tool stays in an environment that has it.
- When a kind of work could drop another set of tools, the coordinating session tells the user which tools and proposes an environment for it. The user approves it; nothing is created or changed without that approval.
- The tools blocked in a worker environment are for workers only; the coordinating session keeps all of its tools. A worker in such an environment cannot schedule checks, so it follows its PR through its subscription and never asks for a `send_later` check.

## Prompt

Send the block as written: fill every `<>` except those in its last line, which the worker fills in; drop no line. The worker knows only this, so point to files instead of pasting them, but write out what no file holds.

```
Goal: <one sentence> (<story key>)
Read: <paths and sections; the spec, if there is one>; `.claude/skills/writing-code-well/SKILL.md` ("The full check") and `.claude/skills/reviewing-work/SKILL.md`
Edit only: <paths>
Done when: <yes/no criteria, written out in full>
Check: the full check passes at its push, as writing-code-well's "The full check" says (subagent: at the push by the session that started it; do not run it)
Commit: "<KEY>: <summary>"
Reviews: <model, effort>, for every review (reviewing-work)
PR: push it and open it yourself; subscribe to it (`subscribe_pr_activity`); assign it, and request the reviewer `<reviewer>` (the login the coordinating session names, or none) as reviewing-work says
Before READY: on the PR, for its head commit, once, after the clean review (for a change under the exact-text rule in reviewing-work, "Docs changes", only the Proof of testing comment): the **Review** comment (the review result, with its criteria table; a design document has no table) and the **Proof of testing** comment, which quotes its push (reviewing-work, comment-layouts.md). The PR rules require them, so post them without asking. Then unsubscribe from the PR.
Stop and end with `BLOCKED` if: the design is ambiguous, or a file outside "Edit only" must change
Leave to master: the tracker, merge
Write no text between tool calls.
Your last message is this one line alone, with no report before it: `READY <PR URL>; <what matters, if anything>`, `BLOCKED <what you need>` or `DECIDED <what the user decided>`
```

For a change of only text, `Done when` holds the exact new text and its place, so that it is worded once, before the work starts.

The session gets model, effort, repo and branch through `create_session`. It pushes and opens its PR itself. Right before its `READY` line it unsubscribes, and it schedules no `send_later` check: comments are read at the daily check ("Comments on open pull requests").

A subagent: drop `PR`, `Before READY` and the last line. Its `Leave to master` adds the push, which the session that started it makes (writing-code-well, "The full check"); it replies with branch, commit, files and open issues.

Research: drop `Edit only`, `Check`, `Commit`, `Reviews`, `PR`, `Before READY` and the last line; it replies with the answer and its source (path:line or URL).

## On report

A session's PR: archive the session at once, as it is idle ("Pull requests and branches"). Then check CI, its review table comment (not for an exact-text change, reviewing-work) and its Proof of testing comment for the last commit (reviewing-work, "Before calling a PR ready"), compare that table and the description with `Done when`, without reading the diff; if something is missing or unclear, send a fresh reviewer. Do not run its reviews again.

A subagent's work:

1. Compare `git status --short` and `git diff --stat` with `Edit only`; revert anything outside it.
2. Push its branch (the session that started it does this); the push is its full check (writing-code-well, "The full check"). Output to a file, read only the failing lines; do not take the worker's result.
3. One fresh reviewer (reviewing-work) gets `Done when`, the git range and the push output file.
4. Comment commit and result on the story. Statuses: see handling-tickets.

## To the user

One line, only what the user needs to know: result, what was not verified, any decision needed.

## After each round

If a rule here cost tokens or missed a problem, propose the edit to the user in one line.
