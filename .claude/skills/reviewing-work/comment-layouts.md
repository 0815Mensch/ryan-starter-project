# Review and proof comments: layouts

Two PR comments are required: the review result (after a clean final, combined, docs or fix pass) and Proof of testing (for the last commit).

- A change under the exact-text rule ("Docs changes") needs only Proof of testing.
- `tools/pr-status` finds them by text: the review comment has the word **review** and a table whose first column is headed `#`; the proof comment has **Proof of testing**.
- Both name the commit by its first 7 characters.
- Keep those words.

The reader is a person who decides whether to merge. Plain words, short cells, long detail inside `<details>`. In the first review comment and in the proof, write "none" for an empty section; do not drop it. The example values are made up.

## Review result

In this order:

1. First line: `**Review** on <7-character commit>`
2. Verdict: **Clean** or **Not clean**, with the open count in a few words
3. **Findings**: `#`, severity, where, what, status (`fixed` or `open`)
4. **Branches and loops**: every `if` and loop the change adds, test methods and helpers included (rows from the code or combined pass and any fix pass; a final pass takes them from those): where, what, verdict (kept with reason, or the finding number). A docs change leaves this section out
5. **Acceptance criteria**: `#`, result (`proven`, `not proven`, or `waiting for you`), short evidence
6. **Passes**: one line, e.g. `code, then fix; 3 findings, 2 fixed, 1 open`
7. **Not checked**: short bullets, also for what the reviewer set aside

The reviewer's full text is not added: these sections hold it.

Filled example:

```markdown
**Review** on `1a2b3c4`

Verdict: **Clean**, 0 open.

**Findings**

| # | Severity | Where | What | Status |
|---|---|---|---|---|
| 1 | Important | `Billing/Invoice.cs:42` | Tax added twice on zero-rate lines | fixed |
| 2 | Important | `Tests/InvoiceTests.cs:20` | Test loops over sample rates with no reason | fixed |
| 3 | Minor | `Billing/Invoice.cs:58` | Name of helper unclear | fixed |

**Branches and loops**

| Where | What | Verdict |
|---|---|---|
| `Billing/Invoice.cs:42` | `if` skips zero-rate lines | kept: tax is zero there |
| `Billing/Invoice.cs:51` | `foreach` over lines | kept: one total per line |
| `Tests/InvoiceTests.cs:20` | `foreach` over sample rates | finding 2: no reason to loop |

**Acceptance criteria**

| # | Result | Evidence |
|---|---|---|
| 1 | proven | `Total_adds_tax` passes |
| 2 | proven | `Zero_rate_has_no_tax` passes |
| 3 | waiting for you | Real bank export not available here |

**Passes:** code, then fix; 3 findings, 3 fixed.

**Not checked**
- Printed layout: no printer here.
```

## Later review results

Once a review comment is on the PR, a later one (after a `fix` pass, or after a merge of main that needs none) holds only what changed:

- first line `**Review** on <new commit>, changes since <commit of the comment before>`, then the verdict
- in each table only the new and changed rows, numbered as before (a row that no longer applies says so); rows not shown stand
- **Passes** and **Not checked** only for what is new; a section with nothing new is left out
- the acceptance criteria table always keeps its head, also with no row: without a table headed `#`, `tools/pr-status` does not count the comment

```markdown
**Review** on `5d6e7f8`, changes since `1a2b3c4`

Verdict: **Clean**, 0 open.

**Acceptance criteria**

| # | Result | Evidence |
|---|---|---|
```

## Proof of testing

In this order:

1. First line: `**Proof of testing** for <7-character commit>`
2. Verdict: **proven**, **partly** or **not proven**, with a few words
3. Table: **What was run** and **Result** (literal result). For a branch behind main, the full check's push row is that row: it names the `origin/main` SHA (writing-code-well, "The full check"). Where the hook did not run the check for that push, such a branch gets one row with the result with main merged in locally, naming that main commit
4. **CI**: one line with the state of CI on this commit when the comment is posted: a run, `[skip ci]`, or not waited for (reviewing-work, "Who waits for CI"). It is not a criterion of the proof
5. **Subagents**: for each subagent this session started, its work, model and total tokens as the Agent tool's result shows them; `not shown` in place of each figure that result does not show, or `none` if it started none. Then, either way, `Cost:` with the `subagents:` and `session:` lines of `dotnet run tools/subagent-cost/SubagentCost.cs` (Claude Code only). Nothing is estimated, and no subagent or other extra call is made only for these figures
6. **Not tested**: one bullet per step, each with who must do it (writing-pr-descriptions, "How to test", for steps a person runs)
7. `<details>` with the logs

Rules behind it:

- **proven**: all of it was run. **partly**: everything that can run here passed, and only the named steps that cannot run here are left. **not proven**: anything that can run here failed or was not run.
- Run here: scripts, the program itself, edge cases, each with its literal result. The push row covers the build and the tests: no second run for a row of their own. CI alone is not enough. For a docs change the push row is the whole proof.
- In `0815Mensch/ryan-starter-project` only: tests the push left to CI (writing-code-well, "The full check") do not lower the verdict and are not listed as not tested. The push row quotes the `Left to CI:` line, and the **CI** line says that CI green on this commit is their proof.

Filled example:

```markdown
**Proof of testing** for `1a2b3c4`

Verdict: **partly**. Everything that can run here passed.

| What was run | Result |
|---|---|
| `sh .githooks/check` (pre-push, `origin/main` `9f8e7d6` merged in) | passed, push exit 0 |
| Broke `Invoice.Total` once | `Total_adds_tax` failed, then passed after restore |

**CI**: not waited for

**Subagents**: none. Cost: `subagents: $0.0000`, `session: $1.2345`

**Not tested**
- Printing on the office printer: you

<details><summary>Logs</summary>

(Command output goes here.)

</details>
```
