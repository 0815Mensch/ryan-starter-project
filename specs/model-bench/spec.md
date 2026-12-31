# model-bench

## Description
Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? A repeatable benchmark runs a coding tool headless on 15 tickets of an invented C# project, grades each result with hidden tests and compares it with a Fable reference. A writing run gets an approved spec with its ticket. Four tests each have a leaderboard of their own: the writing test shows how well a setup writes code, the spec test how well a model writes a spec, the review test how well it reviews code, without and with skills, and the spec review test how well it reviews a spec. The aim in the end is a chain that may use up to three different models, for the spec, the code and the review.

## From "accepted" to the first run
On the day this was accepted no benchmark run was possible: the runner, the invented project and the tickets did not exist, and earlier code is not reused.

What could start right away when this was accepted:

| What | Who | Needs |
|---|---|---|
| Build stage 1 (20 pull requests, two chains side by side: the project, the runner) | Cloud sessions | This spec and the plan accepted |
| Task 0a: check the sandbox on the PC and prepare its template | A session on the PC, the owner present for sign-in and approvals | `sbx` installed. Needed for stage 3 only |
| The helper benchmark that exists, `tools/local-bridge/bench.py <model>` | The owner, on the PC | Ollama with the model pulled, `uv`, the .NET SDK. It answers another question: small helper jobs, not tickets |

Task 0 of the earlier plan could not be done as written: its wrapper checks need a mock model server, which is code. It is now two tasks: 0a without code, 0b after that server is built (stage 3).

### Choice for the owner: when the first run happens
**Decided: A.** The owner chose it on 27 Dec 2026 (SFGR-261).

The order of work is the same for both; only the run itself differs.

- **A. A small first run after stage 1.** `haiku@low` and `sonnet@low`, without skills, on the three tier 1 tickets and `3-3-loan-limit`, 3 repeats: 24 sessions. It shows which of them passes one-line bugs and one change across files, at what token cost, and it tries the runner on real sessions before the large run. It shows no quality score, nothing about skills, reviewers or local models. It needs no sandbox and no PC: any computer with Claude Code signed in, also a cloud session. Its builds run on that computer (criterion 30) or, in a cloud session, in bubblewrap there (criterion 36). It is a trial: a later change to the runner's rules makes its results outdated, so they may not appear in the final comparison, and its tokens are then spent for the early look alone. Since 31 Dec 2026 its runs are writing runs, which need the approved specs of its four tickets: where it has not been made yet, it waits for Tasks 59, 60, 63 to 65 and 68 (SFGR-620).
- **B. Nothing is run until everything is merged** (the position of 2026-12-25). Not chosen.

## Writing and spec are tested apart
A writing run no longer writes its own spec: every writing run of a ticket, with and without skills, gets the same approved spec, so its grade says how well the model writes code. The spec test asks each model for a spec from the same ticket and has a blind judge score it beside that approved spec (SFGR-620, 31 Dec 2026).

The order:

1. This change of the spec, which the user approves.
2. The code (plan, Tasks 59 to 67, with 63A).
3. Fable writes a reference spec for each of the 15 tickets, and the user approves them (Task 68).
4. All 15 Fable code references are made new from those specs. None of the earlier ones is kept or compared (Task 69).

All four are done before the one-ticket trial (Task 44).

## Stages
Each stage ends with something that runs. A stage's tasks are in the [plan](work/plan.md).

| Stage | Adds | Then possible | Needs the PC |
|---|---|---|---|
| 1 | Project, runner for Claude models without skills, 4 tickets, report | Passes and tokens on 4 tickets (choice A; since SFGR-620 it waits for their approved specs) | No |
| 2 | Reviewer, with skills, Fable reference, blind scores, ladder, the other 11 tickets | All 15 tickets and every setup, for Claude models (with skills the workflow's reviews are waived there; the continuous worker and the handoff come in stage 3) | No |
| 3 | Sandbox, local models, six wrappers, the spec test and the approved specs, a one-ticket trial, then the screen round (first and second stage) and the finals | Local models; the spec test; all six wrappers screened without and with skills, the best compared with 3 runs, and the two review methods | Yes |
| 4 | Review test, without and with skills; spec review test | How well each model reviews code and specs | For local models |
| Last | The full run, in two parts that may run side by side: the setups of Claude models in cloud sessions (`--builds bwrap`), the setups with a local model on the PC; Fable writes the one comparison, a fresh Fable session reviews it | The answer to the question above | Partly: the local-model part only |

## Scope
In:
- An invented C# project (a neighbourhood tool library, "Toolshed") and 15 tickets in 5 tiers, 3 per tier, each run 3 times (the screen round runs once). All of it is files in this repository.
- Claude models in Claude Code on the normal login. Local models through Ollama, in one of six tools (the "wrappers"): Claude Code, OpenCode 1.19.6, Codex CLI, Pi, Qwen Code, Goose. A screen round runs all six once per ticket, without skills (first stage) and with skills (second stage). The best go on to the finals, with 3 runs per ticket.
- A sandbox (Docker Sandboxes, `sbx`) around every session of a local model and every build of code it wrote.
- For runs of Claude models on Linux, such as a cloud session: a smaller sandbox (bubblewrap) around every build, test and shell command, not around Claude Code itself (criterion 36).
- Setups: one session; one session with self-review (a fresh session of the same model); writer plus a different reviewer. Each with or without skills. With skills the reviews are those the workflow asks for, by handoff (criterion 37) or by a continuous worker (criterion 38), and a setup without a separate reviewer is the self-review.
- With skills: the repository's full way of working (`CLAUDE.md`, `AGENTS.md`, `.claude`, the scripts its skills run, subagents). No plugin. Without skills: bare. With skills the writer is a sub-session of a coordinating session: it gets the worker brief of `coordinating-subagents`, filled from the ticket, follows the full workflow as a real worker does from the approved spec on (plan, code, reviews) and ends with one line, `READY` or `BLOCKED` (criterion 35).
- An approved spec per ticket, written by Fable and approved by the user, which every writing run gets (criterion 48).
- A spec test: a model writes a spec from a ticket, with skills, and Fable scores it blind beside the approved spec (criteria 50 to 52). It is its own command with its own results and leaderboard.
- A review test: every model reviews the same fixed changes, some clean, some with a planted defect, without skills and with skills.
- A spec review test: every model reviews the same fixed specs, some clean, some with a planted defect, with skills (criteria 54 to 56).

What replaces real work with skills: the ticket file is the tracker, a throwaway repository on disk replaces GitHub, nobody answers questions. So no user accepts anything during a run (the spec it gets was approved beforehand), and there is no pull request, review comment or CI. Only these are left out. A `BLOCKED` reply is not answered either: the run ends there.

Out: a real tracker or remote, publishing results, Claude models in another wrapper, comparing wrappers with a separate reviewer, OpenCode 2, sandboxes other than these two, Claude Code itself inside bubblewrap, limits on CPU, memory or disk there.

Decided by the owner:
- 15 invented tickets, 5 tiers, 3 repeats; lowest level first, a setup stops after the first tier it fails.
- Quality counts, never time. The measure for Claude models is tokens.
- No local model is picked before it is benchmarked: the commands take the model names, and there is no default. Only the rehearsal (criterion 45) has one: its runs give no result of the benchmark (30 Dec 2026).
- Fable writes the comparison of the results and is its reviewer.
- The superpowers plugin is not part of the with-skills setup.
- All six wrappers are screened first: the screen tickets, 1 run per ticket, once without skills and once with skills by handoff. The finals are the top two, plus a third if it is close: 2 more repeats of both (so 3, the screen run counts) and 3 runs as a continuous worker where the wrapper has subagents (30 Dec 2026; this replaces 3 runs for all six, with skills by both review methods, of the same day, and "only the two best with skills" of 27 Dec 2026). The other wrappers get their subagents only after the screen and only as finalists; the rest of with-skills support is built for all of them before it (30 Dec 2026).
- The comparison is meant to run with two local models, one stronger and one weaker, which the owner names. Later model tests use only the winning wrapper (30 Dec 2026).
- With skills a run follows the full workflow as a real worker would: spec, plan and reviews (since 31 Dec 2026 a writing run gets its spec approved and writes none; see the last points). Only what cannot exist in the benchmark is left out: pull request, CI, tracker, answers to questions. The higher token cost is accepted (30 Dec 2026).
- Reviews are done by two methods, which are compared: handoff (the runner ends the writer's session and starts a reviewer session, then a fresh fixer session, and so on; an override of the skills tells the writer to stop and ask for the review; no subagents needed) and continuous worker (the same session, with review subagents), the latter for wrappers with subagents. Claude is run the same way (30 Dec 2026).
- Where there is no separate reviewer, the same model reviews in a fresh session (30 Dec 2026).
- If handoff is as good as the continuous worker, whether a wrapper has subagents no longer matters. The report still shows the two best with and without that condition. As good means not clearly worse: handoff passes at most 2 fewer of 24 runs and its mean blind score is at most 0.5 lower, so a clearly better handoff is as good too; concluded per model class and context size, not once (30 Dec 2026).
- "Workflow followed" asks a small change for one combined review, and a larger one for plan, code with security, and final reviews (the spec review it asked for too left the writing test with SFGR-620), each finished: clean, or at the limit of 5 passes (criterion 41, SFGR-618).
- One ticket is tried before the screen, in both halves and with both local models, to see that a local model follows the override. Where one does not, the override also goes into the skill and the wrapper is tried once more; then it goes on, and its runs count as not followed (30 Dec 2026).
- Fable at high effort makes and reviews every reference, and Fable is the judge: it scores the changes and matches the review test's findings (27 Dec 2026).
- The judge is not told which change is the reference. It scores every change, the reference too, against a solution it would accept unchanged (29 Dec 2026, SFGR-560).
- Between wrappers with the same number of passed runs, a free, open-source wrapper comes before Claude Code; then the fewest tokens over the passed runs decide (27 Dec 2026; "over the passed runs" 30 Dec 2026).
- The review test runs with skills too, and reports the two apart (27 Dec 2026). With skills a review gets the review prompt of a with-skills chain, not the bench prompt (30 Dec 2026).
- A sandbox around every local model, which reaches only the model server.
- `--builds bwrap` for cloud runs, with the limits criterion 36 names (28 Dec 2026).
- With `--builds bwrap` the list of allowed shell commands does not apply (29 Dec 2026). A sandbox is there to cut access a local model does not have either, not to even everything out, so the runner adds no list and no path rule to a cloud run's shell, as it adds none to a local model's.
- Everything is public, hidden tests and references included. Future models may be trained on them.
- With skills the writer is a sub-session (SFGR-425, 27 Dec 2026): its prompt is the worker brief of `coordinating-subagents`, filled from the ticket, and its last reply, `READY` or `BLOCKED`, is stored with the run. Nobody answers a `BLOCKED`. Grading stays by the hidden tests. Reviewers without skills keep the bench review prompt.
- The screen and the finals use one tier 2, two tier 3 and one tier 4 ticket, no tier 1 (30 Dec 2026). The review cases may stay on their tickets.
- The spec test is separate from the writing test (31 Dec 2026, SFGR-620). Writing runs, with and without skills, get the same approved spec per ticket. The spec test runs on its own, from the same tickets, judged against a Fable reference spec that the user approves. The order is the one under "Writing and spec are tested apart", and all 15 code references are made new. It replaces the spec score of SFGR-619, which was never merged, and is done before the one-ticket trial.
- After the first version of that change (31 Dec 2026, SFGR-620): the judge of specs is blind like the judge of code and is not told which spec is the approved one. The spec test runs only with skills, as a spec is mainly what the workflow asks for. It has its own leaderboard, as the review test and the writing test have, since the aim in the end is a chain that may use up to three different models (spec, code, review). Reviewing a spec is a test of its own, next to the code review test, with its own leaderboard. Design is scored nowhere else: the spec test is enough.
- The writing test and the code review test each have an ordered leaderboard too, like the spec test and the spec review test (31 Dec 2026, SFGR-620). The code review one is ordered as the spec review one, without and with skills apart; the writing one as the wrappers are (criterion 21), as far as that applies. Winners, screen and finals stay as they are.
- A call that the guard refused for a path outside the allowed folders does not reject a run: its grade decides, and the report names the call. (No other refusal ever rejected one.) A path outside the allowed folders that got through, a hole in the guard, throws the run out: it is stored neither as a pass nor as a fail of the model, the report names it as a hole to fix, and the run is made again later. This holds for reference runs and benchmark runs (the user decided on 30 Dec 2026; criterion 12; this replaces that a run with such a path is stored as failed).
- Claude with skills gets the same open sandbox as Claude without skills: any shell command, and no run fails for a refused command or a path that would not fail it without skills (30 Dec 2026; criterion 36).
- From a design review of the benchmark (30 Dec 2026):
  - With skills a run counts in a ranking only if it passed and followed the workflow (criterion 41).
  - The finals skip a model and half in which no finalist passed a screen run.
  - Claude Code gets its todo tool in the benchmark. The sampling settings of the wrappers are recorded, not made equal.
  - The campaign runs from a worktree at a tagged commit (criterion 44), and a stage command goes past a stop (criterion 9).
  - Claude Code's launch is checked in every session and compared between cloud and PC (criterion 43).
  - Times, versions and requests are recorded (criterion 42), and every wrapper is probed for compaction (criterion 19).
- The full run is split (30 Dec 2026, to save PC days). A setup whose models are all Claude runs in cloud sessions with `--builds bwrap`; a setup with a local model, as writer or reviewer, runs on the PC. The two parts may run side by side on the same Claude login, and their results are compared as one, under Task 36: the same commit and tag, the same Claude Code version and launch hash (criterion 43), the same key hashes and skills hashes, the same judge, the same limits (turns, session and build minutes) and repeats. A difference is named in the reports, and that side's part is redone before it is compared. Timing is not compared: the parts share one login, so a usage-limit wait (criterion 9) may stretch one part. Raw result files are not committed (the repository is public); each part's `report.md` text is what reaches Fable's comparison.

Assumptions, for the owner to change:
- A setup passes a tier with at least 8 of its 9 runs.
- The approved spec is the reference spec: one file per ticket, `tools/model-bench/tickets/<name>/spec.md`. The user approves it by merging the pull request that adds it, and may change it there first.
- A reference spec says what must be true: description, scope and acceptance criteria with their edge cases. It holds no design, no file, class or method name that neither the ticket nor the project already has, and for a tier 5 ticket no cause of the bug, so that finding the cause stays part of the writing test.
- A writing run writes no spec and has no spec review. It may write a plan under `specs/` as the skills say.
- The spec test takes setups with skills only: the skills' spec phase with its review, by handoff or as a continuous worker, with or without a separate reviewer. It runs on all tickets or the named ones, 3 repeats, with no ladder.
- The judge of specs gets the approved spec unnamed among the specs it scores, as the judge of code gets the reference. The approved spec's score stands beside the others as a yardstick.
- The leaderboard of the spec test orders setups by their mean score over all 15 tickets; a failed run or one with an unfinished spec review counts 0, and fewer tokens break a tie. No winner is recorded. The spec test is no part of the screen, the finals or the trial; the full run has it for the setups the owner names.
- The spec review test runs with skills only, for the reason the spec test does. Its reviewer gets the ticket beside the spec, as the spec test's reviewer does: without it a missing requirement cannot be seen.
- A planted defect of a spec is an error by the spec rubric. No test can show it, so a fresh reviewer's confirmation is all that checks it. The cases are those of the four review tickets.
- The leaderboard of the spec review test orders by planted defects found, then by fewer clean specs called not clean or with a failed review, fewer failed reviews, fewer findings that name no planted defect, and fewer tokens. The review test's leaderboards are ordered the same way.
- The writing leaderboard orders setups by counted runs, then fewer tokens; the rule of criterion 21 on free wrappers does not apply to setups. No order of the full run existed before. It counts only the tiers the ladder reaches, and a setup whose ladder is not finished has no rank.
- In every leaderboard the tokens are all four kinds added up (input, output, cache write and cache read), since a Claude session reads much of its input from the cache. Each report has its own leaderboards; the comparison puts the rows of both parts of the full run into one order by the same rule.
- The runner is C#, like the repository's other tools for builds and pull requests.
- The screen round and the finals use one tier 2, two tier 3 and one tier 4 ticket, the screen tickets: `2-1-opening-hours`, `3-1-tool-condition`, `3-3-loan-limit`, `4-1-reservation-queue`. The first run and the review cases stay on the tier 1 tickets and `3-3-loan-limit`.
- The screen round and the finals run with thinking off and a context of at least 64000 tokens, on the same four screen tickets. Neither has a separate reviewer.
- A Claude session builds and tests code it wrote on the computer, with the user's rights, unless `--builds bwrap` is given. The README says so.
- With `--builds bwrap`, builds use the packages already in the computer's NuGet folder. A change that needs another package fails its build, as in the other sandbox.
- With `--builds bwrap` these differences to a local model's sandbox stay: without skills the copy's `.git` cannot be written, so `git add`, `commit`, `stash` and `restore` fail; each command starts in the copy with an empty `/tmp`; and the file tools, which run outside, keep their guard, which also refuses them a path in `/tmp`. The prompt tells the model about its shell, so that it does not look for a file that is gone.
- With `--builds bwrap` a Claude session with skills can write the copy with its `.git`, `origin` and the temporary folder, never `.claude`, `.githooks`, the root's `tools/` or git's settings and hooks. On the computer without bubblewrap the shell list stays, with and without skills.
- Writing a reference (`--reference`, `--reference-spec`) is not a benchmark run and may happen before everything is merged.
- A first-run ticket starts with a reference written by its author; `--reference` replaces it in stage 2.
- A counted run is a passed run without skills, and with skills one that also followed the workflow. A third finalist is close with at most 1 counted run fewer than the second, over both screen halves and all named models. There are never more than three finalists, and a wrapper with no counted run is none: with one passer it is the only finalist, with none there are no finals and no new winner.
- The finalists are ordered by the same tie rules as the winner (criterion 21), with tokens counted over both halves. Subagents are no condition, so if no finalist has them, the two review methods are compared on the Claude setups only. Beside the finalists the finals report names the first two that can have subagents by the table in work/rules.md, which nothing runs on; for a wrapper that is no finalist that is not tried.
- Only the finals name winners, one without skills and one with, each among the finalists and from that half's 3 runs. A later setup without skills uses the first, one with skills the second. They may differ.
- Skills are built in all six wrappers before the screen, subagents after it in the finalists that can give them. What each needs is in [work/rules.md](work/rules.md), "With skills in another wrapper"; what is not yet checked there is checked when it is built.
- Such a wrapper uses its own general subagent; the repository's agent types are not translated, which `reviewing-work` allows.
- With skills, the turn and time caps hold for a whole run, all its sessions and subagents together, for every model: 6 times the turn cap and 4 times the session time, the same for both review methods.
- A wrapper with subagents runs both review methods, the continuous worker in the finals only; one without runs the handoff only. A Claude model in Claude Code runs both. A setup with a separate reviewer uses the handoff.
- In a handoff no session has subagents. In a continuous run the review subagents run on the writer's model, for a Claude model too.
- A handoff review uses the repository's review prompt (`review-pass`), as a review subagent does. The review test uses it with skills, as kind `combined`, with the approved spec as the spec file `specs/<KEY>/spec.md`, committed before the case's change.
- The winner with skills is taken from the handoff runs, which every wrapper has. A later setup with skills uses the handoff unless it names the other method.
- The one-ticket trial runs `3-3-loan-limit` once without skills and once by handoff, with each of the two local models, in every wrapper. It judges the handoff runs by the flag of criterion 41.
- A run that passed but did not follow the workflow still passes its tier (criterion 5): the flag decides rankings only.
- "As good" counts passed runs, followed or not. Each named model is a model class of its own. Where the compared runs of a method are not 24, the same share holds: 1 in 12.
- Claude Code's todo tool is `TodoWrite`, one list tool as in OpenCode, not the four task tools.
- A stage command tries a stopped run 3 more times, 5 minutes apart.
- The yardstick launch is the launch of a Claude setup's session.
- The session of the start check (criterion 47) talks to a mock model of the runner, so it costs no tokens. It finds faults of the launch, the guard and the end of a session, not of the login, the usage limit or the real model (SFGR-602).
- A local model's session has no guard (the sandbox holds it), so a call without a Claude model gets the trial build only: the launch and the session end of a local wrapper are not checked.
- After the finalists' subagents are built, the worktree moves to a second tag. They lie in files that only continuous runs depend on, so the screen results stay current.
- The ticket's folder name is its key, `<KEY>`, in the brief's commit line (`3-3-loan-limit: ...`).
- With skills, the brief names the approved spec and tells the writer to write none.
- With skills, the brief's lines that name a coordinating session, a tracker, a merge, a pull request or CI say that none is here. The reviews are the workflow's (criteria 37 and 38).

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Tickets and project
- [ ] 1. Given a ticket, then it is one `ticket.md` in the tracker's story format, and everything its hidden tests check follows from that text and the project. A tier 5 ticket describes only the symptom. A fresh reviewer confirms this before the ticket is used.
- [ ] 2. Given the self-test, then for every ticket the start passes the project's check, the hidden tests fail on the start, and hidden tests and check pass on the reference 5 times in a row.
- [ ] 3. Given a run, then the model works in a new copy outside any repository: one commit with the ticket's start, and no hidden test, reference solution or history. A writing run's copy also holds the approved spec (criterion 48); a spec test's copy never does, and holds the ticket (criterion 50). With skills the copy also holds the repository's instructions and skills and has a throwaway `origin`.
- [ ] 4. Given a session of a Claude model, then it works only in its work folder, with no user settings, user plugins, memory, MCP or web; what Claude Code always adds (the account email, built-in plugins and skills) is accepted. Of the user's environment variables only a fixed list is handed to it and to builds of its code, and no variable for an access token is on it. Without skills a writer's, reviewer's or reference's session has file, shell and todo tools only (a judge's and a finding matcher's session has no tools). With skills it also has the copy's instructions, skills, agent types and, except in a handoff, subagents.

### Running
- [ ] 5. Given a setup, then its tiers run in order from 1 and stop after the first tier it does not pass. Given named tickets, then only those run, outside the ladder.
- [ ] 6. Given a run, then it passes only if the hidden tests pass on the model's `src/` and the project's check passes on the whole change, with the build rules and instruction files restored from the start. A change that weakens warnings or analyzers fails the check. Both results are recorded.
- [ ] 7. Given a reviewer in a setup without skills, then a fresh session gets the bench review prompt, the ticket, the approved spec, the diff and the check result the runner measured, and the writer fixes Critical or Important findings at most 4 times.
- [ ] 8. Given a local model, then its wrapper is told the server's context size, and thinking is on or off as the setup says. Subagents of a local role run on that local model. The report names the models a run used.
- [ ] 9. Given a usage limit, then the runner waits and repeats the run. Given a failed login or connection, or a session or sandbox that cannot start or is lost, then it stops with the reason. Neither is stored as a result. The exception: a run that finished is stored when its sandbox cannot be removed, or its boot-id read after the command fails twice; each is tried once more first. The grade log of a build then says so; the check before a review and a local session's run do not record it. A boot id that changed still loses the run. Accepted risk: a sandbox that dies with another exit code than a lost one, while its boot-id read fails, is graded as a run. A stage command (`--wrappers`, `--wrappers-skills`, `--finals`) first tries such a run again after a wait, a few times; then it skips it, goes on and lists what is missing.
- [ ] 10. Given a run that reaches the turn cap, the time cap, the context limit or the time limit of a build, then it is stored as failed with that reason.
- [ ] 11. Given a finished run, then it is not run again unless something it depends on has changed: the ticket, the approved spec (every run and review but the spec test's), a prompt, a limit, the exact model, the rules, the skills, the sandbox template, where it was built. Runs that differ in any of these are never added up.
- [ ] 12. Given a session of a Claude model, then a shell command is refused unless it is on a list: build, test and check the copy, and with skills also local git work inside the work folder. Network tools, installs and other remotes are never on it. A call with a path outside the work folder that the guard refused does not fail the run: its grade decides, and the report names the call. Where such a call got through, a hole in the guard, the run is stored neither as passed nor as failed, the report names it as a hole to fix, and the run is made again later. Both hold for benchmark runs, the spec test's too, reference runs, those of reference specs too, and the reviews of the review test and the spec review test. Reading the .NET install folders (below the root of the .NET that runs the guard, `/usr/share/dotnet`, `/usr/lib/dotnet` or `~/.dotnet`) is no such use: with `Read`, `Glob`, `Grep`, or a shell command of `ls`, `cat`, `grep`, `head`, `tail`, `wc` or `sha256sum`. Below a root inside the home folder that means only its install folders, such as `packs`, `sdk` and `shared`. Writing there stays one. With `--builds bwrap` a shell command is held neither to the list nor to the path rule (criterion 36); the file tools' paths are refused as always.
- [ ] 47. (The number follows criterion 46.) Given a call of setups, a stage, `--reference`, `--reference-spec`, `--spec-test`, `--review-test` or `--spec-review-test`, then before its first session the runner builds a trivial project where the builds of the call run and, if a Claude model takes part, makes one guarded session in Claude Code for each mode its Claude sessions use (without skills, handoff, continuous), against a mock model of its own, each running one Bash command. It stops before any session of a model if the build fails, a command is not in the guard log or did not succeed, or one of these sessions does not end as completed.

### Reference, judging, report
- [ ] 13. Given `--reference`, then Fable at high effort solves the ticket with its approved spec, with skills and without the hidden tests, and fresh Fable sessions at high effort review it until one finds nothing Critical or Important, at most 4 rounds. Its solving session gets the brief of criterion 35, as a continuous worker, and a last reply of `BLOCKED` stores no reference. Otherwise no reference is stored and the ticket is not used until a person has looked. A stored solving run whose run key still matches (criterion 11; this key covers the review prompt and the review rules too) is checked again with its stored reviews, with no new solving or review session. A rejection from the stored reply, result or review verdict stays until its run folder under `bench-results/references/` is deleted; the grade of the change alone is measured anew. A solving run with a hole in the guard (criterion 12) judges nothing: the stored reference is left as it was, and the next call solves the ticket again.
- [ ] 14. Given `--judge`, then Fable scores passing changes from 1 to 5 by the rubric, blind, with the ticket and its approved spec, in groups of at most 4 that always include the reference. The judge is not told which change that is. A change is scored once.
- [ ] 15. Given the report, then it shows per setup and tier: passes out of the runs made, runs with a call for a path outside that was refused or has no result, failures per reason, the last replies of writers with skills (`READY`, `BLOCKED`, none readable), the runs that passed but did not follow the workflow, with skills the review method and the number of reviews, the mean score beside the reference's, and per role and model the tokens per run with one weighted figure (cost at API prices; none for local models). It names those calls for each run that has any, and each hole in the guard, those of reference runs too.
- [ ] 16. Given resumed sessions, then their running totals are counted once.

### Approved specs and the spec test
Numbers 48 to 53 follow criterion 47.
- [ ] 48. Given a ticket, then its approved spec is `spec.md` in its ticket folder. Every writing run of the ticket, with and without skills, its reviewers without skills, its judge and its reference solution get that same text. With skills the reviewers read the spec file in the copy as the writer left it, as in real work. Without it, no writing run, `--reference` or review of that ticket is made.
- [ ] 49. Given `--reference-spec`, then Fable at high effort writes the ticket's spec with skills, as a spec test run does but told to write no design, slices or plan, to name nothing new and, for a tier 5 ticket, no cause, and fresh Fable sessions at high effort review it until one finds nothing Critical or Important, at most 4 rounds. Else no spec is stored and the ticket is not used until a person has looked. An existing `spec.md` is never overwritten.
- [ ] 50. Given `--spec-test` with setups, each with skills, then each writes a spec from each named ticket, else from all tickets, 3 repeats, in a copy of the ticket's start that holds the ticket and no approved spec, hidden test or reference. Its spec reviews get the ticket. No code is built or graded. A run whose session ends with no spec file is stored as failed, and so is one that reaches a cap or time limit; a failed run is not judged. Its results are kept apart from the writing runs'. A setup without skills is refused.
- [ ] 51. Given `--judge`, then Fable at high effort also scores the specs of the spec test from 1 to 5 by a rubric of their own, blind as in criterion 14: in groups of at most 4 that always include the ticket's approved spec, under letters and not told which that is, each spec without its design, slices and plan. A spec is scored again only when it, the ticket, the approved spec, the rubric or the judge model changed.
- [ ] 52. Given the report, then a part of its own shows the spec test. Its leaderboard orders the setups by mean score over 3 runs of all 15 tickets, a failed run or one without a finished spec review counting 0, then by fewer tokens; a setup with a run missing or unscored has no rank, and the approved specs' mean score stands beside. Per setup and tier it shows runs made, runs with a spec, the mean score and how many are scored, the runs whose spec review was not finished, and tokens, calls for a path outside and holes in the guard as in criterion 15. No winner is recorded, and nothing is added to the writing test's figures.
- [ ] 53. Given the 15 approved specs, then all 15 code references are made new from them (criterion 13). No earlier reference solution is kept or compared, and the planted review cases are made new on top of the new references (criterion 27).

### Screen round, first stage: the wrappers without skills
- [ ] 17. Given `--wrappers` with a list of wrappers and a list of local models, then each wrapper runs each model once on each of the four screen tickets, without skills or reviewer, everything else the same. A Claude model is refused, and so is a call that names no model.
- [ ] 18. Given a session of a local model, then inside its sandbox no command or path is restricted, and the wrapper has no user settings, instruction files of the user, memory, MCP or web.
- [ ] 19. Given a local model, then of the model server's failures only these stop the runner: it cannot be reached, it stops, or it cannot load the model. An error the model's output causes fails the run. A prompt the server refuses as too long is the context limit, and no wrapper reaches the server in a way that cuts a prompt without saying so. Each wrapper is probed for compaction: at a context of 64,000, after several turns and then an answer that reports 60,000 input tokens, its next request asks for a summary or no longer holds one of the earlier messages.
- [ ] 20. Given a `--wrappers` call has made its runs, then its report shows per wrapper and model the passed runs, failures per reason, turns and tokens, counted alike for every wrapper, and per wrapper the API, tool names and sampling fields of its runs' first requests.
- [ ] 21. Given the screen round, then the wrappers are ordered by counted runs over both halves and all named models (without skills the passed runs, with skills those that passed and followed the workflow); in a tie a free, open-source wrapper (OpenCode, Codex CLI, Pi, Qwen Code, Goose) comes before Claude Code, and among those the one with the fewest tokens over its counted runs comes first. The finalists are the first two with a counted run, and the third if it has one and at most 1 fewer than the second. Neither screen report names a winner.

### Screen round, second stage: the wrappers with skills
Numbers 31 to 33 follow criterion 30: numbers are never changed.
- [ ] 31. Given `--wrappers-skills` with a list of wrappers and a list of local models, then each wrapper runs each model once on each of the four screen tickets with skills, by handoff and without a separate reviewer. Everything else is as in the first stage, and it is refused as criterion 17 refuses.
- [ ] 32. Given a session of a local model with skills, in any wrapper, then it has the copy's instructions and skills. In a continuous run it can also start subagents with a context of their own, which run on that local model in the same sandbox. A wrapper that cannot give subagents runs the handoff only. A wrapper other than Claude Code gets its subagents only as a finalist, after the screen.
- [ ] 33. Given a `--wrappers-skills` call has made its runs, then its report shows what criterion 20 shows, the number of reviews, and apart from the counted runs those that passed but did not follow the workflow. It names no winner.

### Finals
Numbers 39 and 40 follow criterion 38.
- [ ] 39. Given `--finals` with the screened wrappers and local models, then each finalist of criterion 21 runs each model on each of the four screen tickets 2 more times without skills and 2 more times by handoff (the screen run is the first of 3) and, where it has subagents, 3 times as a continuous worker. While a screen result is missing or outdated it makes no run, and so while a finalist's subagents are not yet built or ruled out; it then names the finalists. It skips a model and half in which no finalist passed a screen run. It is refused as criterion 17 refuses, and with fewer than two wrappers.
- [ ] 40. Given a `--finals` call has made its runs, then its report shows the screen order, the finalists and, per finalist, what criteria 20 and 33 show for its 3 runs, the two review methods side by side. It records two winners apart, by the order of criterion 21: without skills from the finalists' runs without skills, with skills from their handoff runs. A half with a missing result or no counted run names none and leaves an earlier record as it was. The report says what was skipped. It shows the mean blind score per method and says, per model class and context size, whether handoff was as good as the continuous worker: at most 2 fewer passed runs of 24 and a mean blind score at most 0.5 lower. A later setup with a local model that names no wrapper uses the winner of its kind, or Claude Code while there is none.

### Sandbox
- [ ] 22. Given a session of a local model, or a build or test of a copy that holds code a local model wrote, then it runs in a new sandbox made from a prepared template, which shares only that one folder. Every other build or test the runner starts runs so too, unless `--builds local` (criterion 30) or `--builds bwrap` (criterion 36) is given. Criteria 23, 24 and 26 are about this sandbox; criterion 36 says what holds in bubblewrap instead.
- [ ] 23. Given such a sandbox, then a session's only network target is the runner's model proxy, which passes only the two model calls, and a build or test has no network target.
- [ ] 24. Given the runner has made a sandbox, then before using it, it removes the instruction files above the shared folder and checks that the sandbox is closed as criteria 22 and 23 say. If a check fails, it stops and stores nothing.
- [ ] 25. Given a session of a local model has ended, then the runner trusts nothing in a folder the sandbox could write: it takes only the plain files into a fresh repository, with every instruction and settings file as in the start, and never runs anything on the computer in such a folder. One exception: between two local sessions of a handoff, the next reviewer's duplicate is made by copying plain files, `.git` with them (criterion 37).
- [ ] 26. Given a ticket's first run with a template, then the ticket's unchanged start must build in the sandbox; else the runner stops and says to prepare the template again.

### Review test
- [ ] 27. Given the review cases, then each of the four review tickets (tier 1 and `3-3-loan-limit`) has, beside its approved spec, three fixed changes: the reference (clean) and the reference with one of two planted defects. A planted one fails at least one hidden test, the self-test verifies this, and a fresh reviewer confirms the cases.
- [ ] 28. Given `--review-test` with a list of models, then each reviews each of the 12 cases 3 times without skills, each time in a fresh session that gets what a reviewer gets in a run, and as often with skills (criterion 34). Nobody fixes anything.
- [ ] 29. Given the report, then it shows per model, level and wrapper, without skills and with skills apart: planted defects found (of 24), findings that name no planted defect, clean cases answered "Not clean" (of 12), failed reviews and tokens. Fable decides whether a finding names the planted defect. Without and with skills each is a leaderboard, ordered by the most planted defects found, then fewer clean cases answered "Not clean" or with a failed review, fewer failed reviews, fewer findings that name no planted defect, and fewer tokens; a row with a review missing or not yet judged has no rank. The owner picks the code reviewer of a chain from these figures.
- [ ] 34. Given `--review-test`, then each model also reviews each of the 12 cases 3 times with skills, with the reviewer prompt of a with-skills chain (criterion 37) instead of the bench review prompt: 72 reviews per model, 36 without skills and 36 with. The two are never added up. A local model reviews with skills in the wrapper of the recorded winner with skills. (Number 34 follows criterion 33.)

### Spec review test
Numbers 54 to 56 follow criterion 53.
- [ ] 54. Given the spec review cases, then each of the four review tickets has three fixed specs: its approved spec (clean) and that spec with one of two planted defects, each described in one line. A planted defect is a requirement of the ticket missing or contradicted, a criterion that cannot be tested, or behaviour out of scope. A fresh reviewer confirms the cases, and the self-test verifies that each still applies to the approved spec.
- [ ] 55. Given `--spec-review-test` with a list of models, then each reviews each of the 12 specs 3 times with skills (36 reviews per model), each time in a fresh session that gets the reviewer prompt a with-skills chain gives for a spec, the ticket, and a line that the spec has no design, slices or plan on purpose. Nobody fixes anything. A local model reviews in the wrapper of the recorded winner with skills.
- [ ] 56. Given `--judge` and the report, then Fable decides whether a finding names the planted defect, and a leaderboard of its own shows per model, level and wrapper: planted defects found (of 24), findings that name no planted defect, clean specs answered "Not clean" (of 12), failed reviews and tokens. It orders by the most planted defects found, then fewer clean specs answered "Not clean" or with a failed review, fewer failed reviews, fewer findings that name no planted defect, and fewer tokens; a row with a review missing or not yet judged has no rank. It is never added to the review test's figures. The owner picks the spec reviewer of a chain from it.

### Writing leaderboard
Number 57 follows criterion 56.
- [ ] 57. Given the report, then a leaderboard of the writing test shows, without skills and with skills apart, one row per setup and place, ordered by counted runs of repeats 1 to 3 (without skills the passed runs, with skills those that passed and followed the workflow), then by fewer tokens over the counted runs. A setup whose ladder is not finished has no rank. It names no winner and changes no recorded winner, screen order or finals.

### Writer with skills
- [ ] 35. Given a writer's session with skills (the first, or a fresh one after a handoff review), then its prompt is the worker brief of `coordinating-subagents` (its Prompt template), each line filled from the ticket as [rules.md](work/rules.md) says, it follows the full workflow of the copy's skills from the approved spec on (plan, code, every review; it writes no spec), leaving out only pull request, CI, tracker and answers to questions, and its last reply is one line, `READY` or `BLOCKED <what it needs>` (in a handoff also `REVIEW`, criterion 37), stored with the run. The runner never answers a `BLOCKED`: the run ends there, and it is graded by the hidden tests like any other run. Where the one-ticket trial needed the override in the `reviewing-work` skill for a wrapper, every later handoff run of that wrapper, with every model, has it in its copy, and it is part of their key. No session reviews its own work: a review is another session or a subagent. Without skills nothing changes, and reviewers keep the bench review prompt and its verdict. Only a session under the shell list of criterion 12 (a Claude model without `--builds bwrap`) gets the brief's note that its shell may refuse commands and what to do instead; every other writer's brief lacks the note and is otherwise the same.
- [ ] 37. (The number follows criterion 36.) Given a setup with skills and the handoff, then the writer starts no reviewer. Where the workflow asks for a review, its session ends with one line, `REVIEW` with the kind, the spec and the range. The runner starts a fresh reviewer session (the setup's reviewer, else the same model) with the review prompt of `reviewing-work`, and after it a fresh writer session that gets the brief and the findings and goes on, until `READY`, `BLOCKED` or a cap.
- [ ] 38. Given a setup with skills and a continuous worker, then one writer session does the whole work, and its reviews are subagents of it on its own model. It is refused for a wrapper without subagents and for a setup with a separate reviewer.
- [ ] 41. Given a finished run with skills, then the runner records whether it followed the workflow. It did when all of these hold:
  - its last reply is `READY`, or `BLOCKED` at the review limit (below);
  - it had the reviews of its size (asked for in a handoff, started as subagents in a continuous run), each finished.

  How the reviews count:

  - **Sizes.** A small change, under 200 changed lines, not counting tests and `.md` files, needs `combined`; a larger one needs `plan`, a code review and `final`, and a small change that had these counts too (30 Dec 2026). The code review is `code` with `security`, as `reviewing-work` asks for a change that is not `combined`; where there is no `code` pass, a larger change needs two `combined` reviews, one for each of two slices or more.
  - **Finished.** A review is finished when it ended clean or reached the limit of 5 passes, its first pass, its `fix` passes and, for `code`, the `security` review counted together. A finding fixed word for word without a `fix` pass leaves its review not clean, as the runner cannot tell it from another fix. For a wrapper read at the proxy, two reviews with the same prompt count as one.
  - **At the limit.** A run whose last review is not clean at its fifth pass and that ends `BLOCKED` there followed the workflow if the reviews of its size up to that one are there and finished: a fifth pass that is not clean never makes a run not followed (SFGR-618).

  Rankings with skills count runs that passed and followed; reports show passed but not followed in a column of its own. The one-ticket trial uses the same flag.

### Records and the campaign
- [ ] 42. Given a run, then its sessions and the run store their wall time; a local run also stores Ollama's version, and the proxy writes one line per request: path, prompt tokens, output tokens, milliseconds, status (at most 10,000 lines per session, then a count of the rest; a path is cut at 200 characters). Reports name differing Ollama versions.
- [ ] 43. Given a session in Claude Code, then the runner stores the tools, MCP servers, slash commands, skills, plugins and agents of its first transcript line and stops when one differs from the fixed list of its mode (without skills, handoff, continuous, or judging, without tools). Once per machine the yardstick launch runs against the mock server, and the first request's system text and tools are compared between cloud and PC, after the version in the billing line is replaced and the two Windows paragraphs of the Bash tool's description are removed (only their exact text; another wording gives another hash). A change to `ClaudeCommand.cs` or `PassedVariables.cs` outdates the results of Claude setups.
- [ ] 44. Given the campaign (trial, screen, finals), then it runs from a worktree at a tagged commit, and each report prints the commit, the key hashes of the tickets and one hash for each different set of the copy's skills.
- [ ] 45. Given `--rehearse`, then each wrapper runs once without skills and once in each skill mode built for it, on `3-1-tool-condition` with `gpt-oss:20b@nothink` unless another ticket or local model is named, with short turn and time limits that leave the benchmark's own as they are. A setup fails if its run is stopped or not stored, the wrapper or the model server broke, or the model gave no output; a task not solved is no failure. A failed setup does not stop the others. A summary names every setup, and the exit code is not 0 if one failed. Each call runs everything afresh and keeps its results apart from the benchmark's. With `--list` the setups are only named.
- [x] 46. Given a copy with skills, then its `AGENTS.md` is the repository's file without the line that starts with `"Start as master session` and without the `## First session` section (none in a project that has done its setup, project-setup step 7), everything else as it is; the stripping fails loudly unless the line is found once and the section at most once, and the run key of a run with skills holds the text the copy gets, so such a stored result is outdated (criterion 11).

### Where builds run
- [ ] 30. Given `--builds local`, then the builds and tests the runner starts run on the computer, in a throwaway duplicate. It is refused for a setup or review with a local model. Results and reviews are kept in folders of their own for each place (the computer, the sandbox, bubblewrap), which a run elsewhere never empties or overwrites, and results built in different places are never added up. Given `--regrade`, then stored results built on the computer that are still current are graded again in the sandbox from their stored change, without a new session, and stored as sandbox results; reviews are not.
- [ ] 36. (The number follows criterion 35.) Given `--builds bwrap`, on Linux, then every build and test the runner starts, and every shell command a Claude model gives, runs in a new bubblewrap sandbox; Claude Code and its file tools stay outside. The guard refuses no shell command for what it says and judges no path in it; it still refuses a call when it fails itself. The prompt tells the model that each command starts in the copy and that what it leaves outside the copy, in `/tmp` too, is gone when it ends; with skills it says instead that commits work and that `TMPDIR` names the session's temporary folder, which is kept. Inside there is no network (no proxy, no loopback of the computer, no DNS), and of the computer's files only the system's programs, the NuGet packages and the copy (with skills also `origin` and the session's temporary folder). Without skills only the copy, without its `.git`, can be written; with skills the copy with its `.git`, `origin` and the temporary folder, but never `.claude`, `.githooks`, the root's `tools/` or git's settings and hooks. No variable of the user is handed in, and nothing a command starts outlives it. The project's check and `dotnet test` pass inside. Before a session and before each build the runner checks from inside that this holds, and before a ticket's first session that its unchanged start builds there; if not, it stops and stores nothing. It is refused for a setup, reference or review with a local model, and on another system than Linux. Known limits, which the README states: the kernel is shared with the computer; CPU, memory and disk are not limited; Read, Edit, Write, Glob and Grep are held only by the guard of criterion 12.

## Design

```
tools/model-bench/
  ModelBench/  ModelBench.Tests/    the runner, a console program, and its tests
  README.md  review.md              review.md: the bench review prompt
  writer.md  writer-skills.md        the writer's prompt without skills; with skills, the brief of criterion 35
  spec-writer.md                     the brief of the spec test
  judge-spec.md                      the rubric of the spec test
  project/                          Toolshed: solution, src/, tests/
  tickets/<tier>-<n>-<name>/
      ticket.md                     the task, what a spec test's model gets
      spec.md                       the approved spec, what a writing run gets too
      start.diff                    optional: plants a bug in the project
      hidden/                       tests, copied in for grading
      reference.diff                the accepted solution
      planted-<n>.diff and .md      first tickets: a defect on top of the reference, and one line naming it
      spec-planted-<n>.diff and .md first tickets: a defect in the approved spec, and one line naming it
```

- A setup is `writer[@level]`, an optional `reviewer[@level]`, skills yes or no, with skills the review method (handoff if none is named), and the wrapper of its local roles. A level is an effort (`low` to `max`) or, for a local model, thinking on or off. A missing level is the lowest.
- A ticket's start is the project plus the repository's build rules plus the ticket's `start.diff`. Grading builds a fresh copy of it with the model's `src/` and the hidden tests.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build; with skills 6 times those turns and 4 times those minutes for a whole run.
- Results are files in `bench-results/` (not committed): one folder per ticket, setup and repeat with the result, the transcripts, the change, the check log and, for a local run, the request log, under `runs/` for sandbox builds, `runs-local/` for builds on the computer and `runs-bwrap/` for builds in bubblewrap. Reports are built from these.
- Local models are reached through a small proxy of the runner, which sets thinking, counts tokens and refuses the one API that cuts long prompts silently. Ollama stays on Windows; only the proxy talks to it.
- Score rubric, against a solution you would accept unchanged: 5 as good or better; 4 small style or naming gaps; 3 works but clearly harder to maintain or untested edges; 2 a defect the tests missed or unasked changes; 1 would be rejected in review.

- Spec rubric, against a spec you would accept unchanged: 5 as good or better; 4 gaps in wording only; 3 one error; 2 two or more errors; 1 misses the task. An error is a requirement of the ticket, or an edge case that follows from it, that is missing or contradicted, a criterion that cannot be tested, or behaviour that is out of scope.

| Tier | Kind of work | Tickets |
|---|---|---|
| 1 | One-line bug | late fee charged on the due day; search misses other capitals; a returned tool stays unavailable |
| 2 | One function from a clear rule | read opening hours; due date skips closed days; late fee with grace days and a cap |
| 3 | Change across files | tool condition from catalogue to saved file; member discount with the fee rules in one place; loan limit on borrowing and reserving |
| 4 | State, errors, concurrency | reservations queue and expire; saving survives a half-written file; reminders sent once, with retries |
| 5 | Symptom only, find the cause | "charged twice"; "reservations vanish after a restart"; "overdue list is wrong around midnight" |

## Slices
One slice is one task of the [plan](work/plan.md), with the same number, and one pull request. Tasks 0a, 0b and the runs are done on a computer and have none. Task 42 is one pull request per wrapper, Task 49 one per finalist.

| Stage | Tasks | Criteria |
|---|---|---|
| 1 | 3B bubblewrap for cloud runs; 11 to 15 the project; 1 copy; 2 session; 2A no access tokens; 3 stored result; 4 grading; 5 limits and repeats; 6 shell list; 7 outside paths; 7A refused calls and holes; 7B absolute paths for `dotnet`; 16 self-test; 18 to 21 the four first tickets; 23 report; 23R the first run (choice A) | 1 to 4, 6, 9 to 12, 15, 16, 30, 36 |
| 2 | 8 reviewer; 10 with skills; 17 reference; 17A stored reference run; 22 ladder; 24 scores; 25 to 35 the other tickets; 53 reading the .NET folders | 3 to 5, 7, 12 to 15, 35 |
| 3 | 0a sandbox check; 3A sandbox for builds, `--regrade`; 9 local models; 0b wrapper check; 9A to 9F one wrapper each; 23A first stage; 39 second stage; 40 full workflow; 41 handoff; 42 skills in five wrappers (replaces 38); 43 screen round and finals; 44 one-ticket trial; 45 workflow followed; 46 records of a run; 47 Claude Code's launch; 48 campaign; 49 the finalists' subagents; 24A review cases; 24B review test; 50 the chain's review prompt with skills; 51 bubblewrap with skills; 52 the screen tickets; 54 the rehearsal; 55 the copy's AGENTS.md without the start lines; 56 start check; 58 workflow followed needs the security review and finished reviews; 37 resume for the winners; 59 to 62 the approved spec in writing runs, prompts, workflow followed and judge; 63, 63A, 64 to 67 and 67A the spec test and `--reference-spec`; 68 the 15 approved specs; 69 the 15 new references and review cases; 70 to 75 the spec review test; 76 the order of the review test's leaderboards; 77 the writing leaderboard | 3, 4, 7 to 11, 13 to 15, 17 to 35, 37 to 57 |
| 4 | The review test and spec review test runs (their tasks are in stage 3) | 27 to 29, 34, 54 to 56 |
| Last | 36 the full run and the comparison | all |
