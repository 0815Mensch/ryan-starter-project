---
name: writing-code-well
description: Use before and while writing or changing code in this repo, so that it is right before a reviewer sees it.
---

# Writing code well

A review should confirm the work, not finish it. coding-guidelines says how the code looks, this skill says how to get there.

## Before writing

1. Say in one sentence what the change does. If you need "and", split it.
2. Read the code you will touch and one similar place in the repo. Use its patterns.
3. Look up every outside API you use in its source or docs. Never guess a name, a version or a behavior.
4. List what can go wrong: empty, missing, twice, wrong order, too large, interrupted. Handle what can really happen here, and leave the rest.
5. Pick the simplest design that meets the criteria. Prefer what .NET or the repo already has over your own code.

## While writing

- Before a large diff or other long output, check its size (`git diff --stat`, a line count) and read only what you need.
- Always write the failing test first, except for code no test can reach; see it fail, then make it pass. See it fail locally: never push a commit that fails on purpose, each red CI run mails the user.
- Keep logic apart from the UI and outside systems, so it can be tested without them.
- All code is C# and .NET, throwaway scripts too; git hooks, setup scripts and CI scripts may be shell.
- A design that is on main is approved: never leave it marked draft or not approved.
- Push only through the pre-push hook, which runs the full check with `origin/main` merged in ("The full check" below). `./install.sh` installs it; run it if `$(git rev-parse --git-path hooks)/pre-push` is missing. Never `--no-verify`: fix what it refuses.
- A pull request that adds a document (`.md`, also under `specs/`), docs-only ones too, links it in `docs/README.md` or `docs/wiki/`. Its check is the full check, as "The full check" says.
- Wait for a long job with `dotnet run tools/wait-job/WaitJob.cs -- <program> [arguments]`, started in the background, and read its short result when it ends. For a `--timeout` above 25 minutes give the background command a longer limit than that, at most 120 minutes.
- Fail loudly at the edge with a clear message. Never swallow an exception.
- In hot paths: no needless allocation, file access or waiting.
- Build only what a criterion asks for. An idea for later goes into the PR description (or the final message, when the user is talking to the session), not into the code.

## The full check

The full check is `sh .githooks/check`. It runs once per commit, and the pre-push hook is that run; the hook does not run it on files that already passed it with the same `origin/main`. This section is the only rule for it; other skills point here.

- Do not run the full check by hand before a push. Push with the output saved to a file, ending with the exit status, the commit and the `origin/main` SHA: `{ git push -u origin <branch>; echo "exit $? $(git rev-parse <branch>) main $(git rev-parse origin/main)"; } > <file> 2>&1`. Read only the failing lines if it fails.
- The Proof of testing quotes that push: its row is `sh .githooks/check` (pre-push, with `origin/main` merged in, its SHA from `git rev-parse origin/main` after the push), its result is `passed, push exit 0`, and the saved push output is in its logs (reviewing-work, comment-layouts).
- Only where the hook did not run it for that push (no pre-push hook, or it skipped the commit for lack of `global.json`): run it once yourself, with `tools/wait-job` where the repo has it, else with its output in a file. Quote that result instead.
- A push that says `already passed the check` ran nothing: do not run the check once more. That line counts as the passing result: the Proof of testing quotes it and, where its output is at hand, the run that passed. A run by hand counts for a later push only with `origin/main` merged in, everything committed and no untracked file; ignored files do not matter.
- A push that says `running only the docs tests` counts as the passing result too: all other files passed the whole check before. The Proof of testing names `sh .githooks/check-docs.sh` and quotes that line.
- `origin/main` moving on is no reason to merge it into your branch: the hook merges it in for the check. Merge it only on a conflict, when the change needs something new from it, after a lower PR in your stack is merged (spec-driven-development, "Implement slices"), or while CI is skipped (`[skip ci]`) and main has moved, before READY: then merge it in locally and run the check.
- A subagent does not push. The session that started it compares `git status --short` and `git diff --stat` with the subagent's `Edit only` (reverting anything outside it), then pushes the branch: that push is the run.
- Push before a code, final or combined review, and before a `fix` pass after one of them: the review starts after the push, and it finds the result in the saved push output or the Proof of testing comment for that commit. None found is an Important finding, not a reason to run the check.
- A commit with a passing result is not run again for the same commit and the same `origin/main`, not by a reviewer, not by the master. Exception: while CI is skipped and main has moved, the merge and check of the bullet above are done again before READY. A changed commit gets its own push.

## Accessibility

For everything the user sees:

- Follow WCAG 2.2 as far as it can apply, level AAA where possible: contrast, keyboard, visible focus, text size, names for screen readers, no flashing.
- Never say something with colour alone, or with red against green: add text, a sign, a shape or a position. It must work for colour-blind users.
- A project with a UI offers high contrast; every screen works in it and has an approved picture in it.

## Data

- Times are whole ticks. Never sum them, or money, in floating point.
- Store values so that reading them returns exactly what was written.
- Delete nothing of the user's unless they turned that on.

## Useful tests

A test is useful if it fails for a mistake someone could really make and that would hurt the user, such as wrong results or lost files.

- No tests of getters, constants, the framework, or text repeated from the code. No tests for the count or for coverage. Remove a test that proves nothing.
- Think through the edges: empty, first, last, exactly at a limit, twice, wrong order, interrupted halfway, broken or newer file, large values, rounding.
- Code that deletes files has near-miss tests: files that almost match must survive.
- Every fixed bug gets a regression test that fails without the fix. If it can only be seen by hand, say so in the PR instead of faking a test.
- Screens get visual regression tests where the UI framework can render headless: compared with an approved picture in the repo. A changed picture is shown in the PR and approved by the user.

## Test layers

A layer is due when the change touches what it covers. What a machine can check is never handed to a person. Edge cases of logic go into unit tests; a component test only proves the screen is wired to that logic, so one per action is usually enough.

| Layer | Due |
|---|---|
| Unit tests: edges and regressions | Every change to logic |
| Component: the real view (with its view model, if it has one) in a headless window, driven by keys and clicks, asserting what it shows | Every change to how a screen reacts or updates: input, binding, what is shown or hidden |
| Visual regression | Every screen added or changed |
| End to end: the finished program, used as a user would | Every change to what the user does with it |
| Precise manual steps (writing-pr-descriptions) | Only what no machine can check |

## Before asking for a code, security, final or combined review

Do all of this yourself and fix what you find:

- [ ] The full check passes for the commit under review, as "The full check" says.
- [ ] Every criterion proven once, by you, with the command or test that proves it, except those only the user can check: list them as waiting for the user.
- [ ] Whole diff read line by line as if someone else wrote it.
- [ ] Every line serves a criterion or a failure case from step 4. Delete the rest.
- [ ] Needless complexity removed: no `if` that a lookup table, enum, pattern match or early return would remove; nothing built twice that a helper should build once (URLs, paths, test data); no fixed set of texts without an enum, no magic number without a constant; no `if` in a test.
- [ ] Every added comment line, `///` too, read in the diff and deleted unless it passes coding-guidelines "Comments". In doubt, delete.
- [ ] Each test fails when the code it covers is broken.
- [ ] Failure cases from step 4 tried.
- [ ] No needless overhead (coding-guidelines); visible changes hold "Accessibility".
- [ ] Downloads and dependencies pinned, no secrets, CI permissions minimal.
- [ ] README and other docs still true.

## When a review finds something

- Fix the cause, and look for the same mistake elsewhere in the diff.
- The same kind of mistake in a second pull request: propose a build rule for it, or a line in coding-guidelines if no tool can check it.
- Keep the fix as small as the finding: no new behavior; for the exception see reviewing-work, "The loop".
- Two reviews in a row with Critical or Important findings mean the design may be wrong or the change too big. End with `BLOCKED` on it, for whoever coordinates, who decides.
