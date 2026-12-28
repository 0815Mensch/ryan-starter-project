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
- [x] 15. Given another pre-push hook is already in git's hooks folder, when ours is installed, then the other one is kept as `pre-push.old` and a message says so, and that it no longer runs. If `pre-push.old` exists too, nothing is changed and the install fails with a message.
- [x] 16. Given our hook, also an older version of it, is already in git's hooks folder, when ours is installed, then it is replaced and no copy is kept, and an existing `pre-push.old` stays unchanged. A hook is ours if it has the refusal line of `.githooks/pre-push`, so later versions keep that line.
- [x] 8. The skills say that a push goes through the hook and `--no-verify` is not used.

### The check

- [x] 10. Given a checkout that passes and has no NuGet advisory, when the check runs, then it prints at most 200 bytes.
- [x] 11. Given a build error, when the check runs, then it fails and prints the error once, with file and line.
- [x] 12. Given a failing test, when the check runs, then it fails and prints the test's name and message.
- [x] 13. Given a package missing from or left over in a `packages.lock.json`, when the check runs, then it fails with a message.
- [x] 14. Given a broken git hook or merge guard, when the check runs, also in CI, then it fails.
- [ ] 17. Given a failing Python test in `tools/local-bridge`, when the check runs, also in CI, then it fails and prints
  the test's name and message.
- [ ] 18. Given a machine without `uv`, when the check runs, then it fails with a message that says `uv` is missing and
  to run `./install.sh`, which installs it.
- [ ] 19. Given a `tools/local-bridge/uv.lock` that does not match its `pyproject.toml`, when the check runs, then it
  fails with a message.

## Scope of criteria 17 to 19
In: the check runs the Python tests with `uv run --directory tools/local-bridge --locked python -m unittest`;
`install.sh` installs a pinned `uv` for all users when there is none; CI runs `install.sh` before the check.

Out: new automated tests for these three criteria (decided with the task: they are proven by hand), and automatic
updates of the `uv` version.

## Design
- `.githooks/check`: a missing `uv` is refused at the start, like a missing `dotnet`. The Python tests run last; like
  `dotnet test`, their output is shown only when they fail, so criterion 10 holds.
- `install.sh`: without `uv`, it installs `pipx` with apt if needed, then the pinned `uv` into `/usr/local/bin`, so it
  is on the PATH of every user. No file in the user's home may belong to root.
- `.github/workflows/ci.yml`: a step runs `./install.sh`, so the `uv` version has one place.
- `.githooks/test-check.sh` gets a mock `uv`, as its sample repository has no Python project.

## Slices
1. The check, `install.sh` and CI run the Python tests - tests: 17, 18, 19 (by hand)
