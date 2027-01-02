# Faults of the computer or a server are not the model's (SFGR-261)

A short plan for criteria 86 and 87 and the changed parts of 9, 10, 14, 19, 29 and 56. This file is deleted before the pull request is ready.

## Design

**Findings against PR 337.** It covered a part of 12 (a change too long for the judge stops no other), 13 (limits on what a session leaves and on a sandbox) and 14 (a request above 8 MiB counts as the context limit). Left open: any other failed judge session, a full drive or a killed build, and that a session goes on after its context limit.

**Who is at fault** is never read from what the model can write. A sign of trouble only leads to another try, and something the model has no part in decides:

| Fault | Who decides |
|---|---|
| A failed build or check with a sign | The same build once more, then the unchanged start |
| A full drive in a session | The free space before the session, when the drive was full (the reading that found it), and after its programs, sandbox and work folder are gone. More than half of the drop back: the session filled it |
| A failed judge session | One short question to the judge |
| A server error | How the error begins. Ollama (checked in its source, v0.12.3, v0.13.5 and main) puts text of the model only after a beginning of its own, such as `error parsing tool call: raw=` |

- `Grading/MachineTrouble.cs`: says whether an ended build shows a sign: `FilledDisk`; a warning about its sandbox; exit code 137 or 143; or a text of a killed program or of refused memory or disk space. A passed build, a time limit and the output cap show none. Tried here: a killed test host ends `dotnet test` with exit code 1 and "without a corresponding test session end", and `sh` prints `Killed`.
- `Grader`: makes the two builds side by side as today, then, once both have ended, a build with a sign again, then the start. Both `GradeAsync` and `CheckAsync` do so. `CheckReusingBuildHost` keeps no build with a sign, or the second try would get the first answer.
- `DiskSpace.HasFreeAgainAsync(bytes)`: reads the free space until that much is free, at most 10 times, one interval apart, since some file systems free space late. The grader waits so for the floor before each further build, the session for the middle between the two first readings.
- `FilledDisk.FreeBytes`: the reading that found the drive full, so that a program that deletes its files right then still shows what it held.
- `RoleSession`: starts a session only with twice the floor free. After a session that failed with the drive full, empties the work folder (nothing in it is read then, today too), and answers `DiskFull` or throws `DiskFullException`.
- `ProcessRequest.Stop`: a token that ends the program as `CutShort`. `ModelProxy.Ended` is cancelled once its tally has a stop: turn cap, context limit, server unreachable. Each already decides the run's end, so nothing is lost.
- `ModelAnswer.IsCrash`: the server broke off its answer (not the proxy, at 64 MiB), or the error begins, in upper or lower case, with one of these, read from the error returns of the named versions:
  - a crash: `model runner has unexpectedly stopped`, `an error was encountered while running the model`, `llama runner process`, `llama-server process`, `llama-server stream ended`, `error reading ll` (`llm response`, `llama-server`);
  - a failed load: `llama-server reported out-of-memory`, `llama-server startup failed`, `error starting llama-server`, `error starting runner`, `timed out waiting for llama`, `do load request`, `read load request`, `load unmarshal`, `model requires more system memory`, `failed to allocate memory for model`, `failed to commit memory for model`, `memory layout cannot be allocated`, `failed to initialize model`, `failed to initialize baackend` (spelled so there), `model failed to load`, `unable to load model`, `unexpected server status`, `health resp:`, and for models in MLX format `mlx runner failed`, `mlx runner exited unexpectedly`, `mlx runner stream ended`, `timeout waiting for mlx runner`, `failed to start mlx runner`;
  - too busy: `server busy`.

  `ProxyUsage.HasCrashedLast` is set by these, and cleared by a whole good answer or another error. `LocalOutcome` looks at it after the proxy's own stops (turn cap, context limit) and before the session's own end, a completed one too.
- `JudgeSessions`: one place that asks the judge and says "answered", "no answer" or "gone". `JudgeCalls` and `FindingJudge` use it.

**Cost:** one or two more builds only after a failure with a sign, one tiny judge session only after a failed one.

**Not covered:** the accepted risks in running.md.

## Slices

1. Builds and checks - tests: 86, the changed part of 9.
2. A full drive in a session - tests: 87.
3. A stopped session and a crashed server - tests: the changed parts of 10 and 19.
4. The judge - tests: the changed parts of 14, 29 and 56.

All four go into one pull request, as the brief asks.

## Files

- Change: `Grading/Grader.cs`, `Running/CheckReusingBuildHost.cs`, `Sessions/DiskSpace.cs`, `Sessions/ProcessRunner.cs`, `Running/RoleSession.cs`, `Sandbox/DockerSandbox.cs`, `Sessions/Wrappers/LocalSessions.cs`, `Local/` (`ModelProxy`, `ProxyTally`, `AnswerReader`, `ModelAnswer`, `ProxyUsage`, `LocalOutcome`), `Judging/` (`JudgeCalls`, `FindingJudge`), the README, `work/rules.md`. Create: `Grading/MachineTrouble.cs`, `Judging/JudgeSessions.cs`.
- Existing tests: `GraderFailureTests`, `GraderParallelTests`, `GraderStopTests`, `CheckReusingBuildHostTests`, `DiskFloorRunTests`, `SpecRunTests`, `SessionGitTests`, `ProcessRunnerTests`, `LocalOutcomeTests`, `LocalSessionsTests`, `OpenCodeServerErrorTests`, `ModelProxy*Tests`, `DockerSandboxTests`, `JudgeTests`, `SpecJudgeTests`, `FindingMatchesTests`, `CleanFindingChecksTests`.

## Steps

Each test is seen failing first. A "bad model" is a mock that tries to pass its own failure off as the computer's.

- [ ] 1. Grader tests: a build killed once (exit 137), or that filled the drive once, counts as its second try ended; the same for the check a reviewer is told of, whose log does not name the first failure; a bad model whose build is killed every time fails while the start passes; a start that fails too throws, for a grade and a check; a sign in only one build repeats only that one; a passed build with a sign is not repeated; work that prints a sign and passes the second try passes, and the log names the first failure; a build that filled the drive is tried again although the space comes back late, and where the drive stays below its floor nothing is stored and `DiskFullException` ends the call. Then a real test host that kills itself shows a sign.
- [ ] 2. `MachineTrouble`, `Grader`, `CheckReusingBuildHost`. Run: `*Grader*`, `*CheckReusing*`.
- [ ] 3. Session tests: a drive another program filled throws and stores nothing, also where the cleanup brings some space back; a bad model that filled it from its work folder is stored as `DiskFull`, also where it deletes its file as soon as the drive is full, and where little more than twice the floor was free; no session starts below twice the floor.
- [ ] 4. `DiskSpace`, `RoleSession`. Run: `*DiskFloor*`, `*SpecRun*`, `*SessionGit*`.
- [ ] 5. Proxy and local tests: a wrapper that goes on asking after its context limit, and after its turn cap, is stopped; `sbx` is stopped by the token; each listed text, an answer the server broke off, or a reload that fails for memory after a crash stores nothing while the server is up again, also where the session ended as completed; an answer above 64 MiB is the model's; a bad model whose malformed tool call quotes a crash is stored as `ModelError`; so is one that fails after an earlier crash, and one whose last answer is `Failed to initialize samplers: failed to parse grammar`; the turn cap and the context limit win over a last answer that was a crash.
- [ ] 6. The code of slice 3. Run: `*ModelProxy*`, `*Local*`, `*OpenCode*`, `*ProcessRunner*`, `*DockerSandbox*`.
- [ ] 7. Judge tests: a failed session in the middle stops no other, for changes, specs and findings; a bad change that makes each of its groups fail stops no other ticket; a judge that no longer answers stops; a usage limit still stops after one session.
- [ ] 8. The code of slice 4. Run: `*Judge*`, `*FindingMatches*`, `*CleanFinding*`.
- [ ] 9. README and `work/rules.md` say what changed. Delete this file, commit, push.
