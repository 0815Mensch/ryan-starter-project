---
name: handling-pr-feedback
description: Use when responding to review comments or review threads on a pull request in this repo, or when watching a PR for feedback.
---

# Handling PR feedback

Each review thread that needs a change gets exactly one commit of its own, and the reply in that thread links it.

## Watching the PR

A session watches its PR (subscribed with `subscribe_pr_activity`) only while it works on it. It subscribes when it opens the PR or works on it again, and unsubscribes (`unsubscribe_pr_activity`) just before its READY line, then stays unsubscribed. Comments that come later are read at the coordinating session's daily check, or when the user says they commented; a comment that needs a change goes to a small fresh session, which follows this skill.

## Per thread

1. Make only the change this thread asks for.
2. Commit it alone. If an earlier commit already covers this thread, link that one instead.
3. Push before replying, so the link works.
4. Update the PR description after the push: see writing-pr-descriptions.
5. Reply in the thread, not as a new PR comment:

```bash
gh api repos/<owner>/<repo>/pulls/<number>/comments/<comment-id>/replies \
  -f body="<what changed, one sentence>: https://github.com/<owner>/<repo>/commit/<full-sha>"
```

A general PR comment has no thread. It also gets one commit, and the answer is a normal PR comment with the link.

## A red check

Never read a job log whole: it costs far more than the few lines that matter. Print only the failing lines, with a few lines around each:

```bash
gh api repos/<owner>/<repo>/actions/jobs/<job-id>/logs | sed 's/\x1b\[[0-9;]*m//g' |
  grep -n -B3 -A6 -E '##\[error\]|error [A-Z]+[0-9]+|Z failed |FAIL' | head -n 60
```

`<job-id>` is the number after `/job/` in the failed check's link.

## Other cases

| Thread | Do |
|---|---|
| Question only | Answer in the thread, no commit |
| Unclear or conflicts with the design | Ask one short question in the thread, no commit yet |
| Follow-up in an answered thread | New commit, new reply with its link |

Never amend, squash or force-push a commit that a reply links: the link would break. The user resolves threads.
