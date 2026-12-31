---
name: writing-plans
description: Use when writing the implementation plan for a spec in this repo, before touching code
---

# Writing Plans

Adapted from the `writing-plans` skill of superpowers 7.1.0, commit 522986d (MIT License, Copyright (c) 2025 Jesse Vincent, full text in [LICENSE-superpowers](LICENSE-superpowers)).

**Save the plan to** `specs/<feature>/work/plan.md`; it is deleted at finalize. A small change's plan is the `## Plan` section of spec.md: see "Short plan" below. One task is one slice, and each plan produces working, testable software on its own. Apply DRY, YAGNI, TDD and frequent commits. If the spec covers several independent subsystems, suggest one spec per feature in the last line.

## Design and slices

The spec holds neither: the implementer writes both in the plan, full or short.

**Design,** in plain words and with no code bodies, only the parts that apply:
- Interfaces: the names other code calls, with their inputs and outputs.
- Data flow: where the data comes from and where it goes, in a few lines.
- Performance: only where the change could be slow or heavy.
- After brainstorming: the approaches and why one won.

**Slices:** size them, and report a spec that needs several PRs, as handling-tickets, "Structure", says. Every criterion is covered by a slice, and each slice names the criteria it covers in a `tests:` part.

## Plan Document Header

**Every plan MUST start with this header** (a small change's short plan does not, see "Short plan"):

```markdown
# [Feature Name] Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** [One sentence describing what this builds]

**Architecture:** [2-3 sentences about approach]

**Tech Stack:** [Key technologies/libraries]

**Spec:** [path to the spec/design doc this plan implements — the plan
argues from the spec, so the spec travels with it; executors read both]

## Global Constraints

[The spec's project-wide requirements — version floors, dependency limits,
naming and copy rules, platform requirements — one line each, with exact
values copied verbatim from the spec. Every task's requirements implicitly
include this section.]

## Design

[The parts that apply, see "Design and slices".]

## Review Focus

[The five input classes or failure modes the spec implies that no task's tests exercise and most likely to bite a user, one line each, naming the input and the behavior a reasonable person expects, most likely first. Silence in the spec is no permission to break the program.]
[Each line gets its test in the task that owns the code. A line no acceptance criterion covers first becomes a spec criterion, or is left out. An empty section means you checked and found none.]

---
```

## Task Structure

````markdown
### Task N: [Component Name]

**Slice:** [what this slice changes] - tests: [criteria covered]

**Files:**
- Create: `src/Project/OrderTotal.cs`
- Modify: `src/Project/Order.cs`
- Test: `tests/Project.Tests/OrderTotalTests.cs`
- Existing tests: `tests/Project.Tests/OrderTests.cs` (found by searching for the touched code), or "none found"

**Interfaces:**
- Consumes: [what this task uses from earlier tasks — exact signatures]
- Produces: [what later tasks rely on — exact type and method names, parameter
  and return types. This block is how a task's implementer learns the names and types
  neighboring tasks use ("After the plan").]

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public void Assert_two_items_are_added_up()
{
    Assert.Equal(300, OrderTotal.AddUpCents(itemCents: [100, 200]));
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test --project tests/Project.Tests --filter-class '*OrderTotalTests'`
Expected: the build fails, `OrderTotal` does not exist

- [ ] **Step 3: Implement `static int OrderTotal.AddUpCents(IReadOnlyList<int> itemCents)` in `src/Project/OrderTotal.cs`**

One line on the approach when the signature and the test leave a choice
(which library call, which data structure); a code block only for an
algorithm they do not determine.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test --project tests/Project.Tests --filter-class '*OrderTotalTests'`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/Project/OrderTotal.cs tests/Project.Tests/OrderTotalTests.cs
git commit -m "<KEY>: The order total includes tax"
```
````

Fold setup, configuration and documentation steps into the task whose deliverable needs them. Split only where a reviewer could reject one task while approving its neighbor, and end each task with an independently testable deliverable. In existing code, follow its patterns: a split of an unwieldy file may go in the plan, but do not restructure files unilaterally.

## What a Step Contains

Each step is one action with a checkable result.
A step is done when the implementer can write exactly one reasonable thing
from it. That is the whole requirement: unambiguous, not complete. Each kind
of step carries what makes it unambiguous and nothing more:

- **A test step:** the test's name and its assertions, as code, with the
  spec's exact values in them.
- **A code step:** the exact signature (name, parameters, return type), the
  file it lives in, and the specific values the spec pins. The implementer
  writes the body. A body appears only for an algorithm the signature and
  tests do not determine, or for exact copy the spec fixes.
- **A verification step:** the command to run and the output that means it
  passed.
- **A reference to another task:** that task's Interfaces block says what
  to use; the plan does not repeat that task's code.

A plan is the set of decisions the implementer cannot make alone. A plan whose
code blocks hold the program has written the code instead. Lines that decide
nothing ("TBD", "handle edge cases", "add appropriate validation", "write tests
for the above", a type or function no task defines) are the opposite failure:
fix them before the plan review.

Before the plan review, check that every spec requirement has a task, and that
every name and signature matches across tasks.

## After the plan

The plan is reviewed (spec-driven-development phase 4) and then implemented (phases 5 to 9). Start no execution skill and do not ask which one to use. A short plan is reviewed with its spec (spec-driven-development, "Size and slices").

## Short plan

For a small change (spec-driven-development, "Size and slices"), written in phase 1 with the spec. It is the `## Plan` section of spec.md, with no header, Global Constraints, Review Focus or Interfaces block:

- **Design:** the parts that apply ("Design and slices").
- **Slices:** a numbered list: `1. <what this slice changes> - tests: <criteria covered>`.
- **Files:** each file to create or change, with the existing tests that cover it.
- **Steps:** a checkbox list, in order, one action each: the failing test first (its name and assertions), then the code, then the run and its expected result.

Outside Design, name a function or type only where a step cannot be done without it. Keep to the decisions the implementer cannot make alone.

**Who reads how much.**

- The review of the whole plan reads all of it.
- Any other plan reviewer, such as a `fix` pass after that review, and the worker of one slice get only the header (all before the first task) and their tasks: for a reviewer, every task the change or a finding touches.
- A finding about the plan as a whole, such as its order or a missing task, needs the whole plan, with no task named.
- Whoever starts them names the tasks: in the reviewer's prompt as reviewing-work says ("One pass"), in the worker's under `Read`.
