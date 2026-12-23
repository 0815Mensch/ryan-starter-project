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
