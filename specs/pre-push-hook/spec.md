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
- [ ] 10. Given a checkout that passes and has no NuGet advisory, when the check runs, then it prints at most 200 bytes.
- [ ] 11. Given a build error, when the check runs, then it fails and prints the error once, with file and line.
- [ ] 12. Given a failing test, when the check runs, then it fails and prints the test's name and message.
- [ ] 13. Given a package missing from or left over in a `packages.lock.json`, when the check runs, then it fails with a message.
- [ ] 14. Given a broken git hook or merge guard, when the check runs, also in CI, then it fails.

## Scope
In: `.githooks/check`, its test, this spec, `docs/wiki/testing.md`. Out: the workflow file (CI already calls the check).
Assumption: "broken hook" means its test, `.githooks/test-pre-push.sh` or `.claude/hooks/test-block-merge.sh`, fails.
`.githooks/test-check.sh` runs a copy of the check in a temporary git repo, with a mock `dotnet` on `PATH` and mock hook tests. It covers what the check does with each result; what the real `dotnet` prints is also seen by hand with one planted fault each.

## Design
`check` stays a `set -e` shell script. Restore: `-v q`. Lock files: `git diff --name-only --exit-code`, plus a line saying what to do. Build: `dotnet msbuild -p:Configuration=Release -v:q -nologo -clp:ErrorsOnly` (`dotnet build` adds a summary of its own). Tests: output kept and printed only when `dotnet test` fails. `DOTNET_NOLOGO=1` drops the first-run banner in CI. The two hook tests and `test-check.sh` run first, as they take seconds.

## Slices
1. Quiet restore, build and tests, with `test-check.sh` - tests: criteria 10 to 13.
2. Run the hook tests - tests: criterion 14. `testing.md`.
