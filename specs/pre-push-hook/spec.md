# pre-push-hook

## Description
A push that does not build fails in CI and costs minutes. A git pre-push hook finds that out before the push. The merge guard, a Claude Code hook, refuses a merge of a pull request by any session but the coordinating one. It guards against mistakes, not against intent.

## Acceptance criteria
- [x] 1. Given a commit that builds and passes its tests once merged with the current `origin/main` (fetched by the hook), when it is pushed, then the push goes through. It runs the same check as CI.
- [x] 2. Given a commit whose build or tests fail after that merge, when it is pushed, then the push is refused.
- [x] 3. Given a commit that conflicts with `origin/main`, or that has a `<<<<<<<`, `|||||||` or `>>>>>>>` conflict marker line, when it is pushed, then the push is refused and the file is named.
- [x] 4. Given `origin/main` cannot be fetched, when a commit is pushed, then the push is refused.
- [x] 9. Given a remote without a `main` branch yet, when a commit is pushed, then it is built and tested as it is.
- [x] 5. Deleting a branch, or pushing a commit without `global.json` (pictures only), builds nothing and goes through.
- [x] 6. Uncommitted files and the checkout are neither tested nor changed.
- [x] 7. After `./install.sh`, and at the start of a Claude cloud session in this repo, the hook is in git's hooks folder, so it also checks pushes of branches that do not have it yet.
- [x] 15. Given another pre-push hook is already in git's hooks folder, when ours is installed, then the other one is kept as `pre-push.old` and a message says so, and that it no longer runs. If `pre-push.old` exists too, nothing is changed and the install fails with a message.
- [x] 16. Given our hook, also an older version of it, is already in git's hooks folder, when ours is installed, then it is replaced and no copy is kept, and an existing `pre-push.old` stays unchanged. A hook is ours if it has the refusal line of `.githooks/pre-push`, so later versions keep that line.
- [x] 8. The skills say that a push goes through the hook and `--no-verify` is not used.

### The check

- [x] 10. Given a checkout that passes and has no NuGet advisory, when the check runs, then it prints at most 200 bytes.
- [x] 11. Given a build error, when the check runs, then it fails and prints the error once, with file and line.
- [x] 12. Given a failing test, when the check runs, then it fails and prints the test's name and message.
- [x] 13. Given a package missing from or left over in a `packages.lock.json`, when the check runs, then it fails with a message.
- [x] 14. Given a broken git hook or merge guard, when the check runs, also in CI, then it fails.

### The merge guard

A session is the coordinating one if its ID is in `MERGE_COORDINATOR_SESSION`.

- [ ] 17. Apart from what 18 and 19 let through: given another session, when a command or tool call holds the words of a merge (`gh ... pr ... merge`, `pulls/<n>/merge`, `/merges`, `mergePullRequest`, `merge_pull_request`, `automerge` or `auto_merge`), then it is refused with a message, also when the same command holds words that criterion 18 lets through.
- [ ] 18. Given a command whose only words of a merge are a read of what is merged or can be, when it runs, then it goes through. Such reads are `is:merged`, `--state merged` or `--state=merged`, and the `gh` fields `mergeable`, `mergeStateStatus`, `mergedAt`, `mergedBy`, `mergeCommit`, `potentialMergeCommit` and `autoMergeRequest`, in a `--json` list or after a dot as in `--jq .mergeable`. The same words anywhere else, such as in a label or after `-s`, are refused as before.
- [ ] 19. Given the words of a merge only in the session's folder, its transcript path or the description of the command, when a command runs, then it goes through. In doubt it is refused: a path inside the command itself still counts.
- [ ] 20. Given the coordinating session, when it merges, then the guard lets it.
- [ ] 21. Given the guard cannot search the call, when a command runs, then it is refused with a message.

## Scope
In: `.claude/hooks/block-merge.sh` and its test. Out: which tools the hook is called for (`.claude/settings.json`), and merges that nothing refuses today.
Assumption: the guard's criteria live in this spec, because criterion 14 already covers the guard here.

## Design
The guard removes the harmless parts from the hook's JSON with `sed`, then searches the rest for the same words as today. The list of merge words does not change, so a call can only pass newly because of a removed part.
- Removed as whole JSON values, the first of each: `cwd`, `transcript_path`, `description`. Quotes inside a command are escaped in JSON, so text in a command cannot look like such a key.
- Removed as words, all of them, in capitals exactly as `gh` writes them: the reads of criterion 18. Each is replaced by a space, so that its neighbours do not join.
- A `sed` or `grep` that fails refuses the call; today it lets it through.

## Slices
1. The guard ignores the harmless parts - tests: 17 to 21 in `.claude/hooks/test-block-merge.sh`
