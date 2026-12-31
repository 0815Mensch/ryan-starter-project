# Review kinds

The code part is adapted from the code reviewer template in superpowers (MIT License, Copyright (c) 2025 Jesse Vincent, full text in [LICENSE-superpowers](LICENSE-superpowers)).

Read by the reviewer of kinds spec, plan, code, security, final, combined and fix, after SKILL.md. Apply only the section for the given kind.

Never wait for CI or count its state as a finding (reviewing-work, "Who waits for CI").

## Kind: spec

Look for:
- a requirement of the ticket or request (the `Ticket:` file) that the document misses or contradicts: Critical
- contradictions, inside the document or with the ones it builds on
- gaps and missing edge cases that would make someone build the wrong thing
- criteria nobody could test
- hidden assumptions
- performance and security problems
- parts nobody asked for
- with a `## Plan` section (a small change): also check it as kind plan says

## Kind: plan

Read the plan against the spec. Look for:
- a criterion no step or test covers
- steps the spec does not ask for
- wrong file names, names or claims about the existing code: check them
- wrong order, or a slice that cannot be tested alone or names no criteria (an older spec names them under its `## Slices`)
- a design that would not work, or has performance or security problems
- a needlessly complex way

## Kind: code

Also read .claude/skills/coding-guidelines/SKILL.md and apply it.

Acceptance criteria:
- Go through every criterion in the spec, one by one.
  - If the spec is not finalized yet (an earlier slice; work/ present, boxes open, as spec-driven phase 8 says), go through only the criteria that slice's `tests:` part names in the plan (`work/plan.md`, or `## Plan` of spec.md; an older spec has it under `## Slices` of spec.md), instead of every criterion.
  - List each as fulfilled or not, with the evidence: the test you ran, its output, or file:line.
  - "The author says so" is not evidence.
- Not fulfilled, or no passing test: Critical. Exception: one that only
  the user can check. List it as waiting for the user.
- In a separate code review, boxes are still open. That is not a finding.

Code:
- does what the spec says, and nothing the spec does not cover
- edge cases and errors are handled
- tests are useful as writing-code-well defines it: edges that can really
  happen are covered, each fixed bug has a regression test or the PR says
  why not, changed app screens have a visual test, no test proves nothing
- a changed approved picture is shown in the PR for the user to approve
- a spec criterion added, changed or removed against the range's base, with no approval (`Approval:` is "none"): Important. Not needed for a fix back to behaviour the spec stated before (its earlier version in git), an exact-text change (reviewing-work, "Docs changes"), or a spec the prompt gives as approved (`Approval:` names one)
- clear structure, no needless abstraction or duplication. Important, each:
  - an `if` that a lookup table, enum, pattern match or early return would remove
  - something built twice that a helper should build once, such as URLs, paths or test data
  - a fixed set of texts without an enum, or a magic number without a constant
  - an `if` or a loop in a test method or test helper with no reason the
    test needs it (a test should state its input, not branch on it)
- every `if` and loop the diff adds is in "Branches and loops" with a
  verdict. Kept needs a reason in a few words; without one it is a finding,
  Important
- no overhead the change does not need (coding-guidelines, Performance):
  if broken, Important
- for anything visible, read .claude/skills/writing-code-well/SKILL.md,
  "Accessibility", and check each line: if broken, Important
- these two are the user's standing requirements: they apply where the spec
  says nothing
- the full check's passing result for this commit is in its Proof of testing comment or the saved push output (writing-code-well, "The full check"): take it, do not run it again. No result found is Important. Run only the tests the diff touches, in the temporary clone. Docs match the code
- in the temporary clone, break the changed code once on purpose: a test must
  fail. If none does: Important, unless only the user can check that code and
  the PR says so

## Kind: security

Look for: missing input validation, unsafe file paths, injection, unsafe
deserialization, missing access checks, risky or unpinned dependencies
and downloads, secrets in code or logs, too broad CI permissions.

## Kind: final

The spec is finalized. Trust no box: prove every criterion yourself.
- A criterion covered by a test in the full check is proven by that check's passing result for the commit (writing-code-well, "The full check"; none found is Important) and the test at file:line. Otherwise run the documented steps from a clean clone.
- An open box is Critical, unless only the user can check it.
- A ticked box without evidence is Critical.
- Behavior a user would notice and no criterion covers is Important.
- The spec has only Description and Acceptance criteria, and
  specs/<feature>/work/ is gone.
- A person can read it quickly: plain words, clear order, no longer than
  needed.
- No criterion is weaker or means something else than before the rewrite:
  compare with the earlier commit. A criterion added, changed or removed
  without approval (`Approval:`, as in code): Important.
- If CI was skipped, as with `[skip ci]`, say so: the user merges then.

Before "Findings", add a table with one row per criterion:
number | proven, not proven or waiting for the user | evidence

## Kind: combined

Apply the sections code, security and final together.

- If the spec is not finalized yet (an earlier slice, as in kind code), apply only code and security; work/ and open boxes are not findings.
- The table (number | proven, not proven or waiting for the user | evidence, as in final) lists the criteria kind code gives for an earlier slice.

## Kind: fix

The range is the diff of the fix.

- Check only that the listed findings are solved by that diff, that nothing else broke, and the criteria the fix touches.
- No full review.
- Check the changed lines for overhead and accessibility too, as in kind code.
- List the `if`s and loops the fix adds in "Branches and loops", as in kind code.
- With criteria instead of a spec, the change is text: apply what kind docs says about tests and the full check.
