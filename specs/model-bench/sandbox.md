# model-bench: Sandbox and builds

Part of the [model-bench spec](spec.md): the sandbox around local models and where builds and tests run.

## Decided by the owner

- `--builds bwrap` for cloud runs, with the limits criterion 36 names (28 Dec 2026).
- With `--builds bwrap` the list of allowed shell commands does not apply (29 Dec 2026). A sandbox is there to cut access a local model does not have either, not to even everything out, so the runner adds no list and no path rule to a cloud run's shell, as it adds none to a local model's.
- Claude with skills gets the same open sandbox as Claude without skills: any shell command, and no run fails for a refused command or a path that would not fail it without skills (30 Dec 2026; criterion 36).

## Assumptions, for the owner to change

- A Claude session builds and tests code it wrote on the computer, with the user's rights, unless `--builds bwrap` is given. The README says so.
- With `--builds bwrap`, builds use the packages already in the computer's NuGet folder. A change that needs another package fails its build, as in the other sandbox.
- With `--builds bwrap` these differences to a local model's sandbox stay: without skills the copy's `.git` cannot be written, so `git add`, `commit`, `stash` and `restore` fail; each command starts in the copy with an empty `/tmp`; and the file tools, which run outside, keep their guard, which also refuses them a path in `/tmp`. The prompt tells the model about its shell, so that it does not look for a file that is gone.
- With `--builds bwrap` a Claude session with skills can write the copy with its `.git`, `origin` and the temporary folder, never `.claude`, `.githooks`, the root's `tools/` or git's settings and hooks. On the computer without bubblewrap the shell list stays, with and without skills.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Sandbox
- [ ] 22. Given a session of a local model, or a build or test of a copy that holds code a local model wrote, then it runs in a new sandbox made from a prepared template, which shares only that one folder. Every other build or test the runner starts runs so too, unless `--builds local` (criterion 30) or `--builds bwrap` (criterion 36) is given. Criteria 23, 24 and 26 are about this sandbox; criterion 36 says what holds in bubblewrap instead.
- [ ] 23. Given such a sandbox, then a session's only network target is the runner's model proxy, which passes only the two model calls, and a build or test has no network target.
- [ ] 24. Given the runner has made a sandbox, then before using it, it removes the instruction files above the shared folder and checks that the sandbox is closed as criteria 22 and 23 say. If a check fails, it stops and stores nothing.
- [ ] 25. Given a session of a local model has ended, then the runner trusts nothing in a folder the sandbox could write: it takes only the plain files into a fresh repository, with every instruction and settings file as in the start, and never runs anything on the computer in such a folder. One exception: between two local sessions of a handoff, the next reviewer's duplicate is made by copying plain files, `.git` with them (criterion 37).
- [ ] 26. Given a ticket's first run with a template, then the ticket's unchanged start must build in the sandbox; else the runner stops and says to prepare the template again.

### Where builds run
- [ ] 30. Given `--builds local`, then the builds and tests the runner starts run on the computer, in a throwaway duplicate. It is refused for a setup or review with a local model. Results and reviews are kept in folders of their own for each place (the computer, the sandbox, bubblewrap), which a run elsewhere never empties or overwrites, and results built in different places are never added up. Given `--regrade`, then stored results built on the computer that are still current are graded again in the sandbox from their stored change, without a new session, and stored as sandbox results; reviews are not.
- [ ] 36. (The number follows criterion 35.) Given `--builds bwrap`, on Linux, then every build and test the runner starts, and every shell command a Claude model gives, runs in a new bubblewrap sandbox; Claude Code and its file tools stay outside. The guard refuses no shell command for what it says and judges no path in it; it still refuses a call when it fails itself. The prompt tells the model that each command starts in the copy and that what it leaves outside the copy, in `/tmp` too, is gone when it ends; with skills it says instead that commits work and that `TMPDIR` names the session's temporary folder, which is kept. Inside there is no network (no proxy, no loopback of the computer, no DNS), and of the computer's files only the system's programs, the NuGet packages and the copy (with skills also `origin` and the session's temporary folder). Without skills only the copy, without its `.git`, can be written; with skills the copy with its `.git`, `origin` and the temporary folder, but never `.claude`, `.githooks`, the root's `tools/` or git's settings and hooks. No variable of the user is handed in, and nothing a command starts outlives it. The project's check and `dotnet test` pass inside. Before a session and before each build the runner checks from inside that this holds, and before a ticket's first session that its unchanged start builds there; if not, it stops and stores nothing. It is refused for a setup, reference or review with a local model, and on another system than Linux. Known limits, which the README states: the kernel is shared with the computer; CPU, memory and disk are not limited; Read, Edit, Write, Glob and Grep are held only by the guard of criterion 12.
