# Docs check in the push Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A push that changed only the text of docs runs the tests that read docs, not the whole check.

**Architecture:** `passed-check.sh` writes and withdraws a second record next to the one per tree, named by everything but the text of docs. The hook picks the check to run from the two records.

**Tech Stack:** POSIX `sh`, git, `dotnet test`

**Spec:** specs/pre-push-hook/spec.md

## Global Constraints

- Shell: `.claude/skills/coding-guidelines/clean-shell.md`; shellcheck finds nothing.
- `.githooks/check` and its calls of `passed-check.sh start` and `record` stay as they are; `start` still prints one line.
- The refusal texts of `.githooks/pre-push` stay.

## Review Focus

- A doc with a space in its path, such as `tools/a docs/b.md`: not a doc. Test in Task 1, step 1.
- A doc deleted or renamed: whole check, because a Python test asks whether a skill folder exists. Test in Task 1, step 1.
- `origin/main` moved with code: whole check. Test in Task 1, step 1.
- A failing docs test: refused, and refused again on a second push. Test in Task 1, step 1.

---

### Task 1: The hook runs only the docs tests when only the text of docs changed

**Files:**
- Create: `.githooks/check-docs.sh`
- Modify: `.githooks/passed-check.sh`, `.githooks/pre-push`, `.claude/skills/writing-code-well/SKILL.md` ("The full check")
- Test: `.githooks/test-pre-push.sh`, `.githooks/test-check.sh`

**Interfaces:**
- `passed-check.sh start` also deletes the code record, `record <name>` also writes it, under the same conditions as today.
- `passed-check.sh find-code`: exit 0 if the code record of HEAD exists, else 1. Prints nothing.
- Code record name: `code-<git hash-object of the list>`. The list is `git -c core.quotePath=false ls-tree -r HEAD`; lines of regular files that are docs lose their object id and keep mode and path.
- `sh .githooks/check-docs.sh`: `dotnet restore --locked-mode` and `dotnet test -c Release` for `tests/Starter.Tests` only.

- [ ] **Step 1: Failing hook tests** in `test-pre-push.sh`. A mock `check-docs.sh` writes one line to `$DOCS_LOG` and fails if `broken-doc` is in `docs/a.md`. Helper `expect_docs_check <pass|refuse> <name> <refs>`: no line in `$CHECK_LOG`, one in `$DOCS_LOG`, output says `only the docs tests`. Cases, after a pass of a commit that has `docs/a.md`:
  - other text in `docs/a.md`, `docs/ü.md`, `.claude/skills/x/SKILL.md`, `specs/x/spec.md` and `README.md`: docs check (34)
  - that commit again to a second ref: docs check again (36)
  - the same after `origin/main` moved with text in docs only: docs check (34)
  - `broken-doc` in `docs/a.md`, pushed twice: refused twice by the docs check (34, 36)
  - a conflict marker in `docs/a.md`: refused (34)
  - text in a doc and in `a.txt`: check (35)
  - a doc added, deleted, renamed; `tools/a docs/b.md` changed: check each (35)
  - `check-docs.sh` removed, after a pass of that: check (35)
  - `origin/main` moved with code: check (35)
- [ ] **Step 2: Failing check tests** in `test-check.sh`: `expect_recorded` and `expect_not_recorded` already cover the folder; assert in `expect_recorded` that a `code-*` record is there too, and that a failed check of a commit that differs from a passed one only in a doc leaves no `code-*` record (36). `check-docs.sh` with the mock `dotnet`: it restores with `--locked-mode` and tests, both for `tests/Starter.Tests` only, writes no record, and is refused when the restore or a test fails (34, 36).
- [ ] **Step 3: Run both test scripts, see the new cases fail**

Run: `sh .githooks/test-pre-push.sh; sh .githooks/test-check.sh`
Expected: `FAIL` lines, exit 1

- [ ] **Step 4: Implement** as "Interfaces" says. In `pre-push`, a function `choose_check` prints the script to run and says on stderr when it is the docs one; `check_commit` runs what it prints, with today's refusal text. It asks for `check-docs.sh` in the tree before it calls `find-code`.
- [ ] **Step 5: Run both test scripts, see them pass**, then `sh .githooks/check-shell.sh`, and `sh .githooks/check-docs.sh` once for real.
- [ ] **Step 6: writing-code-well**, "The full check", one new line: a push that says `running only the docs tests` counts as the passing result, all other files passed the whole check before, and the Proof of testing names `sh .githooks/check-docs.sh` and quotes that line (37).
- [ ] **Step 7: Commit** `SFGR-518: A push that changed only the text of docs runs only the docs tests`

The other skill texts are no code: they follow the brief of SFGR-518 and get their own commit.
