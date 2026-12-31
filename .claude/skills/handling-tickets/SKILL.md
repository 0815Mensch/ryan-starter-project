---
name: handling-tickets
description: Use when creating, splitting, describing, updating or moving an issue (epic or story) in this project's issue tracker.
---

# Handling tickets

The tracker is GitHub Issues unless `AGENTS.md` names another one.

## Structure

- Epic = feature. Label = the repo of the ticket, on epics too.
- Every story has an epic as its parent. A story without one is a very rare exception, such as a testing-order ticket.
- One slice is one PR is one story, as small as makes sense on its own: often about 10 changed lines, as a guide under about 100, tests not counted. Not a cap: an unsplittable change may be larger, and its PR says why. Never squeeze code, move lines or split unnaturally to get under it.
- A story that turns out larger is split before the work goes on, unless it cannot be split sensibly.
- What needs several PRs is an epic with several small stories: say so in the last line, and the coordinating session makes the tickets.
- Every pull request has a story, also a skill, docs or CI one; one without gets one.
- The ticket exists before work or a pull request starts, and its key is in the PR title.
- If the project has a testing-order ticket, update it when a ticket becomes testable.
- An epic is one feature, never a collection of unrelated work.
- A replaced or split ticket stays, keeps its status and links its successors. Nothing is dropped.

## Links

- Every story links each of its pull requests with the full URL, `https://github.com/<owner>/<repo>/pull/<n>`, and says how to test it, also when there is nothing to test by hand, so that the second tester can review it. Without a pull request yet, it says so.
- Open every link you write, and check the links of a ticket again when a branch is deleted.

## Statuses

The coordinating session moves the tickets.

| Status | Move it there when |
|---|---|
| Preparation | It is created |
| In Progress | Work starts |
| Human Review | The pull request is ready: its final, combined or docs review is clean and its Proof of testing is posted (for an exact-text change, only the Proof of testing, reviewing-work) |
| Human Test | The user tests it |
| Second Human Test | The pull request is merged; a second tester tests it |
| Done | The second tester has approved. Never before |

GitHub Issues: a status is a label, created on first use; Done closes the issue, so a PR must not close it (no closing keywords).

## Descriptions

Every epic and story has a description with acceptance criteria. Plain short English, no names of people.

Story:

```markdown
## Story
As a <who>, I want <what>, so that <why>.
## In scope
- <bullet>
## Out of scope
- <bullet>
## Acceptance criteria
- [ ] <a result that can be checked yes or no: what, not how>
## How to test
<see below>
## Links
<pull request, spec>
```

Epic:

```markdown
## Goal
## Why
## In scope
## Out of scope
## Done when
- [ ] <checkable yes or no; "all stories are done" is one line, not the only one>
## Open questions   (only if something is undecided)
## Links
<spec, design>
```

- The spec's criteria are binding. No spec yet: write "Draft until the spec is written".
- Tick a criterion only when the spec has it ticked.

## Writing to the tracker

- In a cloud session, where `JIRA_SITE_URL` is set and the project's tracker is Jira, search, read, create, edit, move, comment and assign with the script, several commands in one shell call.
  - It prints about one line per ticket, `read` the whole ticket, and its commands do not count as tracker calls.
  - Never use it on a PC: its login would sit in an environment variable that every program there can read.
  - On a PC, use the tracker's own tools:

  ```
  dotnet run tools/jira/Jira.cs -- search 'project = ABC AND status = "Human Review"'
  dotnet run tools/jira/Jira.cs -- read ABC-12
  dotnet run tools/jira/Jira.cs -- create ABC Story ticket.md --parent ABC-1 --label my-repo --assignee "Lena Stove"
  dotnet run tools/jira/Jira.cs -- edit ABC-12 ticket.md
  dotnet run tools/jira/Jira.cs -- move ABC-12 "In Progress"
  dotnet run tools/jira/Jira.cs -- comment ABC-12 comment.txt
  dotnet run tools/jira/Jira.cs -- assign ABC-12 "Lena Stove"
  ```

  `create` makes a Story, Bug or Epic.

  - The file of `create` and `edit` is UTF-8: a first line `Summary: <title>`, then the description.
  - `create` needs both, `edit` changes what the file holds.
  - In a description, `#` to `######` head a section, `- ` is a bullet, `1. ` a number, `- [ ] ` a checkbox; indent a line under a bullet or number to put it inside.
  - Code goes in backticks or fences, a named link is `[text](address)`, and every other line is its own paragraph.
  - `edit` replaces the whole description.
  - To change a part, copy what `read` prints under `Description:`, indent included, and change that.
  - Formatting other than code and links is lost.
  - If `edit` refuses, change the ticket with the tracker's own tools or ask the user.
  - The comment file is plain text in UTF-8, each line a paragraph.
  - If `create` or `comment` got no answer, search or read before you send it again.
  - Everything else goes through the tracker's own tools.
- Make every tracker call yourself, however many: through the script or the tracker's own tools above. For a new ticket, give the parent, label and assignee in the same call.
- Jira, with the tracker's own tools: send descriptions as HTML (`contentFormat: html`): a markdown `- [ ]` is stored as plain text. Checkboxes:
  `<ul data-type="task-list"><li data-type="task-item"><input type="checkbox"> criterion</li></ul>`
  A ticked one has `<input type="checkbox" checked>`.
- After the merge, switch spec links that point to the PR branch to main.

## How to test

When the ticket reaches Human Review, put the PR link and the PR's "How to test" block (see writing-pr-descriptions) into its description under "How to test" (with the script: `read`, add it to the printed description, `edit`).

- Keep what is there; do not reword an existing block, only update it when the build changes.
- If CI uploads a build, after the merge link the newest run on main that has one:

  ```
  gh api "repos/<owner>/<repo>/actions/artifacts?name=<artifact name>&per_page=100" --jq '[.artifacts[]|select(.workflow_run.head_branch=="main" and (.expired|not))]|sort_by(.created_at)|last|.workflow_run.id'
  ```

  No build left, because it expired: ask the user to start the CI workflow on main by hand, if it has a manual trigger; otherwise give the command that builds it.
