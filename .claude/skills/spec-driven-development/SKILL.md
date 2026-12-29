---
name: "spec-driven-development"
description: "Use when asked to build, change, fix or refactor code, including requests that say urgent, quick, fast or \"just fix it\"."
---

# Spec-driven development

## Overview
Every code change is specified, planned, reviewed, implemented in tiny slices, security-reviewed and finalized. **Violating the letter of these phases violates their spirit.** Urgency changes how short each phase is, never whether it happens.

REQUIRED BACKGROUND: coding-guidelines and writing-code-well apply throughout.
REQUIRED: reviewing-work defines every review: who does it, the prompt, the loop and what counts as a clean pass. Load it before the first review.

## Checklist
Copy and tick off:

```
- [ ] 1. Create spec
- [ ] 2. Review spec (loop until clean pass)
- [ ] 3. Write the implementation plan with writing-plans
- [ ] 4. Review the plan (loop until clean pass)
- [ ] 5. Implement slices
- [ ] 6. Review code against spec (loop until clean pass)
- [ ] 7. Security review (loop until clean pass)
- [ ] 8. Finalize spec
- [ ] 9. Final review (loop until clean pass)
```

Small change: phases 6, 7 and 9 are one pass after phase 8 (reviewing-work, "Small changes"). An earlier slice of a multi-slice spec gets phases 6 and 7 on its own diff, as one combined pass under about 200 lines, and no phase 8 or 9.

**Files:** spec at `specs/<feature>/spec.md`. Temporary material (implementation plan, findings, task lists) in `specs/<feature>/work/`.

## Scale to the task, never skip
A one-line bug fix gets a three-line spec (Description, one acceptance criterion that reproduces the bug, one slice) and a plan of one short task, and still gets every phase.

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
<interfaces, data flow, performance considerations>
## Slices
1. <smallest reviewable change, about 10 lines> - tests: <criteria covered>
```

One slice is one PR is one story; if it needs several PRs, say so in the last line (handling-tickets, "Structure").

Every criterion is testable and covered by a slice. Its box stays `[ ]` until finalize. Changing a criterion of an existing spec sets its box back to `[ ]`. Ask the user only when a question blocks the spec; otherwise pick a default and list it under Scope as an assumption.

## 2. Review spec
Spec review with reviewing-work, until a clean pass. Apply the findings to the spec before planning.

## 3. Write the implementation plan
The first step of implementation. REQUIRED SUB-SKILL: writing-plans, the skill in this repo, not a plugin's skill of that name. Load it and write the plan in its full format, for a small change too.

## 4. Review the plan
Plan review with reviewing-work, until a clean pass. Write no code before it.

## 5. Implement slices
- Test first, smallest diff. Run the tests after each slice.
- If the directory is a git repo whose baseline is committed, put each slice on its own branch, one commit each. Stack a branch only if it cannot build or make sense on main alone; otherwise it goes straight onto main. After a lower PR is merged: merge main into the next branch, retarget it, and check that it shows only its own files. Never force-push.
- Open PRs without asking. Never merge them: the user does. The coordinating session alone may merge some, as [merging.md](../coordinating-subagents/merging.md) says.
- Write and update each description with writing-pr-descriptions.

## 6. Review code against spec
Code review with reviewing-work, until a clean pass. An earlier slice's PR gets this review on its own diff before it is called ready. If the code shows the spec is wrong, update the spec first, then the code.

## 7. Security review
Security review with reviewing-work, until a clean pass. Earlier slices get it on their own diff too. Record findings in `work/`. Fix each as its own slice with a test, then rerun all tests.

## 8. Finalize spec
After implementation. A spec with several slices is finalized in the last slice's PR. Until then `specs/<feature>/work/` stays and every box stays `[ ]`. The finalized spec is documentation, mainly for people.

1. Turn every assumption that defines behavior into an acceptance criterion with a test.
2. Delete `specs/<feature>/work/`.
3. Rewrite `spec.md` to only Description and Acceptance criteria, one spec per feature. Make it quick to read: plain words, a clear order, related criteria grouped under short headings. No longer than needed, and no added sections such as "how it works". Criteria keep their numbers and are never weakened or changed in meaning.
4. Verify each criterion maps to a passing test and the spec states nothing the code does not do (the full check runs at the push, writing-code-well, "The full check").
5. Tick `[x]` for every criterion that is fulfilled and tested. A criterion only the user can check, such as behaviour on real hardware, stays `[ ]` until they confirm it.

## 9. Final review
Final review with reviewing-work, until a clean pass. For a spec with several slices, only the last slice's PR gets it. Then the Proof of testing comment (reviewing-work). Only then call the PR ready.

## Rationalizations
| Excuse | Reality |
|---|---|
| "The user said urgent / fast" | Urgency shortens phases, it does not delete them. A tiny spec takes a minute. |
| "Just fix it, no need for anything fancy" | A spec is three lines for a one-line fix. The regression test is the fix's proof. |
| "It is a one-line change" | One-line changes cause the incidents. Write the criterion that reproduces the bug. |
| "I verified it manually" | Manual checks leave no regression test. |
| "No time for a review pass" | A clean pass on a small spec takes seconds. |
| "A subagent is overkill for a tiny spec" | Self-review is anchored on what you just wrote. Every pass gets a new fresh subagent. |
| "One pass found a real gap, that is enough" | The fix needs a fresh look too, only at the fix. |
| "It is only an assumption" | Behavior-defining assumptions become acceptance criteria with tests. |

## Red flags: stop and go back to phase 1
- Code written before `spec.md` exists or before the plan had a clean review
- A change with no test in the same slice
- Final message says a phase was skipped "because of urgency"
- A security or review phase reported as "not done"
- Finalize skipped on the last slice, or `work/` still present then
- A PR called ready without a clean review for its phase (final review, or for an earlier slice its code and security pass) or a Proof of testing comment
- A box ticked before finalize, or without a passing test or the user's confirmation
- A Critical or Important fix that no fresh reviewer looked at
- A commit that no reviewer saw
- A review pass done in your own context, or a reviewer reused across passes
- An assumption deleted at finalize that the code depends on

**All of these mean: create or fix the spec, then continue from the earliest skipped phase.**

## Final message
Short summary: what changed, slice list, assumptions, every open box (phase 8) and ideas for later (writing-code-well). No process recap. A dispatched session has no final message to the user: decisions and assumptions go into a PR comment, open boxes into its "Proof of testing" comment, ideas for later under "Not included" in its PR description (writing-pr-descriptions, "Template"), and its last turn ends with its one line (see "A dispatched session" below).

## A dispatched session

- Name the session with its PR number as soon as it has one.
- Never work around a refusal.
- Send no messages to the coordinating session: no progress, no list of what was tried, no subagent reports. Your last turn ends with one line, `READY <PR URL>`, `BLOCKED <what you need>` or `DECIDED <what the user decided>`, and nothing follows it.
- Subscribe to your PR (`subscribe_pr_activity`) when you open it, take it over or work on it again. Just before your READY line, unsubscribe (`unsubscribe_pr_activity`) and stay unsubscribed.
- Schedule no checks (no `send_later`): comments on your PR are read at the coordinating session's daily check.
- Every subagent that writes gets a worktree.
