# pre-push-hook

## Description
A push that does not build fails in CI and costs minutes. A git pre-push hook finds that out before the push.

## Acceptance criteria
- [x] 1. Given a commit that builds and passes its tests once merged with the current `origin/main` (fetched by the hook), when it is pushed, then the push goes through. It runs the same check as CI.
- [x] 2. Given a commit whose build or tests fail after that merge, when it is pushed, then the push is refused.
- [x] 3. Given a commit that conflicts with `origin/main`, or that has a `<<<<<<<`, `|||||||` or `>>>>>>>` conflict marker line, when it is pushed, then the push is refused and the file is named.
- [x] 4. Given `origin/main` cannot be fetched, when a commit is pushed, then the push is refused.
- [x] 9. Given a remote without a `main` branch yet, when a commit is pushed, then it is built and tested as it is.
- [x] 5. Deleting a branch, or pushing a commit without `global.json` (pictures only), builds nothing and goes through.
- [x] 6. Uncommitted files and the checkout are neither tested nor changed.
- [x] 7. After `./install.sh`, and at the start of a Claude cloud session in this repo, the hook is in git's hooks folder, so it also checks pushes of branches that do not have it yet.
- [x] 8. The skills say that a push goes through the hook and `--no-verify` is not used.
- [ ] 15. Given another pre-push hook is already in git's hooks folder, when ours is installed, then the other one is kept as `pre-push.old` and a message says so, and that it no longer runs. If `pre-push.old` exists too, nothing is changed and the install fails with a message.
- [ ] 16. Given our hook, also an older version of it, is already in git's hooks folder, when ours is installed, then it is replaced and no copy is kept, and an existing `pre-push.old` stays unchanged.

### The check

- [x] 10. Given a checkout that passes and has no NuGet advisory, when the check runs, then it prints at most 200 bytes.
- [x] 11. Given a build error, when the check runs, then it fails and prints the error once, with file and line.
- [x] 12. Given a failing test, when the check runs, then it fails and prints the test's name and message.
- [x] 13. Given a package missing from or left over in a `packages.lock.json`, when the check runs, then it fails with a message.
- [x] 14. Given a broken git hook or merge guard, when the check runs, also in CI, then it fails.


## Scope
In: `.githooks/install`, its tests in `.githooks/test-pre-push.sh`, criteria 15 and 16.

Out: `.githooks/pre-push`, `.githooks/check`, running the kept hook (it no longer runs, and the message says so).

Assumption: a hook is ours if it has the refusal line of `.githooks/pre-push`, which every version so far has and later ones keep.

## Design
Before copying, `install` looks at `pre-push` in git's hooks folder (`git rev-parse --git-path hooks`). If it exists without that exact line, held as a fixed text in `install`, it is moved to `pre-push.old`; if `pre-push.old` exists, `install` stops with exit status 1 first. Messages go to stderr.

## Slices
1. `install` keeps another hook - tests: 15, 16
