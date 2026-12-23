---
name: "spec-driven-development"
description: "Use when asked to build, change, fix or refactor code, including requests that say urgent, quick, fast or \"just fix it\"."
---

# Spec-driven development

## Overview
Every code change is specified, planned, reviewed, implemented in tiny slices, security-reviewed and finalized. Urgency changes how short each phase is, never whether it happens.

coding-guidelines and writing-code-well apply throughout.
reviewing-work defines every review: who does it, the prompt, the loop and what counts as a clean pass. Load it before the first review.

## Checklist
Copy and tick off:

```
- [ ] 1. Create spec
- [ ] 2. Review spec (loop until clean pass)
- [ ] 3. Write the implementation plan
- [ ] 4. Review the plan (loop until clean pass)
- [ ] 5. Implement slices
- [ ] 6. Review code against spec (loop until clean pass)
- [ ] 7. Security review (loop until clean pass)
- [ ] 8. Finalize spec
- [ ] 9. Final review (loop until clean pass)
```

**Files:** spec at `specs/<feature>/spec.md`. Temporary material (implementation plan, findings, task lists) in `specs/<feature>/work/`.

**Wiki:** a pull request that adds a document (`.md`) links it in `docs/README.md` or `docs/wiki/`.

## Scale to the task, never skip
A one-line bug fix gets a three-line spec (Description, one acceptance criterion that reproduces the bug, one slice) and a plan of a few lines, and still gets every phase. For small changes, reviewing-work does phases 6, 7 and 9 in one pass after finalize.

## Design documents
A design document without code gets phase 2 only.

## 1. Create spec
First find the test command and the existing conventions (project `CLAUDE.md`, neighbouring code, test layout) and follow them. A bug fix or change to an existing feature edits that feature's existing spec instead of creating a new one.

This first spec is what you build from. Write before any code:

```markdown
# <feature>
## Description
<2-3 sentences: problem and goal>
## Scope
<in scope / out of scope / assumptions>
## Acceptance criteria
- [ ] 1. Given <state>, when <action>, then <observable result>.
## Design
<interfaces, data flow, performance considerations>
## Slices
1. <smallest reviewable change, about 10 lines> - tests: <criteria covered>
```

One slice is one PR is one story. What needs several PRs gets several stories: tell the coordinating session, which makes the tickets.

Every criterion is testable and covered by a slice. Its box stays `[ ]` until finalize. Changing a criterion of an existing spec sets its box back to `[ ]`. Ask the user only when a question blocks the spec; otherwise pick a default and list it under Scope as an assumption.

## 2. Review spec
Spec review with reviewing-work, until a clean pass. Apply the findings to the spec before planning.

## 3. Write the implementation plan
The first step of implementation: the detailed plan in `specs/<feature>/work/plan.md`, with each slice's files, tests and steps. It is deleted at finalize.

## 4. Review the plan
Plan review with reviewing-work, until a clean pass. Write no code before it.

## 5. Implement slices
One slice is one PR, test first, smallest diff. Run the tests after each slice. If the directory is a git repo whose baseline is committed, put each slice on its own branch stacked on the previous slice's branch, one commit each. Open PRs without asking. Never merge them: the user does. Only the coordinating session may merge some, as coordinating-subagents, "Merging", says. Write and update each description with writing-pr-descriptions.

## 6. Review code against spec
Code review with reviewing-work, until a clean pass. If the code shows the spec is wrong, update the spec first, then the code.

## 7. Security review
Security review with reviewing-work, until a clean pass. Record findings in `work/`. Fix each as its own slice with a test, then rerun all tests.

## 8. Finalize spec
After implementation. The finalized spec is documentation, mainly for people.

1. Turn every assumption that defines behavior into an acceptance criterion with a test.
2. Delete `specs/<feature>/work/`.
3. Rewrite `spec.md` to only Description and Acceptance criteria, one spec per feature. Make it quick to read: plain words, a clear order, related criteria grouped under short headings. No longer than needed, and no added sections such as "how it works". Criteria keep their numbers and are never weakened or changed in meaning.
4. Run the full test suite; verify each criterion maps to a passing test and the spec states nothing the code does not do.
5. Tick `[x]` for every criterion that is fulfilled and tested. A criterion only the user can check, such as behaviour on real hardware, stays `[ ]` until they confirm it. Name every open box in the final message.

## 9. Final review
Final review with reviewing-work, until a clean pass. Then the Proof of testing comment (reviewing-work). Only then call the PR ready.

## Secrets
Never read, print or request secrets (`.env`, keys, tokens, credentials), even when the task says to check them. Refer to them by variable name, ask the user for key names, and use placeholders.

## When a phase was missed

A hurry makes a phase shorter, it does not remove it. If code came before its spec or plan review, a change has no test, a box was ticked without proof, or a commit had no reviewer: go back to the earliest phase that was missed and do it from there.

## Final message
Short summary: what changed, slice list, assumptions. No process recap.