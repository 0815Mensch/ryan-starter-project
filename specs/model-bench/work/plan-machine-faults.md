# Faults of the computer or a server are not the model's (SFGR-261)

A short plan for criteria 86 and 87 and the changed parts of 9, 10, 14, 19, 29 and 56. This file is deleted before the pull request is ready.

## Design

**Findings against PR 337.** It covered a part of 12 (a change too long for the judge stops no other), 13 (limits on what a session leaves and on a sandbox) and 14 (a request above 8 MiB counts as the context limit). Left open: any other failed judge session, a full drive or a killed build, and that a session goes on after its context limit.

**Who is at fault** is never read from what the model can write. A sign of trouble only leads to another try, and something the model has no part in decides:

| Fault | Who decides |
|---|---|
| A failed build or check with a sign | The same build once more, then the unchanged start |
| A full drive in a session | The free space after the session's programs, sandbox and work folder are gone. At least twice the floor: the session filled it |
| A failed judge session | One short question to the judge |
| A server error | How the error begins. Ollama (checked in its source, v0.12.3, v0.13.5 and main) puts text of the model only after a beginning of its own, such as `error parsing tool call: raw=` |

- `Grading/MachineTrouble.cs`: says whether an ended build shows a sign: `FilledDisk`; a warning about its sandbox; exit code 137 or 143; or a text of a killed program or of refused memory or disk space. A passed build, a time limit and the output cap show none. Tried here: a killed test host ends `dotnet test` with exit code 1 and "without a corresponding test session end", and `sh` prints `Killed`.
- `Grader`: makes the two builds side by side as today, then, once both have ended, a build with a sign again, then the start. Both `GradeAsync` and `CheckAsync` do so. `CheckReusingBuildHost` keeps no build with a sign, or the second try would get the first answer.
- `DiskSpace.WaitUntilRoomyAsync`: reads the free space until twice the floor is free, at most 10 times, one interval apart, since some file systems free space late.
- `RoleSession`: after a session that failed with the drive full, empties the work folder (nothing in it is read then, today too), and answers `DiskFull` or throws `DiskFullException`.
- `ProcessRequest.Stop`: a token that ends the program as `CutShort`. `ModelProxy.Ended` is cancelled once its tally has a stop: turn cap, context limit, server unreachable. Each already decides the run's end, so nothing is lost.
- `ModelAnswer.IsCrash`: the error begins with a known text of a crash, or the server broke off its answer. `ProxyUsage.HasCrashedLast` is set by a crash, and cleared by a whole good answer or another error.
- `JudgeSessions`: one place that asks the judge and says "answered", "no answer" or "gone". `JudgeCalls` and `FindingJudge` use it.

**Cost:** one or two more builds only after a failure with a sign, one tiny judge session only after a failed one.

**Not covered:** with `--builds local` a Claude model's test could fill the drive outside its folders; then the run is not stored and the runner stops.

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

- [ ] 1. Grader tests: a build killed once (exit 137), or that filled the drive once, counts as its second try ended; the same for the check a reviewer is told of; a bad model whose build is killed every time fails while the start passes; a start that fails too throws, for a grade and a check; a sign in only one build repeats only that one; a passed build with a sign is not repeated. Then a real test host that kills itself shows a sign.
- [ ] 2. `MachineTrouble`, `Grader`, `CheckReusingBuildHost`. Run: `*Grader*`, `*CheckReusing*`.
- [ ] 3. Session tests: a drive another program filled throws and stores nothing; a bad model that filled it from its work folder is stored as `DiskFull`, with many tiny files or a file it deletes itself as well.
- [ ] 4. `DiskSpace`, `RoleSession`. Run: `*DiskFloor*`, `*SpecRun*`, `*SessionGit*`.
- [ ] 5. Proxy and local tests: a wrapper that goes on asking after its context limit, and after its turn cap, is stopped; `sbx` is stopped by the token; a crash of each known text, or an answer broken off, while the server is up again stores nothing; a bad model whose malformed tool call quotes a crash is stored as `ModelError`; so is one that fails after an earlier crash.
- [ ] 6. The code of slice 3. Run: `*ModelProxy*`, `*Local*`, `*OpenCode*`, `*ProcessRunner*`, `*DockerSandbox*`.
- [ ] 7. Judge tests: a failed session in the middle stops no other, for changes, specs and findings; a bad change that makes each of its groups fail stops no other ticket; a judge that no longer answers stops; a usage limit still stops after one session.
- [ ] 8. The code of slice 4. Run: `*Judge*`, `*FindingMatches*`, `*CleanFinding*`.
- [ ] 9. README and `work/rules.md` say what changed. Delete this file, commit, push.
