# model-bench

## Description
Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? A repeatable benchmark runs a coding tool headless on 15 tickets of an invented C# project, grades each result with hidden tests and compares it with a Fable reference. A writing run gets an approved spec with its ticket. Four tests run with this repository's skills, and each has one leaderboard of its own: the writing test shows how well a setup writes code, the spec test how well a model writes a spec, the review test how well it reviews code, and the spec review test how well it reviews a spec. The aim in the end is a chain that may use up to four different models, one for each test: writing the spec, reviewing it, writing the code and reviewing it.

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

- **A. A small first run after stage 2** (after stage 1 until SFGR-642). `haiku@low` and `sonnet@low`, with skills (without them until SFGR-642), on the three tier 1 tickets and `3-3-loan-limit`, 3 repeats: 24 runs. It shows which of them passes one-line bugs and one change across files, at what token cost, and it tries the runner on real sessions before the large run. It shows no quality score, nothing about separate reviewers or local models. It needs no sandbox and no PC: any computer with Claude Code signed in, also a cloud session. Its builds run on that computer (criterion 30) or, in a cloud session, in bubblewrap there (criterion 36). It is a trial: a later change to the runner's rules makes its results outdated, so they may not appear in the final comparison, and its tokens are then spent for the early look alone. Since 31 Dec 2026 its runs are writing runs, which need the approved specs of its four tickets: where it has not been made yet, it waits for Tasks 59, 60, 63 to 65 and 68 (SFGR-620).
- **B. Nothing is run until everything is merged** (the position of 2026-12-25). Not chosen.

## Writing and spec are tested apart
A writing run no longer writes its own spec: every writing run of a ticket, a fallback run without skills too, gets the same approved spec, so its grade says how well the model writes code. The spec test asks each model for a spec from the same ticket and has a blind judge score it beside that approved spec (SFGR-620, 31 Dec 2026).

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
| 1 | Project, runner for Claude models without skills, 4 tickets, report | Nothing on its own since SFGR-642: without skills a setup runs only as a fallback | No |
| 2 | Reviewer, with skills, Fable reference, blind scores, ladder, the other 11 tickets | Passes and tokens on 4 tickets (choice A; since SFGR-620 it waits for their approved specs); all 15 tickets and every setup, for Claude models (with skills the workflow's reviews are waived there; the continuous worker and the handoff come in stage 3) | No |
| 3 | Sandbox, local models, six wrappers, the spec test and the approved specs, a one-ticket trial, then the screen round and the finals | Local models; the spec test; all six wrappers screened with skills, the best compared with 3 runs, and the two review methods | Yes |
| 4 | Review test; spec review test | How well each model reviews code and specs | For local models |
| Last | The full run, in two parts that may run side by side: the setups of Claude models in cloud sessions (`--builds bwrap`), the setups with a local model on the PC; Fable writes the one comparison, a fresh Fable session reviews it | The answer to the question above | Partly: the local-model part only |

## Scope
In:
- An invented C# project (a neighbourhood tool library, "Toolshed") and 15 tickets in 5 tiers, 3 per tier, each run 3 times (the screen round runs once). All of it is files in this repository.
- Claude models in Claude Code on the normal login. Local models through Ollama, in one of six tools (the "wrappers"): Claude Code, OpenCode 1.19.6, Codex CLI, Pi, Qwen Code, Goose. A screen round runs all six once per ticket, with skills. The best go on to the finals, with 3 runs per ticket.
- A sandbox (Docker Sandboxes, `sbx`) around every session of a local model and every build of code it wrote.
- For runs of Claude models on Linux, such as a cloud session: a smaller sandbox (bubblewrap) around every build, test and shell command, not around Claude Code itself (criterion 36).
- Setups: one session; one session with self-review (a fresh session of the same model); writer plus a different reviewer. Each runs with skills; without them a setup runs only as the fallback of criterion 61. With skills the reviews are those the workflow asks for, by handoff (criterion 37) or by a continuous worker (criterion 38), and a setup without a separate reviewer is the self-review. Without skills such a setup is one writer session and a fresh self-review session of the same model.
- With skills: the repository's full way of working (`CLAUDE.md`, `AGENTS.md`, `.claude`, the scripts its skills run, subagents). No plugin. Without skills, which only a fallback does: bare. With skills the writer is a sub-session of a coordinating session: it gets the worker brief of `coordinating-subagents`, filled from the ticket, follows the full workflow as a real worker does from the approved spec on (plan, code, reviews) and ends with one line, `READY` or `BLOCKED` (criterion 35).
- An approved spec per ticket, written by Fable and approved by the user, which every writing run gets (criterion 48).
- A spec test: a model writes a spec from a ticket, with skills, and Fable scores it blind beside the approved spec (criteria 50 to 52). It is its own command with its own results and leaderboard.
- A review test: every model reviews the same fixed changes, some clean, some with a planted defect, with skills; without them only as the fallback of criterion 62.
- A spec review test: every model reviews the same fixed specs, some clean, some with a planted defect, with skills (criteria 54 to 56).

What replaces real work with skills: the ticket file is the tracker, a throwaway repository on disk replaces GitHub, nobody answers questions. So no user accepts anything during a run (the spec it gets was approved beforehand), and there is no pull request, review comment or CI. Only these are left out. A `BLOCKED` reply is not answered either: the run ends there.

Out: a real tracker or remote, publishing results, Claude models in another wrapper, comparing wrappers with a separate reviewer, OpenCode 2, sandboxes other than these two, Claude Code itself inside bubblewrap, limits on CPU, memory or disk there.

Decided by the owner:
- 15 invented tickets, 5 tiers, 3 repeats; lowest level first, a setup stops after the first tier it fails.
- Quality counts, never time. The measure for Claude models is tokens.
- No local model is picked before it is benchmarked: the commands take the model names, and there is no default. Only the rehearsal (criterion 45) has one: its runs give no result of the benchmark (30 Dec 2026).
- Fable writes the comparison of the results and is its reviewer.
- The superpowers plugin is not part of the with-skills setup.
- With skills a run follows the full workflow as a real worker would: spec, plan and reviews (since 31 Dec 2026 a writing run gets its spec approved and writes none; see the last points). Only what cannot exist in the benchmark is left out: pull request, CI, tracker, answers to questions. The higher token cost is accepted (30 Dec 2026).
- Fable at high effort makes and reviews every reference, and Fable is the judge: it scores the changes and matches the review test's findings (27 Dec 2026).
- A sandbox around every local model, which reaches only the model server.
- Everything is public, hidden tests and references included. Future models may be trained on them.
- The spec test is separate from the writing test (31 Dec 2026, SFGR-620). All writing runs get the same approved spec per ticket. The spec test runs on its own, from the same tickets, judged against a Fable reference spec that the user approves. The order is the one under "Writing and spec are tested apart", and all 15 code references are made new. It replaces the spec score of SFGR-619, which was never merged, and is done before the one-ticket trial.
- After the first version of that change (31 Dec 2026, SFGR-620): the judge of specs is blind like the judge of code and is not told which spec is the approved one. The spec test runs only with skills, as a spec is mainly what the workflow asks for. It has its own leaderboard, as the review test and the writing test have, since the aim in the end is a chain that may use up to four different models, one per leaderboard (spec writing, spec review, code writing, code review). Reviewing a spec is a test of its own, next to the code review test, with its own leaderboard. Design is scored nowhere else: the spec test is enough.
- Skills only (31 Dec 2026, SFGR-642): the benchmark measures how we work and takes fewer runs, so all four tests run with this repository's skills. In coding runs and the code review test, a setup that fails nearly everything with them is run again without, and the report shows both. Each test has one leaderboard, of its runs with skills; runs without skills exist only as this fallback, are shown apart only where one ran, and count in no order. This replaces every earlier point that asks for runs or reviews both without and with skills; for the rehearsal see the choices below.
- The choices of SFGR-642 (31 Dec 2026):
  - Fails nearly everything: fewer than 1 in 5 runs passed; in the review test at most 17 of the 90 planted defects named (4 of 24 until SFGR-703).
  - The fallback of coding runs is for the ladder, the screen and the finals. A call with named tickets has none, so neither has the one-ticket trial.
  - A call of setups refuses a setup without skills, and `--wrappers` is removed: without skills runs only come from the fallback.
  - A setup without a separate reviewer falls back to one writer session and a fresh self-review session of the same model, without skills, since the comparison is unequal without the fresh review session.
  - The first run (choice A) is made with skills, and the one-ticket trial drops its half without skills.
  - The rehearsal is no result and keeps running each wrapper without and with skills.

Assumptions, for the owner to change:
- The runner is C#, like the repository's other tools for builds and pull requests.
- A writing call of setups without `--ticket` and with fewer than 3 repeats runs tier 1 alone (SFGR-710): no tier is passed without repeats 1 to 3, and a setup stops after the first tier it does not pass (criterion 5). It holds also where repeats 1 to 3 of tier 1 are stored, as a call decides from the runs it plans. The other way would be all 5 tiers with no pass or stop.

Open decisions (SFGR-700), each with its default:
- Where Ollama's settings are read, as its API does not give them. Default: on Windows the system's and the user's environment variables, on Linux the running server's process, else the `ollama` service's settings (criterion 75).
- How a cloud session hands out its files. Default: `--pack` writes `results.zip`, without transcripts and logs, and the session sends that file in the chat (criterion 77).
- User names and paths in stored files. Default: they stay as they are, and the README lists them for SFGR-695 to remove (criterion 78).

Decided by the owner on the reports (2 Jan 2027, SFGR-710):
- The review leaderboards' tie band is 0.3 of the score they show, as the other leaderboards take 0.3 of theirs. With 3 repeats of every case that score moves in steps of 0.5, so only equal scores tie and the band tells only with further repeats (criteria 29 and 56).
- Further repeats count in every figure and leaderboard, but not in a tier's pass, where a setup stops, the fallbacks or which runs and reviews a rank needs made (criterion 109); a further one that is made still needs its score or judging, else its row loses the rank.
- Fewer than 3 repeats are allowed in all four tests, and a row without its 3 has no rank (criteria 80, 107 and 109).
- The orders of the screen and the finals, which are no test's leaderboard, stay: tokens of counted runs alone (criterion 21) and no detail table.

## Areas

The acceptance criteria are in these files, with the decisions and assumptions that belong to one area. Every criterion keeps its number across them. They are parts of this one spec: at finalize each is finalized in place.

| Area | Criteria |
|---|---|
| [Tickets and running](running.md) | 1 to 12, 47, 59 to 61, 66 to 68, 93, 94, 107 to 109 |
| [Writer with skills](with-skills.md) | 35, 37, 38, 41, 86 to 92, 99 |
| [Reference, judging and report](judging-report.md) | 13 to 16, 57, 58, 100, 103 to 106 |
| [Approved specs and the spec test](spec-test.md) | 48 to 53 |
| [Review test and spec review test](review-tests.md) | 27 to 29, 34, 54 to 56, 62, 69 to 73, 79 to 85, 95 to 98, 101, 102 |
| [Screen round and finals](wrappers.md) | 18 to 21, 31 to 33, 39, 40 |
| [Sandbox and builds](sandbox.md) | 22 to 26, 30, 36 |
| [Records and the campaign](campaign.md) | 42 to 46, 63 to 65, 74 to 78 |

## Design

```
tools/model-bench/
  ModelBench/  ModelBench.Tests/    the runner, a console program, and its tests
  README.md  review.md              review.md: the bench review prompt, of a fallback without skills
  writer.md  writer-skills.md        the writer's prompt in a fallback without skills; the brief of criterion 35, with skills
  spec-writer.md                     the brief of the spec test
  judge-spec.md                      the rubric of the spec test
  project/                          Toolshed: solution, src/, tests/
  tickets/<tier>-<n>-<name>/
      ticket.md                     the task, what a spec test's model gets
      spec.md                       the approved spec, what a writing run gets too
      final-spec.md                 the finalized spec of the reference, what the review test shows (criterion 85)
      start.diff                    optional: plants a bug in the project
      hidden/                       tests, copied in for grading
      reference.diff                the accepted solution
      planted-<n>.diff and .md      each ticket: a defect on top of the reference, and one line naming it
      spec-planted-<n>.diff and .md each ticket: a defect in the approved spec, and one line naming it
```

- A setup is `writer[@level]`, an optional `reviewer[@level]`, the skills with their review method (handoff if none is named; a call refuses a setup without them, criterion 60), and the wrapper of its local roles. A level is an effort (`low` to `max`) or, for a local model, thinking on or off. A missing level is the lowest.
- A ticket's start is the project plus the repository's build rules plus the ticket's `start.diff`. Grading builds a fresh copy of it with the model's `src/` and the hidden tests.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build; with skills 6 times those turns and 4 times those minutes for a whole run, though not for a review of a review test (criterion 101).
- Results are files in `bench-results/` (not committed): one folder per ticket, setup and repeat with the result, the transcripts, the change, the check log and, for a local run, the request log, under `runs/` for sandbox builds, `runs-local/` for builds on the computer and `runs-bwrap/` for builds in bubblewrap. Reports are built from these.
- Local models are reached through a small proxy of the runner, which sets thinking, counts tokens and refuses the one API that cuts long prompts silently. Ollama stays on Windows; only the proxy talks to it.
- Score rubric, against a solution you would accept unchanged: 5 as good or better; 4 small style or naming gaps; 3 works but clearly harder to maintain or untested edges, or an unasked extra that leaves the asked and the existing behavior unchanged; 2 a defect the tests missed while the ticket is still largely solved, or an unasked extra that changes the asked or the existing behavior where a caller can see it; 1 does not solve the ticket or breaks something else. Where a change fits more than one score, the worst fault sets the score: give the lower one. Code that the ticket's solution needs is no extra. Style means fitting the surrounding code in the files shown; a different correct design scores the same.

- Spec rubric, against a spec you would accept unchanged, in full in [judge-spec.md](../../tools/model-bench/judge-spec.md): 5 as good or better; 4 small gaps that would not change what gets built; 3 works, but an edge case that matters is missing, a criterion cannot be tested, it prescribes how to build it, a choice that the ticket leaves open is not named, or it asks for a minor extra, which the ticket neither says nor implies and which does not change what gets built for the ticket's own criteria; 2 a criterion of the ticket is weakened, two of the spec's criteria contradict each other, or it asks for an extra that does change that; 1 would be rejected in review. An edge case that the ticket's feature plausibly has is not an extra. A point the ticket puts out of scope is no open choice: leaving it out or listing it as out of scope is right, deciding it is an extra. The judge ignores any part that only says how it is built, whatever its heading; a criterion is no such part. With more than one fault, the worst one sets the score.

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
| 2 | 8 reviewer; 10 with skills; 17 reference; 17A stored reference run; 22 ladder; 24 scores; 25 to 35 the other tickets; 53 reading the .NET folders; 81 a clean review's Minor findings | 3 to 5, 7, 12 to 15, 35, 59 |
| 3 | 0a sandbox check; 3A sandbox for builds, `--regrade`; 9 local models; 0b wrapper check; 9A to 9F one wrapper each; 23A first stage; 39 second stage; 40 full workflow; 41 handoff; 42 skills in five wrappers (replaces 38); 43 screen round and finals; 44 one-ticket trial; 45 workflow followed; 46 records of a run; 47 Claude Code's launch; 48 campaign; 49 the finalists' subagents; 24A review cases; 24B review test; 50 the chain's review prompt with skills; 51 bubblewrap with skills; 52 the screen tickets; 54 the rehearsal; 55 the copy's AGENTS.md without the start lines; 56 start check; 58 workflow followed needs the security review and finished reviews; 37 resume for the winners; 59 to 62 the approved spec in writing runs, prompts, workflow followed and judge; 63, 63A, 64 to 67 and 67A the spec test and `--reference-spec`; 68 the 15 approved specs; 69 the 15 new references and review cases; 70 to 75 the spec review test; 76 the order of the review test's leaderboards; 77 the writing leaderboard; 78 the check of the approved criteria; 79 the check of the findings on clean cases; 80 what the screen tickets test; 87 context, graphics card and time of a run | 3, 4, 7 to 11, 13 to 15, 17 to 35, 37 to 57, 58, 63 to 65 |
| 4 | The review test and spec review test runs (their tasks are in stage 3) | 27 to 29, 34, 54 to 56 |
| Last | 36 the full run and the comparison | all |
| SFGR-662 (belongs to stage 3) | 88 a run refuses a too small context | 66 to 68 |
| SFGR-700 (belongs to stage 3) | 97 records for a later comparison | 74 to 78 |
| SFGR-703 (belongs to stage 3) | 98 to 101 planted cases on the other 11 tickets; 102 the self-test asks them of all 15 | 27, 54 |
