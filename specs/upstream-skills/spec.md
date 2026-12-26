# upstream-skills

## Description
Skills copied from superpowers no longer update themselves. A monthly check says when upstream changed one of the copied sources since the version last reviewed, so the copies do not fall behind unnoticed.

## Acceptance criteria

### The check
- [x] 4. It watches `skills/brainstorming`, `skills/systematic-debugging`, `skills/writing-plans` and `skills/requesting-code-review/code-reviewer.md` on the default branch of superpowers, since commit 522986d (7.1.0) or whichever was last reviewed.
- [x] 1. Given no change to a watched path since the reviewed commit, then `sh .github/check-superpowers.sh` says the copies are up to date and exits with 0, also when upstream changed other files.
- [x] 2. Given a watched file changed, added, removed or renamed, then it lists those files and the upstream commit, links the comparison, says to review them and then set the recorded commit, and exits with 1.
- [x] 3. Given upstream cannot be read or lacks the reviewed commit, then it exits with a code other than 0 and does not say up to date.

### When it runs
- [ ] 5. A workflow runs it monthly and on demand, with read-only permissions, and not on pushes or pull requests.
