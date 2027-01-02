# SFGR-704: what the small first run showed

**Approval:** the user agreed to the five points of the brief on 2 Jan 2027, and to two additions the same day ("add all three", passed on by the coordinating session): every judge stores a sentence of reason, and the spec leaderboard takes the writing leaderboard's tie rule.

## Plan

**Design:**

- Last line: `WorkerInstructions` replaces the sentence of the copy's `AGENTS.md`; the brief and the reply reader stay.
- Fix review: the runner enforces it in `HandoffLoop`, no instruction changes. It keeps a duplicate of the files as reviewed, for Claude writers too, whose hand over is the live folder; it compares their `DiffFromStart` with the writer's later one, and builds the demanded review as for a local writer, which does not depend on the writer's commits.
- Approval: one fixed sentence. The runner adds it to the reviewer prompts it builds for an approved spec; a continuous writing brief asks its writer to add it (`<APPROVAL LINE>` in `writer-skills.md`).
- Reason: `judge.md` asks for `<letter>: <1-5> - <sentence>`; only the code judge reads that form; `Score.Reason`.
- Git error: the cause is that `.git/config` is a mount of its own, which git cannot rename over. A session with skills sees `<work folder>/session.git` mounted as the copy's `.git`: a copy made before its first session. Hooks and `commondir` stay mounted read-only from the copy's own `.git`; its config is not mounted. Before each session `session.git` takes the history of the copy's `.git`, and after it the copy's takes that of `session.git`, both with `GitHistory.Replace`, which leaves settings and hooks; it now also removes the emptied folders its source does not have, so branch `a` can follow a deleted `a/b`. Host-side git and reviewers keep reading the copy's `.git`.
  - Not chosen: a writable config of the copy itself (loses the guard against a git outside the sandbox); no `push -u` in the instructions (a model still types it, and `branch -d` writes the config too).

**Slices:**

1. One instruction for the last line - tests: 35, 46
2. `fix` review run by the runner - tests: 37, 41
3. Reviewers told that the spec is approved - tests: 34, 37, 38
4. The judge's reason stored - tests: 14
5. The session's own `.git` - tests: 36
6. Every judge's reason stored - tests: 29, 51, 56
7. The spec leaderboard's ties - tests: 52
8. What the code and security reviews found - tests: 36, 37, 41

**Files** (all under `tools/model-bench/`):

- `ModelBench/Running/`: `WorkerInstructions.cs`, `WriterBrief.cs`, `HandoffPrompts.cs`, `HandoffLoop.cs`, `ChainReview.cs`, `RoleSession.cs`; `ModelBench/Judging/WorkflowFollowed.cs` (the pass limit); `writer-skills.md`
- `ModelBench/Judging/`: `ScoringGroup.cs`, `JudgeCalls.cs`, `Judge.cs`, `SpecJudge.cs`, `Score.cs`, `ScoreStore.cs`; `judge.md`
- `ModelBench/Bubblewrap/`: `SharedFolders.cs`, `RepositorySettings.cs`, `BubblewrapCommand.cs`, `BubblewrapCheck.cs`, `find-openings.sh`; `ModelBench/Copies/GitHistory.cs`, `SessionGit.cs`; `ModelBench/Guard/ShellWrapper.cs`; `README.md`
- Existing tests: `WorkerInstructionsTests`, `SkilledBriefTests`, `WriterBriefTests`, `HandoffLoopTests`, `SpecRunTests`, `ReviewTestTests`, `JudgeTests`, `SpecJudgeTests`, `BubblewrapSkillsTests`, `BubblewrapSkillsCheckTests`

**Steps** (each test seen failing first):

- [x] Test `Assert_the_real_agents_file_asks_for_no_reply_of_its_own`: the stripped real file holds no `READY <PR URL>` and holds the new sentence; a file without the sentence, or with it twice, fails loudly. Code.
- [x] Test: after a review that was not clean, a writer that changed a file and replies `READY` or asks another kind gets a `fix` review first; one that changed nothing but instruction files, asked for `fix`, replied `BLOCKED` or is at 5 passes gets none; the next writer gets the findings and is told of the asked review that did not run; the pass is listed with the run's reviews (criterion 41); the stored reply is the writer's. Code.
- [x] Test: the reviewer prompts of a handoff and of the review test say `The spec is approved.`; those of the spec test, the spec review test and the reference spec do not; only a continuous writing brief asks for the line. Code.
- [x] Test: the code judge's reason is stored; an answer without a reason stores nothing; the spec judge still reads the bare form. Code.
- [x] Test (bubblewrap): `git push -u`, `git checkout -b x origin/x`, `git branch -d` and `git branch -m` print no `could not write config file`; the copy's `.git/config` is unchanged; commits made inside are in the copy's `.git` after the session; a branch `a` follows a deleted `a/b`; the check before a session finds the copy's own `.git` mounted in place of the session's. Code.
- [x] README, then the code and security reviews and the push.
- [ ] Test: a session that did not set up a session `.git`, and a local model's, hands nothing in or back, whatever the work folder holds; history is not written into a linked folder. Code.
- [ ] Test: the runner's `fix` review shows a fix the writer's own index hides; it is demanded on the recorded verdict, and after a `code` review left open by a `security` review. Code; comments the review named go.
- [ ] Test: the spec judge, the match and the clean-case check store their reason, and a reply without one stores nothing. Code.
- [ ] Test: spec leaderboard rows within 0.3 tie and tokens decide, without a chain. Code.
- [ ] README, one `fix` pass and the push.
