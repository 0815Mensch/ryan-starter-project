---
name: writing-pr-descriptions
description: Use when opening a pull request in this repo, updating its description after a push, a test by the user or a review, or writing test instructions for a human in a PR or an issue.
---

# Writing PR descriptions and test instructions

The reader is the user. They decide whether to merge and know the product, not the code. Short, plain, simple English. No review diary.

Title: the issue number or key first, if there is one.

## Template

```markdown
<What changes for the user and why, 1 to 3 sentences.>

- <only what a reviewer needs: notable decisions, what is left out, stacked on #n>

## How to test
<the block from "How to test" below, or this one line:>
Nothing to test by hand: <why>. To approve, look at <what: the criteria table in the comments, CI, the diff of which paths>.

## Proof
- <what was run or seen, by whom, on which system>: <log line, output or picture>
- Not tested: <what>

Review: <kind> clean.
Merge: <user | coordinating session may>, because <reason>.

<footer lines from your session's instructions, each once: GitHub tools may already add one>
```

Every pull request uses this template, design and docs ones too.

## Rules

- **Proof:** only what really happened. Nothing staged or made up, never "tested" for what was not. A test in CI is not seen by hand.
- **User confirms a step** (only the user's own test ticks a box): tick its box and add "confirmed by you" with the sha.
- **Proof of testing:** "Proof" in the description is its short summary; the full one is the comment (reviewing-work, "Before calling a PR ready").
- **New push:** renew the proof, or mark it `old, from <sha>`; a PR is not ready while its proof is old. A tick stays only with that note.
- **Merge:** "coordinating session may" only where coordinating-subagents, "Merging", allows it. Otherwise, or if unsure, "user".
- **Review:** one line with the result. The table stays in its comment.
- **Edit:** `gh api -X PATCH repos/<owner>/<repo>/pulls/<n> -F body=@<file>`

## How to test

The tester is someone who has never seen the PR. They must be able to do it without asking anything. Words for menus, keys, files and log lines come from the code or its source, never from memory; say which you could not check.

Before the steps: how to get the build (link and short sha, or the command), how to install and start it, what is needed, and how to tell it is the right build.

Steps, as few as the check needs:
- One action each, with the exact menu entry, key or value, then the result that can be seen. Never "check that it works".
- Where it is not obvious, say what a failure looks like. Say once what to send back then: the log and a screenshot.
- If the test changes a setting or a file, end with how to undo it.

The same block goes into the issue: see handling-tickets.

## Pictures

A screenshot for anything visible, a GIF only when movement or a sequence matters. To take or embed one, read [pictures.md](pictures.md).
