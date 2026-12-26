# upstream-skills

## Description
Skills copied from superpowers no longer update themselves. A monthly check says when upstream changed one of the copied sources since the version last reviewed.

## Scope
In: a shell script that records the reviewed commit and compares it with upstream, a monthly and manually started workflow, tests, docs.
Out: copying changes over, checking on every push or pull request (upstream changes have nothing to do with a commit here and would turn unrelated pull requests red).
Assumptions: upstream's default branch carries the releases. A failed run is enough notice (GitHub mails whoever last changed the schedule). GitHub turns schedules off in a public repository without activity for 60 days, which is accepted. The repository is public, so the run costs no Actions minutes.

## Acceptance criteria
- [ ] 1. Given no change to a watched path since the reviewed commit, when the check runs, then it prints that the copies are up to date and exits with 0, also when upstream changed other files.
- [ ] 2. Given a watched path changed, added, removed or renamed since the reviewed commit, when the check runs, then it lists those files and the upstream commit, links the comparison, says to review them and then set the recorded commit, and exits with 1.
- [ ] 3. Given upstream cannot be read or lacks the reviewed commit, when the check runs, then it exits with a code other than 0 and never says up to date.
- [ ] 4. The watched paths are `skills/brainstorming`, `skills/systematic-debugging`, `skills/writing-plans` and `skills/requesting-code-review/code-reviewer.md`; the recorded commit is 522986d (7.1.0).
- [ ] 5. A workflow runs the check monthly and on demand, with read-only permissions, and not on pushes or pull requests.

## Design
`sh .github/check-superpowers.sh [repository [commit]]`; both default to the upstream repository and the recorded commit, tests pass a local repository. It clones bare without file contents (`--filter=blob:none`) into a temporary folder and runs `git diff --name-only --no-renames <commit> HEAD -- <paths>`. No secret. Workflow `.github/workflows/upstream-skills.yml`. `.gitattributes` keeps `.github/*.sh` at LF.

## Slices
1. Script, workflow, tests and docs - tests: criteria 1 to 4; 5 is checked by review, and by one manual run after the merge.
