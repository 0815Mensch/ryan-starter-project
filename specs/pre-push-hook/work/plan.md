# Merge guard Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The merge guard lets harmless reads through and still refuses every merge it refuses today.

**Architecture:** `sed` removes the harmless parts of the hook's JSON, then `grep` searches the rest with the unchanged word list. Anything unexpected ends in `exit 2`.

**Tech Stack:** POSIX `sh`, `sed -E`, `grep -E`. No `jq`: a PC may not have it.

**Spec:** `specs/pre-push-hook/spec.md`, criteria 17 to 21

## Global Constraints

- The word list stays exactly: `gh .*\bpr\b.*merge|pulls/[^/]*/merge|/merges|mergePullRequest|merge_pull_request|auto_?merge`, searched without regard to capitals.
- A refusal is `exit 2` with a message on stderr. `exit 1` would let the call through.
- Only `.claude/hooks/block-merge.sh`, its test and this spec folder change. `sh .githooks/check` prints at most 200 bytes when green.
- `clean-shell.md` applies to both files as a whole.

## Review Focus

- A read and a merge in one command, also over two lines (`\n` in the JSON): refused.
- A field name that is the start of another word (`mergeable_all`), or a label `mergeable`: refused.
- Several fields in one list, with the merge field first, in the middle or last: allowed.
- A command that contains the text `"cwd":"..."` with a merge in it: refused, its quotes are escaped.
- The folder is harmless but the command merges: refused.

### Task 1: The guard ignores the harmless parts

**Files:**
- Modify: `.claude/hooks/block-merge.sh`
- Test: `.claude/hooks/test-block-merge.sh`

**Interfaces:**
- Consumes: the hook's JSON on stdin, `CLAUDE_CODE_REMOTE_SESSION_ID`, `MERGE_COORDINATOR_SESSION`
- Produces: exit status 0 (let through) or 2 (refused)

- [ ] **Step 1: Write the failing tests.** All old cases stay. Helpers: `write_bash_call <command>` (prints the JSON), `expect_allowed <sentence> <json>` and `expect_refused <sentence> <json> [<message>]`. The sentence says what is checked and is printed on a failure with the expected and the real status. `expect_refused` also needs `<message>` on stderr, by default `only the session in MERGE_COORDINATOR_SESSION`. Both read the coordinator from the variable `coordinator_session`, which is set before the calls. New cases, commands as in JSON:

Allowed (0):
```
gh pr view 5 --json mergeable
gh pr view 5 --json number,mergeStateStatus,title --jq .mergeStateStatus
gh pr view 5 --json=mergedAt,mergedBy,mergeCommit
gh pr view 5 --json autoMergeRequest,potentialMergeCommit
gh pr view 5 --json \"number,mergeable\"
gh pr view 5 --json 'mergeable'
gh pr list --search is:merged
gh pr list --search \"is:merged author:x\"
gh pr list --state merged
gh pr list --state=merged
```
and `ls` with `"cwd":"/x/merges"` and `"transcript_path":"/gh pr merge/t.jsonl"`; and `ls` with both session variables unset, and with only `MERGE_COORDINATOR_SESSION` unset.

Refused (2):
```
gh pr view 5 --json mergeable && gh pr merge 5
gh pr view 5 --json mergeable\ngh pr merge 5
gh pr list --search is:merged; gh api -X PUT repos/o/r/pulls/5/merge
gh pr merge 5 --subject is:merged
gh pr edit 5 --add-label mergeable
gh pr edit 5 --add-label merged
gh pr view 5 --json mergeable_all
gh pr list -s merged
ls /x/merges
echo \"cwd\":\"gh pr merge 5\"
```
and `gh pr merge 5` with `"cwd":"/x/merges"`; and `dotnet test` with a mock `grep` in front of `PATH` that exits 2, and the same with a mock `sed`, both with the message `the merge guard cannot search this call`. With only `MERGE_COORDINATOR_SESSION` unset, and with both session variables unset, `gh pr merge 5` is refused too.

- [ ] **Step 2: Run it.** `sh .claude/hooks/test-block-merge.sh`. Expected: FAIL for each new allowed case, except the two `ls` cases with unset variables, and for the broken `grep` and `sed`; the other refused cases pass already.

- [ ] **Step 3: Implement.** Three `sed` expressions remove the first `cwd`, `transcript_path` and `description` value each, without `g`: a second key of that name belongs to the tool's input. Four more, with `g`, replace `\bis:merged\b`, `--state[ =]merged\b`, a `--json` list that holds a field (`--json[ =](\\"|')?([A-Za-z]+,)*(<fields>)(,[A-Za-z]+)*\b`) and `\.(<fields>)\b` by a space. `grep` status 0 refuses, 1 lets through, anything else refuses with `Refused: the merge guard cannot search this call.` The script starts with `set -eu` and reads both session variables with an empty default (`${NAME:-}`). An empty session ID is never the coordinating one.

- [ ] **Step 4: Run it.** Expected: `all pass`. Then `sh .githooks/check`. Expected: status 0.

- [ ] **Step 5: Compare old and new guard** on generated commands (throwaway, not committed): every call that only the new one lets through is a read of criterion 18 or 19.

- [ ] **Step 6: Commit** `SFGR-426: The merge guard lets commands that only read through`
