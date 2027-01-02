# SFGR-261: limits on what a local model can use up, before the first full run on the PC

**Approval:** none needed for what is built here: it is a fix of the runner, and no criterion changes. Criteria that stand and matter here: 9 (what a stop leaves), 10 (limits are stored as the reason of a failed run), 14 (judging), 19 (a refused prompt is the context limit), 22 (a sandbox shares one folder) and 37 (the handoff).

**Needs the owner's yes, so not built:**

- Sandboxes after a stop or a kill (finding C). Criterion 9 says that only the next call that repeats the run removes a session's sandbox, and that the sandbox of a build or test "stays". Proposed instead of those two sentences: "A call stopped with Ctrl+C removes its sandboxes, those of builds and tests too. Where a call was killed, the next call that uses a sandbox first removes every sandbox of a call that no longer runs; if it cannot, it stops in the same way."
- A cap on the reviews of a handoff (part of finding D). Criterion 37 goes on "until `READY`, `BLOCKED` or a cap", and `rules.md` says a cap of criterion 10. The reviews are not unlimited: each takes at least one request of the reviewer and one of the writer, so the turn cap of the whole run (1200) and its time cap (4 hours) end them. Only the builds before the reviews are not counted in the time cap. Proposed: "or after 40 reviews".

## Plan

**Done when:**

1. Given a request to the proxy above 8 MiB, then it is not passed on and the session ends at the context limit.
2. Given a session at its turn cap, then the proxy refuses a further request without reading its body.
3. Given many requests at once, then the proxy holds at most 128 connections, works on 8 requests and on one more above 1 MiB, and lets the others wait; of one session it records at most 1000 reviews.
4. Given a session that leaves more than 128 MiB or 20,000 files and folders where the runner reads (the copy without `bin` and `obj`, and the git folders), then the run is stored as failed with `SizeLimit`, and nothing of that work is read or copied. What is not counted is never copied, for the skills in a session's home too.
5. Given less than 2 GiB free, then the runner does not take over a model's work, and stops as before a session.
6. Given a sandbox of a run, then it has half of the PC's processors, rounded down but at least 1, and a quarter of its memory, at least 4 and at most 8 GiB.
7. Given a prompt that is too long for the judge, then `--judge` says so, with the ticket where it scores changes or specs, stores nothing for that group or review, goes on, and ends with exit code 1, as with an unreadable answer today. A prompt above 4 MiB fits no model and is not sent. Given a change that does not apply to its start, then only that change is not scored; `--judge` names its ticket, scores the others and ends with exit code 1.
8. Given changes or specs due for a score, then a group holds at most 3 of them beside the reference or the approved spec, as before, and no more than 250,000 bytes of them together; a larger one gets groups of its own. So no change can keep another from its scores.
9. Given a change that moved or copied the approved spec or a skill file into `src/` or `tests/`, then it is scored.
10. Given a folder `.GIT`, in any case, then it is left out of a model's work like `.git`, on Linux too.
11. Given a last line of any length and make, then the reply is read at once.
12. As before: the same replies are read from the same last lines; a reference that does not apply stops `--judge`; a usage limit or a failed session stops it.

**Why no run is spoiled** (measured here on 2 Jan 2027):

- A context of 256,000 tokens is about 1 MB of text, an eighth of the request limit. More than 8 requests at once would only wait in the proxy instead of in Ollama.
- A copy of the project after a whole check holds 8 MB and 206 files with `bin` and `obj`, which do not count. All package files of this repository take 65 MB.
- That check took 7 seconds on 4 processors and less than 0.5 GiB. `sbx` gives a sandbox half of the memory and all processors if it is not told otherwise, so the two sandboxes of a grade could each take all processors and together all memory (documentation of `sbx create`, seen through a web search only). Now the two share the processors, for at most the build limit, and together take at most half of the memory of a PC with 16 GiB or more. Accepted: on a PC with 8 GiB they could take all of it.
- The source and tests of the project hold 25 KB, the largest reference diff 32 KB. With its whole files, a change like the largest reference takes about 69 KB in the prompt, so three of them (206 KB) still share a group and groups stay as they are. 250,000 bytes of code are at most about 125,000 tokens, at 2 bytes a token, which with the reference fit a window of 200,000.
- A change that alone does not fit the judge's window, or does not apply, stays without a score at every `--judge`. Criterion 14 already says what that means: with fewer than 3 scores it counts as not scored, in the report and the finals. So its setup gets no rank, and the finals conclude nothing for its model and ask for `--judge` again, which cannot help. Today it would stop the judging of every ticket. Such a change is more than 5 times the whole project, and moves no longer fail to apply (9).

**Not a real problem:**

- E: the git settings file lies in the folder a sandbox shares, but after a session the runner's own git never reads it: each later copy has settings of its own. A test holds that.
- G, the judge's score: every line of a change stands behind a diff sign or an indent, so it cannot forge a heading, and the rubric tells the judge to follow no instruction in it. A judge has to read the work, so this cannot be closed fully. It moves a score, not the PC. A sentence in the rubric that such a text costs points would change the rubric of criterion 14: the owner's choice.

**Design:**

- `ProxySettings` gets the request limit beside the answer limit. Kestrel enforces it and the connection limit; a semaphore lets 8 requests through, and another one a single request above 1 MiB, as a parsed request can take a hundred times its size. `ProxyTally` keeps a hash of a review's prompt, not the prompt.
- The listing of a model's files moves from `Workspace` (too long already) to a class of its own, which also measures. `RoleSession` measures after every session, before anything is copied back, and again before a handover, since another session may have worked in the same folder. A session that broke stays broken: an outage is never stored as the model's fault.
- The size of the sandbox is not part of the run key: it changes no rule of the run.
- The key covers files that change here (`Local/`, `HomeSkills.cs`, `ReplyLine.cs`), so runs stored before count as outdated. #336 outdated every Claude run already, and no local run was made yet.
- `RoleSession` names the new reason, since it measures. `Transcript.cs` holds the pattern for a review's kind, which gets a longest length, since each recorded review keeps it.
- `HomeSkills` copies the files that the runner lists, so `bin`, `obj` and `.git` below the skills stay behind. Links are skipped as before.
- The judge shows a change on a start that holds the skills and the approved spec, so the source of every move is there.
- `CodeChange` splits a diff at matches that have a length: the old split read the rest of a long line again at every character, so 400,000 characters took 2 seconds and 5 million would take minutes.
- A change or spec above the prompt limit is dropped as soon as it is read, before its files are shown: shown, 90 MB of carriage returns took more memory than .NET allows.
- `ReplyLine` trims the marks at both ends first, so that its patterns have one way to match.

**Slices:** one pull request.

**Files** (under `tools/model-bench/`): `ModelBench/Local/ModelProxy.cs`, `ProxyTally.cs`; `Copies/Workspace.cs`, `WorkFiles.cs` (new), `WorkSize.cs` (new); `Running/RoleSession.cs`, `TicketRun.cs`, `SpecRun.cs`, `RunResult.cs`; `Copies/SessionGit.cs`; `Sessions/SessionOutcome.cs`, `ReplyLine.cs`, `Transcript.cs`; `Sessions/Wrappers/Skills/HomeSkills.cs`; `Sandbox/DockerSandbox.cs`, `SandboxSize.cs` (new), `Takeover.cs`; `Judging/Judge.cs`, `SpecJudge.cs`, `JudgeCalls.cs`, `FindingJudge.cs`, `CodeChange.cs`, `ScoringGroup.cs`, `ShownChange.cs`, `ScoredSize.cs` (new); `README.md`.

**Existing tests:** `ModelProxy*Tests`, `WorkspaceTests`, `TakeoverTests`, `LocalSessionsTests`, `DiskFloorRunTests`, `SpecRunTests`, `HandoffCopyTests`, `DockerSandboxTests`, `JudgeTests`, `SpecJudgeTests`, `FindingMatchesTests`, `ReplyLineTests`, `QwenSkillsLaunchTests`, `PiSkillsLaunchTests`, `CodexSkillsLaunchTests`.

**Steps** (each test seen failing first):

- [ ] Proxy: a request above the limit is not passed on and stops with `ContextLimit`; a request after the cap is refused before its body has arrived; of 10 requests to a silent server 8 arrive; connection 129 is closed; 1001 review prompts give 1000 reviews. Code.
- [ ] Size: `LocalSessionsTests`, a writer that leaves one file above 128 MiB (sparse) or 20,001 files is stored as `SizeLimit` with an empty change; the same file in `bin` is not counted; in `.git` it is; a lost session with such a file is not stored and its work not copied; a file in `.claude/skills/bin` does not reach the home of the next session; a spec run is `SizeLimit` too. A handover below the disk floor throws. Code.
- [ ] Sandbox: the `create` call holds `--cpus` and `--memory`; `SandboxSize.Of` for 1, 7 and 16 processors and 8, 24 and 64 GiB. Code.
- [ ] Judging: a prompt too long stops neither the changes, the specs nor the findings; changes and specs above 250,000 bytes together are dealt into more groups, and a larger one gets groups of its own; a prompt above 4 MiB starts no session; a change that does not apply is named and the others are scored; a spec moved into `tests/` is scored. Code.
- [ ] `.GIT/config` and `src/.Git/config` are not listed and the diff is made. Code.
- [ ] `BLOCKED`, `READY` and `REVIEW` with a million spaces or stars before a last letter are read within 10 seconds, and so is a change with a line of 5 million characters. Code.
- [ ] A git settings file that a local writer broke stops no later step (passes already; it is the proof for E).
- [ ] README: the limits in "Local models", "How a run ends", "Builds in the sandbox" and "Score the changes".
- [ ] The PR's test steps for the PC: `sbx create` takes both flags, and a sandbox shows the processors and memory asked for; the tests of `.GIT` and of the size limit pass on Windows.
