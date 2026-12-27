---
name: writing-pr-descriptions
description: Use when opening a pull request in this repo, updating its description after a push, a test by the user or a review, or writing test instructions for a human in a PR or an issue.
---

# Writing PR descriptions and test instructions

The reader is the user. They decide whether to merge and know the product, not the code. Short, plain, simple English. No review diary.

Title: the ticket's key or number first (`ABC-13 Add an export button`). If there is none, end the turn with `BLOCKED` so that the coordinating session supplies one.

## Template

```markdown
<What changes for the user and why, 1 to 3 sentences.>

- <only what a reviewer needs: notable decisions, stacked on #n>

## Included / Not included (where it comes)
- Included: <what this PR does>
- Not included: <what a reader might expect> (comes in <#n or ticket>, or "not planned")

## How to test
<the block from how-to-test.md, or this one line:>
Nothing to test by hand: <why>. To approve, look at <what: the criteria table in the comments, CI, the diff of which paths>.

## Proof
- <what was run or seen, by whom, on which system>: <log line, output or picture>
- Not tested: <what>

Review: <kind> clean.
Merge: <user | coordinating session may>, because <reason>.

<footer lines from your session's instructions, each once: GitHub tools may already add one>
```

Every pull request uses this template, design and docs ones too.

**Included / Not included** is in every description, updated after each push. Name what comes later and where. If nothing is left out, write "Not included: nothing".

## Rules

- **Download link**, if CI uploads a build: the newest green run of the PR's last commit. Update it after each push.
  `gh api "repos/<owner>/<repo>/actions/runs?head_sha=<sha>&status=success" --jq '.workflow_runs[].id'`
  `gh api repos/<owner>/<repo>/actions/runs/<run id>/artifacts --jq '.artifacts[]|"\(.name) \(.id)"'`
- **Proof:** only what really happened. Nothing staged or made up, never "tested" for what was not. A test in CI is not seen by hand.
- **User confirms a step** (only the user's own test ticks a box): tick its box and add "confirmed by you" with the sha.
- **Proof of testing:** "Proof" in the description is its short summary; the full one is the comment (reviewing-work, "Before calling a PR ready").
- **New push:** renew the proof, or mark it `old, from <sha>`; a PR is not ready while its proof is old. A tick stays only with that note.
- **Merge:** "coordinating session may" only where [merging.md](../coordinating-subagents/merging.md) allows it. Otherwise, or if unsure, "user".
- **Review:** one line with the result. The table stays in its comment.
- **Edit:** `gh api -X PATCH repos/<owner>/<repo>/pulls/<n> -F body=@<file>`

## How to test

If a person has something to test by hand, read [how-to-test.md](how-to-test.md) before writing or updating this block, also when only its download link has expired: download, install, settings, steps, and an example of a whole description. Otherwise use the one line in the template.

## Pictures

Anything visible needs a picture: for screenshot or GIF, and how to take and embed one, read [pictures.md](pictures.md).
