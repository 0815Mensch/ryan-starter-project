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
- Only while CI is skipped (`[skip ci]`): before a PR is reported ready or listed for the user, and again after any merge in that repo, merge current main into it locally and run the repo's check.
  - GitHub's "mergeable" only means no text conflict.
  - Run `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)`, which merges main into each open ready PR and checks it, and prints per PR its number, head commit, check result and whether its review and proof comments name that commit, with the last lines of each failure.
  - `-- <numbers>` (after the options) checks only those; a number that is no open ready PR, or an argument that is no number, exits with 1.
  - `--update` also merges main, placed before the numbers, and pushes each passing one, so its review and proof comments then name the old head.
- Delete branches that are not needed anymore; GitHub can do it on merge.
- The coordinating session archives a session as soon as it is idle: its last turn ended with READY ("Messages and reports").
  - A session whose last turn ended with BLOCKED is not idle: it waits for an answer.
  - DECIDED is idle once the coordinating session has recorded the decision.
  - It does not wait for the PR to merge and does not ask first.
  - An archived session gets no more work: later comments go to a fresh session ("Comments on open pull requests").
- Once all of a ticket's PRs are merged, move it to Second Human Test and assign the second tester (handling-tickets).

### Dispatching

- Work goes to sessions and subagents (small edits: see "Who does it"), at most 5 at a time, each with a model and effort ("Model and effort"). The coordinating session runs on the cheapest model that coordinates well.
- Work that ends in a PR goes to a session, which owns it including its review until its READY line, not to the coordinating session or its own subagents.
- Work that does not edit the same section or lines as other work runs in parallel; see the conflict rules below the table.

### Messages and reports

- A session sends the coordinating session no messages (AGENTS.md, "Dispatched sessions"): its last turn ends with one line, as "Prompt" below says.
- The coordinating session answers only when an answer is needed, and collects follow-ups into one message.
- The coordinating session checks on its sessions, not on their transcripts.
  - Routine check, first: one line per open PR, `gh api 'repos/{owner}/{repo}/pulls?state=open' --jq '.[] | "#\(.number) \(.head.sha[0:7]) \(.updated_at)"'`. Read `get_session` only for a PR that has not moved since the last check, is missing from the list, or is overdue.
  - How: `list_sessions` with `children` true, paged with `after_id` until `has_more` is false (it lists only sessions this session created).
  - How a session's last turn ended: `list_events` with `kinds` `["result"]` and `limit` 100, which holds its line.
  - `status_bucket` from `get_session` says working, blocked, review_ready, completed or failed.
  - How often: before each dispatch, at the daily check, and, while any session runs, a `send_later` check about every 5 minutes while the user is working with the session and every 30 minutes otherwise, overnight too, so that an idle session is archived soon after it ends.
  - A session whose `status_bucket` is `blocked` or `failed` gets an answer or a fresh session at once, and so does a session that is not running and whose last result holds no line.
  - `BLOCKED approve spec <link>` gets no answer of the coordinating session's own: pass the link to the user, and send only their answer back by `send_message`.

### Comments on open pull requests

Read [daily-check.md](daily-check.md) once a day, for the comments on open pull requests.

### Usage limits

- Stay below 95% of the 5-hour and weekly usage limits.
- Check with `list_events`, `kinds: ["rate_limit_event"]`, `limit` 60-100, on a running session (or this one), before a dispatch and on a report.
- As it gets close, run fewer sessions. From about 90%, start no new work and ask sessions by message to push and pause. Interrupt only as the last resort: an interrupted session waits for the user.
- Go on after the reset, woken by a scheduled task.

## Context and tokens

Cost is calls times context.

- Routine checks start from the one-line-per-PR `gh` read ("Messages and reports"); read a session's state and context size with `get_session` only when that read does not settle it, and use `list_events` only when `get_session` does not give what is needed.
- Load a skill from one repository only, not every copy of it.
- One session per story; the next story gets a fresh one.
- A session's context is compacted automatically when it fills: no session hands over to a fresh one.
- Never load whole session lists or transcripts when one field is needed.
- To change a large page or file already read, do not read it whole again: get its current version, then edit by unique text. For a file, read only the part needed. For an artifact page, publish from its source kept as a file, with the version of your last publish as `base_version`, or read only the part (`read_artifact` with `offset` and `limit`) and use `edit_version`, then change the kept file too.
- Leave diffs to the reviewers: the coordinating session reads one only where "Merging" requires it, once per checked commit.

## Lead developer

The user reviews only the spec files. The code is the coordinating session's responsibility, as lead developer.

- Before a PR goes to the user: an independent review of its current diff, fixes made after a review included, and a description, spec and docs that are up to date (nothing "not approved" or "stacked on" that is merged by now).
- When it or a subagent thinks code needs it: more reviews, also of code already on main. Real defects are fixed in a PR.
- New coding guidelines and rewrites are proposed to the user, not done without their OK.

## Merging

The user merges, except for two kinds of PR that the coordinating session, and only it, may merge: skills only and tests only.

- Read [merging.md](merging.md) before you merge any PR, decide its "Merge:" line, or change such a PR or ask for a change to it after it was reported ready, and after a wrong merge: it has the exact limits, the checks and the commands.
- In any doubt: do not merge, ask the user.

## Who does it

| Work | Who |
|---|---|
| Work that ends in a PR, a small edit too | Session |
| Small edit or new file following an existing pattern, without a PR; lookup of up to 3 commands | Master |
| Sweep over many files or long logs, only the answer needed | Agent, haiku |
| Unclear cause, or sonnet failed twice | Agent, opus |
| Tracker updates and lookups, any number | Master itself (handling-tickets) |
| Any review | Fresh subagent (reviewing-work) |

- One session per story.
- Stories known to edit the same section or lines run one after another.
- All other stories run side by side, also those that share a file in different places.
- A branch that still conflicts gets main merged into it.
- Every agent that writes gets a worktree.
- Follow-ups on the same story go to the same agent via SendMessage, with only the failing output.

## Model and effort

The coordinating session chooses both for every dispatch: session, agent or review. The first row that fits, by what the work touches:

| Work | Model, effort |
|---|---|
| Sweep over many files or long logs, only the answer needed | haiku, low |
| Security, unclear cause, or sonnet failed twice | opus, high |
| Parsers, hooks into another program (such as in a game) | opus, medium |
| Skill or rule text rewritten, cut or restructured | sonnet, medium |
| Docs, or skill edits whose wording is given | haiku, low |
| Small code change: clear criteria, existing pattern (trial) | haiku, high |
| Anything else, ordinary code too | sonnet, high |

The small code change row is a trial. Its reviews are sonnet, medium. If haiku fails twice on the same work, it goes to sonnet, high. After a few dispatches, the coordinating session proposes the outcome to the user.

A session's brief carries the model and effort for its reviews. A session without them, or without a coordinating session, picks them from this table.

## Worker environments

Read [worker-environments.md](worker-environments.md) when a new worker environment is proposed.

## Prompt

Send the block as written: fill every `<>` except those in its last line, which the worker fills in; drop no line. The worker knows only this, so point to files instead of pasting them, but write out what no file holds.

```
Goal: <one sentence> (<story key>)
Read: <paths and sections; the spec, if there is one>; of `.claude/skills/writing-code-well/SKILL.md` only "The full check" (the whole file before you write code); `.claude/skills/reviewing-work/SKILL.md` before your first review or commit, whichever comes first
Edit only: <paths>
Done when: <yes/no criteria, written out in full>
Check: the full check passes at its push, as writing-code-well's "The full check" says; never run it or a whole test project by hand, only the test classes you touch (subagent: the session that started it pushes)
Commit: "<KEY>: <summary>"
Reviews: <model, effort>, for every review (reviewing-work)
PR: push it and open it yourself; subscribe to it (`subscribe_pr_activity`); assign it, and request the reviewer `<reviewer>` (the login the coordinating session names, or none) as reviewing-work says
Before READY: on the PR, for its head commit, once, after the clean review (for a change under the exact-text rule in reviewing-work, "Docs changes", only the Proof of testing comment): the **Review** comment (the review result, with its criteria table; a design document has no table) and the **Proof of testing** comment, which quotes its push (reviewing-work, comment-layouts.md). The PR rules require them, so post them without asking. Then unsubscribe from the PR.
Stop and end with `BLOCKED` if: the design is ambiguous, or a file outside "Edit only" must change
Leave to master: the tracker, merge
Write no text between tool calls, except brainstorming's questions and design (brainstorming, "Agree").
Your last message is this one line alone, with no report before it: `READY <PR URL>; <what matters, if anything>`, `BLOCKED <what you need>` or `DECIDED <what the user decided>`
```

For a change of only text, `Done when` holds the exact new text and its place, so that it is worded once, before the work starts.

For a slice worker, name its task under `Read` (writing-plans, "After the plan").

For a spec the user has approved, write `approved <link to the approval, see "On report">` after it under `Read`.

The session gets model, effort, repo and branch through `create_session`. It schedules no `send_later` check: later comments are read at the daily check.

A subagent: drop `PR`, `Before READY` and the last line. Its `Leave to master` adds the push, which the session that started it makes (writing-code-well, "The full check"); it replies with branch, commit, files and open issues.

Research: drop `Edit only`, `Check`, `Commit`, `Reviews`, `PR`, `Before READY` and the last line; it replies with the answer and its source (path:line or URL).

## On report

A session's PR: archive the session at once, as it is idle ("Pull requests and branches").

- Before it is listed for the user: list its changed file names, no diff (`gh api 'repos/{owner}/{repo}/pulls/<n>/files?per_page=100' --jq '.[].filename'`), and compare them with `Edit only`. A file outside it, or a changed `specs/*/spec.md` with no approval recorded that spec-driven-development, "The user's approval", does not exempt: the PR is not listed; the user decides.
- Then check CI, its review table comments (not for an exact-text change, reviewing-work) and its Proof of testing comment for the last commit (reviewing-work, "Before calling a PR ready"), compare the table the review comments add up to and the description with `Done when`, without reading the diff;
- if something is missing or unclear, send a fresh reviewer.
- A PR with a clean review and little chance of being rewritten is listed for the user while CI still runs; its entry says to merge once CI is green.
- Do not run its reviews again.
- The user's approval of a spec is recorded in one place: a comment on its story with the user's answer and the spec's link. The brief names it (Prompt, `Read`); reviewers get it as `Approval:` (reviewing-work).

A subagent's work:

1. Compare `git status --short` and `git diff --stat` with `Edit only`; revert anything outside it.
2. Push its branch (the session that started it does this); the push is its full check (writing-code-well, "The full check"). Output to a file, read only the failing lines; do not take the worker's result.
3. At the same time, one fresh reviewer (reviewing-work) gets `Done when`, the git range and the push output file.
4. Comment commit and result on the story. Statuses: see handling-tickets.

## To the user

Very short, only what they must know or do: result, what was not verified, any decision needed.

- Link every PR, session, page and ticket.
- Push back when something speaks against a request; invent no objections.
- List only steps they can take now (a merge waiting for CI, "On report", counts), each with how they test it, commands one at a time, never "do what the PR says".
- A list of PRs states each PR's open Minor findings.

## After each round

If a rule here cost tokens or missed a problem, propose the edit to the user in one line.

- A speed-up cuts what is done twice, not safeguards: a cut that gives one up is put to the user. A proposed speed-up names the times before and after.
- Skills are not tuned to make one model behave.
