---
name: writing-pr-descriptions
description: Use when opening a pull request in this repo, updating its description after a push, a test by the user or a review, writing a commit message, or writing test instructions for a human in a PR or an issue.
---

# Writing PR descriptions, commit messages and test instructions

The reader is a person on the product side, who decides whether to merge and knows the product, not the code. Plain, short English. No review diary, no proof log, no tool output.

## Title

The ticket's key, a colon, then one plain sentence saying what is different now, starting with a capital letter: `ABC-13: The export button saves a CSV file`.

- The squash merge makes it the commit subject, so update it when the PR's content changes, not only the description.
- If there is no key, end the turn with `BLOCKED` so that the coordinating session supplies one.

## Template

```markdown
<What changes for the user, and why. 1 to 3 plain sentences.>

## How to test
<the block from how-to-test.md, or this one line:>
Nothing to test by hand: <why>.

## Not included
- <what a reader might expect> (comes in <#n or ticket>, or "not planned")

Review: <kind> clean.
Merge: <user | coordinating session may>, because <reason>.

<footer lines from your session's instructions, each once: GitHub tools may already add one>
```

Drop "Not included" when nothing is left out. "How to test" always stays: when nothing is tested by hand, it holds the "Nothing to test by hand" line. Every PR uses this template, design and docs ones too.

## Squash merge

The repo squash-merges with "PR title and description", so the title and description become history that people read later: keep the first paragraph to what changed and why, and the `Review:`, `Merge:` and footer lines as the template says.
The description's rest stays short, with nothing added beyond the template.

## Commit messages

- Subject: the same as the PR title (Title, above).
- Body: only when the why is not obvious from the subject, in plain words.
- Session attribution trailers stay as the session instructions say.

## Rules

- **Download link**, if CI uploads a build: the newest green run of the PR's last commit. Update it after each push.
  `gh api "repos/<owner>/<repo>/actions/runs?head_sha=<sha>&status=success" --jq '.workflow_runs[].id'`
  `gh api repos/<owner>/<repo>/actions/runs/<run id>/artifacts --jq '.artifacts[]|"\(.name) \(.id)"'`
- **Proof:** the description has no proof section. The proof is the "Proof of testing" comment (reviewing-work), with only what really happened: never "tested" for what was not, and a test in CI is not seen by hand.
- **User confirms a step** (only the user's own test ticks a box): tick its box and add "confirmed by you" with the sha.
- **New push:** renew the "Proof of testing" comment, as reviewing-work says, and change the description only where what it says changed. A PR is not ready while its proof is old. A ticked step keeps its sha; after a new push it is marked `old, from <sha>` until the user confirms it again.
- **Merge:**
  - "coordinating session may" only for a PR that changes only files in `.claude/skills`, or only files in test projects (no product code, project or build files, workflows, specs, designs or settings);
    - deletes or weakens no test;
    - adds or changes no approved picture;
    - changes no merge rule, none of the user's rules and no skill sentence on what a session may do, must do, must ask, must report or when it stops;
    - and is not marked `[skip ci]` (the coordinating session checks CI before it merges, merging.md).
  - Otherwise, or if unsure, "user".
  - Once reported ready, such a PR is frozen apart from merging main and retargeting: later changes go into a new one, and if it gets any other commit, also for a review thread, the line becomes "user".
- **Review:** one line with the result. The table stays in its comment.
- **Edit:** `gh api -X PATCH repos/<owner>/<repo>/pulls/<n> -F body=@<file>`, and `-f title=<title>` for the title. Only `-F` reads the file; with `-f`, `body=@<file>` sends the text "@<file>" as it stands, so the description becomes a file path.

## How to test

If a person has something to test by hand, read [how-to-test.md](how-to-test.md) before writing or updating this block, also when only its download link has expired: download, install, settings, steps, and an example of a whole description. Otherwise use the one line in the template.

## Pictures

Anything visible needs a picture, in the "Proof of testing" comment, not in the description: for screenshot or GIF, and how to take and embed one, read [pictures.md](pictures.md).
