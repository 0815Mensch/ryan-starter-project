---
name: handling-tickets
description: Use when creating, splitting, describing, updating or moving an issue (epic or story) in this project's issue tracker.
---

# Handling tickets

The tracker is GitHub Issues unless `CLAUDE.md` names another one.

## Structure

- Epic = feature. Story = one pull request.
- What needs several PRs gets several stories: tell the coordinating session, which makes them.

## Statuses

The coordinating session moves the issues.

| Status | Move it there when |
|---|---|
| To Do | It is created |
| In Progress | Work starts |
| Human Review | The pull request is ready: its final or combined review is clean and its Proof of testing is posted |
| Human Test | The user tests it |
| Done | The user has approved. Never before |

GitHub Issues: a status is a label, created on first use; Done closes the issue.

## Descriptions

Every epic and story has acceptance criteria. Plain short English, no names of people.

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
<the block from writing-pr-descriptions>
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
- [ ] <checkable yes or no>
## Open questions   (only if something is undecided)
## Links
```

- The spec's criteria are binding. No spec yet: write "Draft until the spec is written".
- Tick a criterion only when the spec has it ticked.
- After the merge, switch links that point to the PR branch to main.
