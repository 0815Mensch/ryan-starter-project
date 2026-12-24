# How to test

Part of writing-pr-descriptions: the block with test steps for a person, for a PR or a ticket.

The tester is the user or a second tester who has never seen the PR, on their own machine. They must be able to do it without asking anything. Words for menus, keys, files and log lines come from the code or its source, never from memory; say which you could not check.

## Before the steps

- **Get the build:** the download link and the short sha, or the command. If the repository is private, say that the tester signs in to GitHub. Artifacts expire (the artifact's `expires_at`); then link a newer run.
- **Install and start:** every step, also removing an older version first.
- **Needed:** other programs with their minimum versions, settings that must be off, hardware.
- **Settings and start:** the menu path word for word, and where to begin.
- **Right build:** the version or log line that shows it. If there is no such sign, say what to compare instead.

## Steps

As few as the check needs:

- One action each, with the exact menu entry, key or value, then the result that can be seen. Never "check that it works".
- Where it is not obvious, say what a failure looks like. Say once what to send back then: the log and a screenshot.
- If the test changes a setting or a file, end with how to undo it.

**Ticket:** the same block goes into it: see handling-tickets.

## Example

```markdown
The new **Dark mode** option darkens the window, so it is easier on the eyes at night. It is off by default.

## Included / Not included (where it comes)
- Included: the option in Settings, off by default.
- Not included: following the system's setting (comes in ABC-14).

## How to test
[Download](https://github.com/<owner>/<repo>/actions/runs/<run id>/artifacts/<artifact id>) (bf5065b), GitHub sign-in needed, expires after 90 days.
Install: unpack the whole zip, start `App.exe`. Start: the main window. Right build: Help, About reads `0.1.0+bf5065b`.
If a step fails, send the log and a screenshot.
- [ ] 1. Settings, set **Dark mode** to On: the window turns dark at once.
- [ ] 2. Close and start the app: it opens dark. Failure: it opens light.

Undo: set **Dark mode** to Off.

## Proof
- Claude, CI on Linux: build and tests green. Not tested: anything on Windows.

Review: combined clean.
Merge: user, because it changes product code.
```
