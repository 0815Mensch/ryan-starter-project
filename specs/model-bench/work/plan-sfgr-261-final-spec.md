# The review test shows a finalized spec: Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each ticket keeps a finalized spec of its reference beside the approved spec, and the code review test shows that one.

**Architecture:** `final-spec.md` lies in the ticket folder. The review test hands its reviewer a `Ticket` whose spec file is that one, so copy and prompt follow without a second path. `--reference` takes the file from its solving run.

**Tech Stack:** C# .NET 10, xUnit, under `tools/model-bench/`.

**Spec:** [review-tests.md](../review-tests.md), criterion 85, with its rule in [rules.md](rules.md).

**Approval:** the user decided the points of SFGR-261 this plan implements on 2 Jan 2027: `spec.md` stays as approved, the finalized spec is a file of its own for all 15 tickets, code and planted defects stay byte for byte, the code review test shows the finalized spec, no code writer, spec writer or spec reviewer ever gets it, and a later `--reference` stores it too.

## Global Constraints

- `spec.md`, `reference.diff`, the planted diffs and the hidden tests of the tickets do not change.
- Edit only `tools/model-bench/`, `specs/model-bench/` and `docs/wiki/model-bench.md`.
- Change no file that the project file embeds (`EmbeddedResource`: `Grading/`, `Guard/`, `Local/`, `Running/Review*` loop files, `Running/Handoff*`, `Running/WriterBrief.cs`, `Running/SkillCopy.cs`, `Sessions/` launch files): each is part of the key of stored writing runs.
- The keys of writing runs, spec tests and spec reviews stay as they are.
- Branch `claude/sfgr-261-limits` changes limits, cleanup and judging in the same runner: make no edit to its files (`Workspace.cs`, `CodeChange.cs`, `TicketRun.cs`, `SpecRun.cs`, `Judging/FindingJudge.cs`, `Judge.cs`, `JudgeCalls.cs`, `ScoringGroup.cs`, `ShownChange.cs`, `SpecJudge.cs`). It changes neither `Judging/CleanFindingChecks.cs` nor `judge-clean-findings.md`.

## Design

- `Ticket.FinalSpecFile` is `final-spec.md` in the ticket folder. `Ticket.ShowingFinalSpec()` returns the ticket with `SpecFile` and `SpecText` of that file. `Ticket.ThrowIfFinalSpecMissing(IEnumerable<Ticket>)` names the tickets without it.
- Only the review test and the judge of findings on a clean code case use `ShowingFinalSpec()`.
- `ReviewCase` gets `FinalSpecFile` (init, empty by default); `ReviewCases.Of` sets it, `SpecReviewCases.Of` does not. `RunKey.ForCase` adds its content where the file exists, as a property left out of the JSON otherwise.
- `ReviewTestKind` gets the extra refusal of a ticket without a finalized spec; only the kind of the code review test sets it. `CommandLine.ReviewTest` calls it before the start check.
- `FinalSpec.FindFault(string approved, string written)` in `Authoring/` returns "" or the reason: the file is gone, it is the approved text, its `## ` headings are not exactly `Description` and `Acceptance criteria`, or `SpecCriteria.AreKept` fails.
- `Reference` builds the solving run's spec by applying only the section of `specs/<KEY>/spec.md` from the run's `change.diff` to an approved-spec copy. `Accepted` holds diff and finalized spec; both files are written, or on `Rejected` both deleted.
- The self-test of a ticket with review cases checks `final-spec.md` with `FindFault`.

## Review Focus

- A ticket without `final-spec.md` under `--review-test`: refused before any session, never reviewed with the approved spec.
- A solving run that did not finalize its spec: no reference and no finalized spec stored, older ones deleted.
- `.gitattributes` keeps the ticket files LF. Even from a CRLF file the prompt and the copy with skills get the finalized spec with LF; the copy without skills holds its bytes, as it did the approved spec.
- A results folder with reviews made before: code reviews read as outdated and are made again, spec reviews stay current.
- A session that looks for the finalized spec: it is in no file, prompt or git object of a writer's, spec reviewer's or solving session's copy or `origin`.

---

### Task 1: The review test shows the finalized spec

**Slice:** the 15 finalized specs, copy, prompt, judge, key and refusal - tests: 27, 34, 29, 85

**Files:**
- Create: `tickets/<name>/final-spec.md` for all 15 (written by Fable at high effort, one session per ticket, each on a copy with the reference solution only)
- Modify: `ModelBench/Copies/Ticket.cs`, `Copies/ReviewCases.cs`, `Running/RunKey.cs`, `Running/ReviewTest.cs`, `Running/ChainReview.cs` (commit message `The spec`), `Running/ReviewCall.cs`, `CommandLine.ReviewTest.cs`, `Judging/CleanFindingChecks.cs`, `judge-clean-findings.md`
- Test: new `ModelBench.Tests/FinalSpecTests.cs`; `Mocks/MockRepository.cs` writes a `final-spec.md` with a marker the approved spec does not have
- Existing tests: `ReviewTestTests*.cs`, `SpecReviewTestTests*.cs`, `CleanFindingChecksTests*.cs`

**Interfaces:**
- Produces: `string Ticket.FinalSpecFile`, `Ticket Ticket.ShowingFinalSpec()`, `static void Ticket.ThrowIfFinalSpecMissing(IEnumerable<Ticket>)`

- [ ] **Step 1: Add the 15 files and have a fresh reviewer (sonnet, high) check each against `reference.diff` and both planted diffs**: it states nothing the reference does not meet, and nothing that permits a planted defect (criterion 27)
- [ ] **Step 2: Write the failing tests**
  - `Assert_every_ticket_has_a_finalized_spec_that_keeps_the_approved_criteria`, over the real tickets
  - `Assert_each_case_of_the_review_test_shows_the_finalized_spec`: with skills, the `specs/<KEY>/spec.md` of all three cases (clean and two planted) is the text of `final-spec.md`.
  - `Assert_a_review_without_skills_gets_the_finalized_spec_in_its_prompt_and_copy`: same three cases through the fallback.
  - `Assert_a_finalized_spec_with_CRLF_line_ends_reaches_the_reviewer_with_LF`: the copy with skills.
  - `Assert_no_writer_session_can_read_the_finalized_spec` and its two siblings for spec reviewers and spec writers: writing run with and without skills, spec test, spec review test, `--reference-spec`: neither prompt nor any file or git object of the copy and its `origin` holds the marker.
  - `Assert_a_changed_finalized_spec_outdates_a_review_of_code_and_not_of_a_spec`.
  - `Assert_the_review_test_refuses_a_ticket_without_a_finalized_spec`: exit code of a refusal, message names the ticket and `final-spec.md`, no session.
  - `Assert_the_judge_of_a_clean_code_case_gets_the_finalized_spec`; the judge of a clean spec case gets the approved one.
- [ ] **Step 3: Run them, expect failure**: `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*FinalSpecTests'`
- [ ] **Step 4: Implement** as Design says
- [ ] **Step 5: Run the class and the existing ones, expect PASS**

### Task 2: `--reference` stores the finalized spec

**Slice:** reference - tests: 13, 85

**Files:**
- Create: `ModelBench/Authoring/FinalSpec.cs`
- Modify: `ModelBench/Authoring/Reference.cs`
- Test: `ModelBench.Tests/ReferenceTests.cs`, `Mocks/MockReference.cs` (its solver finalizes the spec of its copy)
- Existing tests: `GuardHoleTests.cs`, `MinorFindingsTests.cs` (both use `MockReference`)

**Interfaces:**
- Produces: `static string FinalSpec.FindFault(string approved, string written)`; `record Accepted(string Diff, string FinalSpec)`

- [ ] **Step 1: Write the failing tests**
  - `Assert_an_accepted_reference_stores_the_finalized_spec_of_its_solving_run`
  - `Assert_a_solving_run_that_leaves_the_spec_unfinalized_stores_no_reference` (spec untouched; a `## Scope` section left): rejected, neither file stays.
  - `Assert_a_finalized_spec_that_loses_a_criterion_stores_no_reference`
  - `Assert_the_solving_session_never_gets_the_stored_finalized_spec`
- [ ] **Step 2: Run, expect failure** (`--filter-class '*ReferenceTests'`)
- [ ] **Step 3: Implement**
- [ ] **Step 4: Run, expect PASS**

### Task 3: The self-test and the docs

**Slice:** check and text - tests: 27, 85

**Files:**
- Modify: `ModelBench/Authoring/SelfTest.cs`, `README.md`, `docs/wiki/model-bench.md` (a link per finalized spec)
- Test: `SelfTestTests*.cs`

- [ ] **Step 1: Write the failing tests**: `Assert_the_self_test_refuses_review_cases_without_a_finalized_spec` and `..._with_a_bad_finalized_spec`
- [ ] **Step 2: Run, expect failure**
- [ ] **Step 3: Add the self-test check; write the docs**
- [ ] **Step 4: Run, expect PASS**; then `dotnet run --project tools/model-bench/ModelBench -- --self-test` for the 15 tickets, every line ready
