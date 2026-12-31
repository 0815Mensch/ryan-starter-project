---
name: "spec-driven-development"
description: "Use when asked to build, change, fix or refactor code, including requests that say urgent, quick, fast or \"just fix it\"."
---

# Spec-driven development

## Overview
Every code change is specified, planned, reviewed, implemented in tiny slices, security-reviewed and finalized. **Violating the letter of these phases violates their spirit.** Urgency changes how short each phase is, never whether it happens.

REQUIRED BACKGROUND: coding-guidelines and writing-code-well apply throughout.
REQUIRED: reviewing-work defines every review: who does it, the prompt, the loop and what counts as a clean pass. Load it before the first review.

**Files:** spec at `specs/<feature>/spec.md`. Temporary material (implementation plan, findings, task lists) in `specs/<feature>/work/`.

## Size and slices
A change under about 200 changed lines, tests not counted, is a small change (the limit decides the reviews, it is no size to aim for): its spec and plan are one short document, the plan a `## Plan` section of spec.md (the short format of writing-plans), written in phase 1 with the spec, with one review in phase 2 and no separate plan review in phase 4.

- Then phases 6, 7 and 9 are one `combined` pass after phase 8.
- An earlier slice of a multi-slice spec gets phases 6 and 7 as one `combined` pass on its own diff under the same size, with no phase 8 or 9.
- Larger changes and slices get separate reviews.

## Scale to the task, never skip
A one-line bug fix gets a three-line spec (Description, one acceptance criterion that reproduces the bug, one slice) and a plan of one short task inside that same document, and still gets every phase.

## Design documents
A design document without code gets phase 2 only.

## 1. Create spec
First find the test command and the existing conventions (project `AGENTS.md`, neighbouring code, test layout) and follow them. A bug fix or change to an existing feature edits that feature's existing spec instead of creating a new one.

This first spec is what you build from. Debugging probes and trial changes that are all undone before the fix may come before the spec and the plan review, and an open design goes through brainstorming first. Write before any code:

```markdown
# <feature>
## Description
<2-3 sentences: problem and goal>
## Scope
<in scope / out of scope / assumptions>
## Acceptance criteria
- [ ] 1. Given <state>, when <action>, then <observable result>.
## Design
<the parts that apply, see below>
## Slices
1. <what this slice changes> - tests: <criteria covered>
```

Size slices, and report a spec that needs several PRs, as handling-tickets, "Structure", says.

Under Design, in plain words and with no code bodies, write only the parts that apply:
- Interfaces: the names other code calls, with their inputs and outputs.
- Data flow: where the data comes from and where it goes, in a few lines.
- Performance: only where the change could be slow or heavy.

Every criterion is testable and covered by a slice. Its box stays `[ ]` until finalize. Changing a criterion of an existing spec sets its box back to `[ ]`. Ask the user only when a question blocks the spec; otherwise pick a default. A default for a question the user must decide goes under Scope in its own list of open decisions, each with the default picked; any other default is listed under Scope as an assumption.

A spec for a bug fix or a changed behaviour also has 1 to 3 acceptance criteria that say what still works as before, each tied to an existing or new test. A spec for something wholly new needs none.

A good criterion, in plain words:
- One behaviour per criterion. Split one that joins two with "and".
- An edge case gets its own criterion only when getting it wrong would matter to the user or the data.
- No implementation detail: no class, file, method or library names. Say what the user sees or what the system returns.

## 2. Review spec
Spec review with reviewing-work, until a clean pass. Apply the findings to the spec (for a small change, its plan too: see "Size and slices").

Before the approval ask, search the other `specs/*/spec.md` by the words of each new or changed behaviour (grep, not whole files) for criteria about the same behaviour. A contradiction is settled before approval: change the new or not yet approved spec, or the user decides.

**The user's approval:** a spec that adds or changes behaviour is approved by the user before any code; a later change to its behaviour is approved again.
- None is needed for a fix back to behaviour a spec already states, an exact-text change (reviewing-work, "Docs changes") or a spec given to you as approved.
- After the clean pass, ask with a link to `spec.md` and what changed against the last approved spec, in plain words: criteria added; criteria changed, each with its old and new wording; criteria removed; then the open decisions, each with its default. A new spec lists only its criteria as added. Write "none" for an empty part.
- A dispatched session pushes it and ends with one line: `BLOCKED approve spec <link to the pushed spec.md>; added: <...>; changed: <criterion: old> -> <new>, one per criterion; removed: <...>; open decisions: <each, with its default>`.
- Work that does not depend on it goes on; a dispatched session does that work before it ends.

## 3. Write the implementation plan
The first step of implementation. A small change: its short plan is written in phase 1 (see "Size and slices"). REQUIRED SUB-SKILL: writing-plans, the skill in this repo, not a plugin's skill of that name. Load it and write the plan in its full format, for a larger change.

## 4. Review the plan
Plan review with reviewing-work, until a clean pass. Write no code before it. A small change: see "Size and slices".

## 5. Implement slices
- Test first, smallest diff. After each slice run its tests, not all.
- Run the slice's existing tests listed in its plan task ("Existing tests"), too; if it says "none found", say so.
- If the directory is a git repo whose baseline is committed, put each slice on its own branch, one commit each.
  - Stack a branch only if it cannot build or make sense on main alone; otherwise it goes straight onto main.
  - Check this again whenever the stack changes, and move a PR that no longer needs the stack onto main.
  - After a lower PR is merged: merge main into the next branch, retarget it, and check that it shows only its own files.
  - Never force-push.
- Open PRs without asking. The user merges them, or the coordinating session where its merge rules allow. No other session merges.
- Write and update each description with writing-pr-descriptions.

## 6. Review code against spec
Code review with reviewing-work, until a clean pass. For a large change, the security review (phase 7) starts at the same time, not after it. If the code shows the spec is wrong, update the spec first, then the code.

## 7. Security review
Security review with reviewing-work, until a clean pass; for a large change it runs together with phase 6. Record findings in `work/`. Fix each as its own slice with a test; for a large change, the security findings are fixed in the one fix commit with the code findings, and each security fix has its own test (reviewing-work, "The loop").

## 8. Finalize spec
After implementation. A spec with several slices is finalized in the last slice's PR. Until then `specs/<feature>/work/` stays and every box stays `[ ]`. The finalized spec is documentation, mainly for people.

1. Turn every assumption that defines behavior into an acceptance criterion with a test.
2. Delete `specs/<feature>/work/`.
3. Rewrite `spec.md` to only Description and Acceptance criteria (a small change's `## Plan` section goes with the rest), one spec per feature.
   - Make it quick to read: plain words, a clear order, related criteria grouped under short headings.
   - No longer than needed, and no added sections such as "how it works".
   - Criteria keep their numbers and are never weakened or changed in meaning.
4. Verify each criterion maps to a passing test and the spec states nothing the code does not do.
5. Tick `[x]` for every criterion that is fulfilled and tested. A criterion only the user can check, such as behaviour on real hardware, stays `[ ]` until they confirm it.

## 9. Final review
Final review with reviewing-work, until a clean pass. Then the Proof of testing comment (reviewing-work). Only then call the PR ready. An exact-text change (reviewing-work, "Docs changes") has no review.

## Red flags: stop and go back to phase 1
- Code written before `spec.md` exists or before the plan had a clean review
- A change with no test in the same slice
- Final message says a phase was skipped "because of urgency"
- A security or review phase reported as "not done"
- Finalize skipped on the last slice, or `work/` still present then
- A PR called ready without a clean review for its phase (final review, or for an earlier slice its code and security pass; none for an exact-text change, reviewing-work) or a Proof of testing comment
- A box ticked before finalize, or without a passing test or the user's confirmation
- A Critical or Important fix that no fresh reviewer looked at, unless applied word for word (reviewing-work)
- A commit that no reviewer saw, unless reviewing-work ("The loop") asks no pass for it
- A review pass done in your own context, or a reviewer reused across passes
- An assumption deleted at finalize that the code depends on

**All of these mean: create or fix the spec, then continue from the earliest skipped phase.**

## Final message
Short summary: what changed, slice list, assumptions, every open box (phase 8) and ideas for later (writing-code-well).

- No process recap.
- A dispatched session has no final message to the user: decisions and assumptions go into a PR comment, open boxes into its "Proof of testing" comment, ideas for later under "Not included" in its PR description (writing-pr-descriptions, "Template"), and its last turn ends with its one line (AGENTS.md, "Dispatched sessions").
