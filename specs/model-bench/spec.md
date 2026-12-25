# model-bench

## Description
Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? A repeatable benchmark that runs Claude Code headless on tickets of an invented project and compares the results with an Opus reference.

## Scope
In:
- An invented C# project (a neighbourhood tool library, "Toolshed") and 15 example tickets in 5 tiers, all in this repository as files.
- Claude models on the normal login, local models through Ollama.
- Setups: one session, one session with self-review (a fresh session of the same model), and writer plus a different reviewer.
- With skills: the full way of working, for writer and reviewer alike: the repository's `CLAUDE.md`, its `.claude` folder (with its own `writing-plans` skill), superpowers and subagents. Without skills: bare.

Stand-ins with skills: the ticket file is the tracker, a throwaway bare repository on disk replaces GitHub, nobody answers questions, and steps that need GitHub or a tracker are skipped. So a result differs from real work: no user accepts a spec or a plan, no pull request, review comment or CI, and a local model also runs the subagents a skill would give to Opus.

Out: a real tracker, a real remote, pull requests, publishing results.

Assumptions:
- Writing a ticket's reference solution (`--reference`) is not a benchmark run: it may happen before the whole feature is merged.
- A setup passes a tier with at least 8 of its 9 runs (3 tickets, 3 repeats).
- The runner is C#, like all code here (`writing-code-well`).
- Everything is public, hidden tests and reference solutions included. Future models may be trained on them; that is accepted.
- `dotnet test` runs code a model wrote, with the user's rights, and can get around the shell list and the path flag. The README says so.

## Acceptance criteria

### Tickets and project
- [ ] 1. Given a ticket, then `ticket.md` has Story, In scope, Out of scope and Acceptance criteria as in `handling-tickets` (no How to test, no Links), and everything its hidden tests check follows from that text and the project. A tier 5 ticket describes only the symptom. A fresh reviewer given ticket, project and hidden tests confirms this before the ticket is used.
- [ ] 2. Given the self-test, then every ticket's start passes the project's check (so no visible test gives the bug away); its hidden tests fail on that start, naming whether by assertion or by missing member; and on the reference solution hidden tests and check pass 5 times in a row.
- [ ] 3. Given a run, then the model works in a new copy outside any repository, with one commit that holds the ticket's start, the repository's build rules and, only for a setup with skills, `CLAUDE.md`, `.claude` and `.githooks`. The copy lies in a work folder outside any repository, with a temporary folder for the session beside it. With skills the work folder also holds the copy's one remote, `origin`, a bare repository with that commit. No ticket folder, hidden test, reference solution or history.
- [ ] 4. Given a session, then it works only in its work folder, with no user settings, user plugins, memory, MCP or web. Without skills it has the listed file and shell tools: no `CLAUDE.md`, skills or subagents. With skills it also has the copy's `CLAUDE.md`, skills and hooks, superpowers at a pinned version that the runner loads, and subagents. What Claude Code always adds (the account email, built-in plugins and skills) is accepted.

### Running
- [ ] 5. Given a setup, then its tiers run in order from 1 and stop after the first tier it does not pass.
- [ ] 6. Given a run, then its result is the files in the copy when the session ends, committed or not and without build output (`bin/`, `obj/`), and it passes only if the hidden tests pass on the model's `src/` and the project's check passes on the whole change with the build rules, check script, `CLAUDE.md`, `.claude` and `.githooks` restored from the start and added `Directory.Build.*`, `.editorconfig` and `.globalconfig` files removed. Any addition that weakens warnings or analyzers fails the check, such as `NoWarn`, `WarningsNotAsErrors`, `TreatWarningsAsErrors`, `RunAnalyzers`, `EnforceCodeStyleInBuild`, `#pragma warning disable` or `SuppressMessage`. Both results are recorded, and whether the model touched any of this.
- [ ] 7. Given a reviewer, then a fresh session, with skills or without as the setup says, gets the bench review prompt, the ticket, the diff and the check result the runner measured, works in its own work folder with a duplicate of the copy and of `origin`, and the writer fixes Critical or Important findings at most 3 times. A review without a readable verdict ends the rounds and is recorded as unreadable.
- [ ] 8. Given a local model, then Claude Code is told the server's context size, and thinking is on or off as the setup says, for writer and reviewer each. Their subagents run on that local model. For a Claude setup, subagents run on the model the skill names, or else the session's; the report names the models used beside the setup.
- [ ] 9. Given a usage limit, then the runner waits and repeats the run. Given a failed login or connection, or a session that cannot start, then it stops with the reason. Neither is stored as a result.
- [ ] 10. Given a model that reaches the turn cap (the session's own turns), the session time cap (its subagents included) or its context limit, or work whose build or tests exceed their time limit, then the run is stored as failed with that reason. Tokens of a call that was cut off are counted from the messages it did send; its weighted figure is unknown, so the report marks a mean that holds such a run as too low.
- [ ] 11. Given a finished run, then it is not run again, unless the ticket, its start, hidden tests, build rules, skills, writer or review prompt, limits, context size or exact model ID have changed, or the shell list or grading rules, or with skills `CLAUDE.md`, `.claude`, `.githooks`, the superpowers version or the exact ID behind a model name that the skills give subagents (the models a run really used are stored for the report only). Runs that differ in any of these are never added up. The Claude Code version is also stored with each run; the report names differing versions but counts their runs together. An unfinished run's result folder and work folders, the reviewer's too, are emptied before it is repeated.
- [ ] 12. Given any run, then a shell command is refused unless it is on a list, for the session and its subagents alike. In both modes `cd` into the copy, `2>&1`, the null device and cutting output with `head` or `tail` are allowed. Scripts of the copy may run only unchanged since the start commit, the check script among them. Without skills the list otherwise only builds, tests or checks the copy. With skills it also has local git work, clone, fetch and push within the work folder, `cd`, build, test and check anywhere in it (temporary clones included), reading and changing files there, and running superpowers scripts. Network tools, package installs and other remotes are never on it. A run in which a file tool or command was given a path outside its work folder (its temporary folder is inside), other than the null device, Claude Code's own output files of that session and reading the superpowers files, is stored as failed and shown as flagged.

### Reference, judging, report
- [ ] 13. Given `--reference`, then Opus at high effort solves the ticket with skills and without the hidden tests, and fresh Opus sessions review it until one finds nothing Critical or Important, at most 4 rounds. If round 4 still does, or the hidden tests or the project's check fail, no reference is stored and the ticket is not used until a person has looked.
- [ ] 14. Given `--judge`, then Opus scores passing diffs in groups of at most 4 that always include the reference, under random letters, by the rubric below. It sees only the changes under `src/` and `tests/`, so that specs and notes do not show the setup. Each score is stored with its judge session, judge model, diff, ticket, reference and rubric, and is scored again only when one of these changed.
- [ ] 15. Given the report, then it shows per setup and tier: passes out of 9, flagged runs, check failures and the number of runs per failure reason, mean blind score beside the reference's score, and per role (a subagent counts to the session that started it) and model the input, output, cache-write and cache-read tokens per run, and their weighted figure: Claude Code's cost at API prices, as a stand-in for usage (none for local models). The README says how to relate it to the limits: read them before and after one large batch with nothing else using the account.
- [ ] 16. Given resumed sessions, then their running totals are counted once, and turns are summed over all calls.

## Design

```
tools/model-bench/
  ModelBench/              the runner, a console program
  ModelBench.Tests/
  README.md  review.md     review.md: the bench review prompt
  project/                 Toolshed: solution, src/, tests/
  tickets/<tier>-<n>-<name>/
      ticket.md            the only thing the model gets
      start.diff           optional: what this ticket changes in the project (plants a bug)
      hidden/              tests, copied in for grading
      reference.diff       accepted Opus solution, src/ and tests/ only
```

- Start of a ticket = `project/` + the repository's `Directory.Build.props`, `.editorconfig`, `.gitignore`, `.gitattributes`, `CodeMetricsConfig.txt`, `SonarLint.xml`, `global.json`, `.githooks/check` + `start.diff`. One copy of the build rules, so the benchmark follows the starter.
- Grading copy = the same start without its test classes (project file, lock file and shared helpers stay) + the model's `src/` + `hidden/`, so that a rightly changed test or signature fails nothing.
- The base project has members, loans, fees, a tool catalogue, simple reservations held in memory and file storage. Bugs are planted by `start.diff`; feature tickets extend what is there.
- Setup = `writer[@level]`, optional `reviewer[@level]`, `skills` yes or no. A level is an effort (`low` to `max`), or for a model that only switches thinking `think` or `nothink`. A missing level means `low` or `nothink`.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build or test run. The named ticket option runs tickets outside the ladder.
- The prompt without skills says there is no remote, pull request or tracker, and not to clone, install or push. With skills it names the stand-ins: the ticket is the tracker entry, `origin` is all there is of GitHub, nobody answers, so decide and go on; put temporary clones in the temporary folder; leave the finished work, merged, checked out in the copy.
- Bench review prompt (`review.md`): the code review of `review-pass` with the ticket as the spec, no clone, edits or CI. It names no skill file and states the few rules it needs itself, so the text is the same with and without skills.
- Results (the result folder, which no session may use): `bench-results/runs/<ticket>/<setup>/<repeat>/` (folder names made safe for Windows) with `result.json`, transcripts, `change.diff`, `check.log`, and the scores in `bench-results/scores/`. The report is built from these and the ticket folders. `bench-results/` is in `.gitignore`.
- Score rubric, against the reference: 5 as good or better; 4 small style or naming gaps; 3 works but clearly harder to maintain or untested edges; 2 a defect the tests missed or unasked changes; 1 would be rejected in review.

| Tier | Kind of work | Tickets |
|---|---|---|
| 1 | One-line bug | late fee charged on the due day; search misses other capitals; a returned tool stays unavailable |
| 2 | One function from a clear rule | read opening hours; due date skips closed days; late fee with grace days and a cap |
| 3 | Change across files | tool condition from catalogue to saved file; member discount with the fee rules in one place; loan limit on borrowing and reserving |
| 4 | State, errors, concurrency | reservations queue and expire; saving survives a half-written file; reminders sent once, with retries |
| 5 | Symptom only, find the cause | "charged twice"; "reservations vanish after a restart" (its start saves them, badly); "overdue list is wrong around midnight" |

## Slices
1. Runner core, one PR each: copy and isolation (3, 4); session and stored result (9, 16); grading (6); limits and repeats (10, 11).
2. Shell rules and outside-path flag (12).
3. Reviewer loop and bench review prompt (7).
4. With skills: the copy, its `origin`, superpowers, subagents and the wider shell list (3, 4, 12).
5. Local server, context size and thinking switch (8).
6. Project skeleton, one PR per module.
7. Self-test (2).
8. `--reference` (13).
9. Tier 1 tickets and one tier 3 ticket, one PR each with its hidden tests and reference (1).
10. Ladder and report without scores (5, 15).
11. `--judge` and the score column (14, 15).
12. The other tickets, one PR each.
13. Pilot, after everything else is merged: tier 1 and the tier 3 ticket with `haiku@low`, without and with skills; report what it used of the limits.
