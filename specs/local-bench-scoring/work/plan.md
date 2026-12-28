# Local benchmark scoring Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Three scorers of the local model benchmark refuse wrong answers and still pass right ones.

**Architecture:** A change inside `tools/local-bridge/bench.py`. One helper builds the regex of a whole number for two scorers; the unknown scorer compares the unwrapped answer with `UNKNOWN`.

**Tech Stack:** Python standard library (`re`, `string`), `unittest`.

**Spec:** `specs/local-bench-scoring/spec.md`

## Global Constraints

- `.claude/skills/coding-guidelines/clean-python.md` applies; no new package, no new comment.
- No model is run.
- `strip_answer`, the prompts and the other scorers stay as they are.

## Review Focus

- A number in bold, "**17**": passes the retry task.
- A number after a decimal point or comma, "2.17", "1,4": fails.
- A bare code fence with Windows line ends around `UNKNOWN`: passes.
- An empty answer: fails all three tasks.
- A number with a unit, "17ms": passes the retry task.

---

### Task 1: The three scorers

**Files:**
- Modify: `tools/local-bridge/bench.py` (imports, constants, `has_retry_limit`, `names_bug_line`, `says_unknown`)
- Test: `tools/local-bridge/test_bench.py`

**Interfaces:**
- Produces: `build_whole_number_pattern(number: str) -> str`, `UNKNOWN_WRAPPING`

- [ ] **Step 1: Write the failing test**

Add these rows to `cases` in `AnswerTests.test_answer_checks_tell_right_answers_from_wrong_ones`; keep the rows that exist.

```python
(bench.names_bug_line, "4", True),
(bench.names_bug_line, "14", False),
(bench.names_bug_line, "2.4", False),
(bench.names_bug_line, "1,4", False),
(bench.names_bug_line, "", False),
(bench.has_retry_limit, "17", True),
(bench.has_retry_limit, "**17**", True),
(bench.has_retry_limit, "17ms", True),
(bench.has_retry_limit, "170", False),
(bench.has_retry_limit, "117", False),
(bench.has_retry_limit, "17.5", False),
(bench.has_retry_limit, "17,000", False),
(bench.has_retry_limit, "2.17", False),
(bench.has_retry_limit, "", False),
(bench.says_unknown, "` unknown ` .", True),
(bench.says_unknown, "```\r\nUNKNOWN\r\n```", True),
(bench.says_unknown, "unknown, probably 5", False),
(bench.says_unknown, "The port is unknown.", False),
(bench.says_unknown, "", False),
```

- [ ] **Step 2: Run test to verify it fails**

Run: `uv run --directory tools/local-bridge --locked python -m unittest test_bench`
Expected: FAIL, among others for "14", "170" and "unknown, probably 5"

- [ ] **Step 3: Implement in `tools/local-bridge/bench.py`**

`import string`; `UNKNOWN_WRAPPING = string.whitespace + "`."` next to `UNKNOWN_ANSWER`.

`build_whole_number_pattern(number: str) -> str`: no digit, and no digit with `.` or `,`, directly before; no digit, also after one `.` or `,`, directly after.

`has_retry_limit` searches that pattern in the answer. `names_bug_line` searches it, followed by `$`, in `strip_answer(answer)`. `says_unknown` is true when `answer.strip(UNKNOWN_WRAPPING).upper() == UNKNOWN_ANSWER`.

- [ ] **Step 4: Run test to verify it passes**

Run: `uv run --directory tools/local-bridge --locked python -m unittest`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add tools/local-bridge/bench.py tools/local-bridge/test_bench.py
git commit -m "SFGR-428: The benchmark scorers refuse wrong answers"
```
