# Review and proof comments: layouts

Two PR comments are required: the review result (after a clean final, combined or fix pass) and Proof of testing (for the last commit). `tools/pr-status` finds them by text, so keep the marked words: **review** and a table whose first column is headed `#`, and **Proof of testing**. Both name the commit by its first 7 characters.

The reader is a person who decides whether to merge. Plain words, short cells, long detail inside `<details>`. Write "none" for an empty section; do not drop it. The example values below are made up.

## Review result

In this order:

1. First line: `**Review** on <7-character commit>`
2. Verdict: **Clean** or **Not clean**, with the open count in a few words
3. **Findings**: severity, where, what, status (`fixed` or `open`)
4. **Branches and loops** added by the change: where, what, verdict (kept with reason, or a finding)
5. **Acceptance criteria**: `#`, result (`proven`, `not proven`, or `waiting for you`), short evidence
6. **Passes**: one line, e.g. `code, then fix; 3 findings, 2 fixed, 1 open`
7. **Not checked**: short bullets
8. `<details>` with the full reviewer text, if it is long

Filled example:

```markdown
**Review** on `1a2b3c4`

Verdict: **Clean**, 1 open finding (Minor).

**Findings**

| Severity | Where | What | Status |
|---|---|---|---|
| Important | `Billing/Invoice.cs:42` | Tax added twice on zero-rate lines | fixed |
| Minor | `Billing/Invoice.cs:58` | Name of helper unclear | open |

**Branches and loops**

| Where | What | Verdict |
|---|---|---|
| `Billing/Invoice.cs:42` | `if` skips zero-rate lines | kept: tax is zero there |
| `Billing/Invoice.cs:51` | `foreach` over lines | kept: one total per line |
| `Tests/InvoiceTests.cs:20` | `foreach` over sample rates | finding 1: test method has no reason to loop |

**Acceptance criteria**

| # | Result | Evidence |
|---|---|---|
| 1 | proven | `Total_adds_tax` passes |
| 2 | proven | `Zero_rate_has_no_tax` passes |
| 3 | waiting for you | Real bank export not available here |

**Passes:** code, then fix; 3 findings, 2 fixed, 1 open.

**Not checked**
- Printed layout: no printer here.

<details><summary>Full reviewer text</summary>

(Long reviewer output goes here.)

</details>
```

## Proof of testing

In this order:

1. First line: `**Proof of testing** for <7-character commit>`
2. Verdict: **proven**, **partly** or **failed**, with a few words
3. Table: **What was run** and **Result** (literal result)
4. **Not tested**: one bullet per step, each with who must do it
5. `<details>` with the logs, screenshots or GIFs ([pictures.md](../writing-pr-descriptions/pictures.md))

Also state the main commit merged in locally, if the branch is behind main.

Filled example:

```markdown
**Proof of testing** for `1a2b3c4`

Verdict: **partly**. Everything that can run here passed.

| What was run | Result |
|---|---|
| `sh .githooks/check` | passed |
| Broke `Invoice.Total` once | `Total_adds_tax` failed, then passed after restore |
| Built with main `9f8e7d6` merged in locally | passed |

**Not tested**
- Printing on the office printer: you

<details><summary>Logs</summary>

(Command output goes here.)

</details>
```
