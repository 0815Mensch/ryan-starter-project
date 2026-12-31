---
name: writing-code-well
description: Use before and while writing or changing code in this repo, so that it is right before a reviewer sees it.
---

# Writing code well

A review should confirm the work, not finish it. coding-guidelines says how the code looks, this skill how to get there.

## Before writing

1. Say in one sentence what the change does. If you need "and", split it.
2. Read the code you will touch and one similar place in the repo. Use its patterns.
3. Look up every outside API you use in its source or docs. Never guess a name, a version or a behavior.
4. List what can go wrong: empty, missing, twice, wrong order, too large, interrupted. Handle what can really happen here, and leave the rest.
5. Pick the simplest design that meets the criteria. Prefer what .NET or the repo already has over your own code.

## While writing

- Before reading a large diff or other long output, check its size (`git diff --stat`, a line count) and read only what you need.
- Write the failing test first, except for code no test can reach, and see it fail locally before making it pass: never push a commit that fails on purpose, each red CI run mails the user.
- Keep logic apart from the UI and outside systems, so it can be tested without them.
- All code is C# and .NET, throwaway scripts too. Exceptions: Python in tools/local-bridge; git hooks, setup scripts and CI scripts may be shell.
- A design on main is approved: never leave it marked draft or not approved.
- Push only through the pre-push hook ("The full check"); run `./install.sh` if `$(git rev-parse --git-path hooks)/pre-push` is missing. Never `--no-verify`: fix what it refuses.
- A pull request that adds a document (`.md`, also under `specs/`) links it in `docs/README.md` or `docs/wiki/`.
- Wait for a long job with `dotnet run tools/wait-job/WaitJob.cs -- <program> [arguments]`, started in the background, and read its short result when it ends. A `--timeout` above 25 minutes needs a longer background limit than that, at most 120 minutes.
- Fail loudly at the edge with a clear message. Never swallow an exception.
- In hot paths: no needless allocation, file access or waiting.
- Build only what a criterion asks for. An idea for later goes into the PR description (or the final message, when the user is talking to the session), not into the code.

## The full check

`sh .githooks/check`, run once per commit by the pre-push hook. This section is its only rule; other skills point here.

- Never run it, or a whole test project, by hand before a push, review fixes included: the push runs both, or leaves the slow tests to CI (next line). Until then run only the test classes the change touches: `dotnet test --project <test project> --filter-class '*<Class>'`.
- In `0815Mensch/ryan-starter-project` only, the push of a branch other than `main`, not from Windows, leaves the slow tests to CI and names those it would have run (`Left to CI: ...`; [the check](../../../.githooks/check) lists them). Every other repository, also with a copy of these skills, runs the whole check at its push, and these three lines do not apply there:
  - For the tests left to CI, CI green on the head commit is the proof. Call the PR ready without waiting for it, and do not run them by hand first.
  - Only when the head commit gets no CI run, as with `[skip ci]`: run `sh .githooks/check` by hand, with main merged in, before READY.
  - Nothing is merged before CI is green on its head commit, `[skip ci]` included (coordinating-subagents, merging.md).
- Push with the output saved: `{ git push -u origin <branch>; echo "exit $? $(git rev-parse <branch>) main $(git rev-parse origin/main)"; } > <file> 2>&1`. On failure read only the failing lines.
- The Proof of testing quotes that push: row `sh .githooks/check` (pre-push, `origin/main` merged in, its SHA from `git rev-parse origin/main` after the push), result `passed, push exit 0`, saved output in its logs (reviewing-work, comment-layouts).
- A passing result is not run again for the same commit and `origin/main`, not by a reviewer, not by the master; a changed commit gets its own push. Passing results include:
  - a check that skipped the tests of a tool or hook because no file they read differs from `origin/main` (`Skipped, same as origin/main: ...`). `CHECK_ALL_TESTS=yes sh .githooks/check` runs every test, for when someone asks for that; CI does it every time and weekly, except that a pull request into `main` skips the model benchmark's tests when it changes no file they read.
  - a push that says `Left to CI: ...`, in the starter: quote the line in the Proof of testing.
  - a push that says `already passed the check` or `running only the docs tests`: quote the line in the Proof of testing, with the run that passed where its output is at hand. The docs-tests line names `sh .githooks/check-docs.sh`; all other files passed the whole check before.
- A run by hand counts for a later push only with `origin/main` merged in, everything committed and no untracked file; ignored files do not matter.
- Only where the hook did not run the check (no pre-push hook, or it skipped the commit for lack of `global.json`): run it once yourself, with `tools/wait-job` where the repo has it, else with its output in a file. Quote that result.
- `origin/main` moving on is no reason to merge it; the hook merges it in. Merge only on a conflict, when the change needs something new from it, after a lower stacked PR is merged (spec-driven-development, "Implement slices"), or before READY while CI is skipped (`[skip ci]`) and main has moved: then merge it in locally and run the check.
- For a code, final or combined review, and a `fix` pass after one, start the push in the background and the reviewer at the same time, and change nothing until both end. The reviewer reads the result last, in the saved push output or the Proof of testing for that commit; none found is an Important finding, not a reason to run the check.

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

- No tests of getters, constants, the framework, or text repeated from the code; none for the count or for coverage. Remove a test that proves nothing.
- Think through the edges: empty, first, last, exactly at a limit, twice, wrong order, interrupted halfway, broken or newer file, large values, rounding.
- Code that deletes files has near-miss tests: files that almost match must survive.
- Every fixed bug gets a regression test that fails without the fix. If it can only be seen by hand, say so in the PR instead of faking a test.
- Screens get visual regression tests where the UI framework can render headless: compared with an approved picture in the repo. A changed picture is shown in "Files changed" for the user to approve.

## Test layers

A layer is due when the change touches what it covers. What a machine can check is never handed to a person. Edge cases of logic go into unit tests; a component test only proves the screen is wired to that logic, so one per action is usually enough.

| Layer | Due |
|---|---|
| Unit: edges and regressions | Every change to logic |
| Component: the real view (with its view model, if any) in a headless window, driven by keys and clicks, asserting what it shows | Every change to how a screen reacts or updates: input, binding, what is shown or hidden |
| Visual regression | Every screen added or changed |
| End to end: the finished program, used as a user would | Every change to what the user does with it |
| Precise manual steps (writing-pr-descriptions) | Only what no machine can check |

## Before asking for a code, security, final or combined review

Do all of this yourself and fix what you find:

- [ ] The tests the change touches pass and all is committed; its push starts with the review ("The full check").
- [ ] Every criterion proven once, by you, with its command or test; those only the user can check are listed as waiting for the user.
- [ ] Whole diff read line by line as if someone else wrote it; every line serves a criterion or a failure case from step 4, else delete it.
- [ ] Needless complexity removed (coding-guidelines, "Needless complexity"); no `if` in a test.
- [ ] Every added comment line, `///` too, passes coding-guidelines "Comments", else delete it; in doubt, delete.
- [ ] Each test fails when the code it covers is broken; failure cases from step 4 tried.
- [ ] No needless overhead (coding-guidelines); visible changes hold "Accessibility".
- [ ] Downloads and dependencies pinned, no secrets, CI permissions minimal; README and other docs still true.

## When a review finds something

- Fix the cause, and look for the same mistake elsewhere in the diff.
- The same kind of mistake in a second pull request: propose a build rule for it, or a line in coding-guidelines if no tool can check it.
- Keep the fix as small as the finding: no new behavior (exception: reviewing-work, "The loop").
