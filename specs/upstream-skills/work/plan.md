# Upstream skills check Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A monthly check that says when superpowers changed a copied skill source.

**Architecture:** A shell script holds the reviewed commit and watched paths and diffs them against a fresh bare clone of upstream. A workflow runs it on a schedule and by hand.

**Tech Stack:** sh, git, GitHub Actions, xUnit v3.

**Spec:** specs/upstream-skills/spec.md

## Global Constraints
- Reviewed commit `522986dabe61efd8bee711a6ffe30df679cf6195` (7.1.0); repository `https://github.com/obra/superpowers`.
- Read-only permissions, no secret, actions pinned by SHA, no push or pull_request trigger.
- Public repository: nothing private, no ticket links.

## Review Focus
- A file outside the watched paths changes: exit 0.
- A watched file is deleted or renamed: listed, exit 1.
- Upstream unreachable: non-zero, no "up to date".
- Reviewed commit gone after a history rewrite: non-zero, no "up to date".
- CRLF checkout on Windows: script stays LF.

---

### Task 1: Check, workflow, tests, docs

**Files:**
- Create: `.github/check-superpowers.sh`, `.github/workflows/upstream-skills.yml`, `tests/Starter.Tests/CheckSuperpowersTests.cs`
- Modify: `.gitattributes`, `docs/wiki/testing.md`, `docs/wiki/specs.md`

**Interfaces:**
- Produces: `sh .github/check-superpowers.sh [repository [commit]]`

- [ ] Write `CheckSuperpowersTests.cs`: a temporary local git repository as upstream, holding `skills/brainstorming/SKILL.md`, `skills/systematic-debugging/SKILL.md`, `skills/writing-plans/SKILL.md`, `skills/requesting-code-review/code-reviewer.md`; run the script with `sh` through `ProgramRun.Start`; skip on Windows as `CheckOpenPrsTests` does. Tests:
  - `Assert_the_copies_are_up_to_date_when_only_other_files_changed`: commit `README.md` after the reviewed commit; exit 0, output contains `up to date`.
  - `Assert_a_changed_watched_file_is_listed` (theory over the four paths): exit 1, output contains the path, the new commit, `/compare/`, `Review these changes`, `set reviewed`.
  - `Assert_an_added_removed_or_renamed_file_is_listed`: theory with `git rm`, `git mv`, a new file in `skills/writing-plans/`; exit 1, paths listed.
  - `Assert_an_unreadable_upstream_is_not_up_to_date`: missing folder; exit not 0, no `up to date`, `Errors` contains `does not exist`.
  - `Assert_a_missing_reviewed_commit_is_not_up_to_date`: commit of forty `1`; exit not 0, no `up to date`, `Errors` contains `bad object`.
- [ ] Run `dotnet test`: the new tests fail because the script is missing.
- [ ] Write the script:

```sh
#!/bin/sh
set -eu
repository=${1:-https://github.com/obra/superpowers}
reviewed=${2:-522986dabe61efd8bee711a6ffe30df679cf6195}

clone=$(mktemp -d)
trap 'rm -rf "$clone"' EXIT
git clone -q --bare --filter=blob:none "$repository" "$clone"
latest=$(git -C "$clone" rev-parse HEAD)
changed=$(git -C "$clone" diff --name-only --no-renames "$reviewed" "$latest" -- \
    skills/brainstorming \
    skills/systematic-debugging \
    skills/writing-plans \
    skills/requesting-code-review/code-reviewer.md)

if [ -z "$changed" ]; then
    echo "The copied skills are up to date with $latest."
    exit 0
fi
printf 'superpowers changed since %s, now at %s:\n%s\n' "$reviewed" "$latest" "$changed"
echo "Compare: $repository/compare/$reviewed...$latest"
echo "Review these changes, bring over what is worth it, then set reviewed in .github/check-superpowers.sh to $latest."
exit 1
```

- [ ] Add `.github/*.sh text eol=lf` to `.gitattributes`.
- [ ] Write the workflow: name `Upstream skills`; `on: schedule: cron '17 6 1 * *'` and `workflow_dispatch`; `permissions: contents: read`; one job on `ubuntu-24.04`, `timeout-minutes: 5`, checkout with the SHA `ci.yml` uses, `run: sh .github/check-superpowers.sh`.
- [ ] Docs: a row in the `docs/wiki/testing.md` table (monthly, by hand too, schedule off after 60 days without activity, update `reviewed` after review) and a row in `docs/wiki/specs.md`.
- [ ] Run `sh .githooks/check`, then `sh .github/check-superpowers.sh` against the real upstream: `up to date`, exit 0.
- [ ] Run `git check-attr eol .github/check-superpowers.sh`: `eol: lf`.
- [ ] Criterion 5: review the workflow file before the merge. GitHub offers the manual run only once the file is on main, so box 5 stays open, named in the PR, until it is started after the merge (`gh workflow run upstream-skills.yml` or the Actions tab).
- [ ] Commit `SFGR-311 Check monthly whether superpowers changed the copied skills`.
