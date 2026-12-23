---
name: handling-pr-feedback
description: Use when responding to review comments or review threads on a pull request in this repo, or when watching a PR for feedback.
---

# Handling PR feedback

Each review thread that needs a change gets exactly one commit of its own, and the reply in that thread links it.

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

## Other cases

| Thread | Do |
|---|---|
| Question only | Answer in the thread, no commit |
| Unclear or conflicts with the design | Ask one short question in the thread, no commit yet |
| Follow-up in an answered thread | New commit, new reply with its link |

Never amend, squash or force-push a commit that a reply links: the link would break. The user resolves threads.
