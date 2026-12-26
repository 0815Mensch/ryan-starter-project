# model-bench

## Description
Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? A repeatable benchmark that runs a coding tool headless on tickets of an invented project and compares the results with an Opus reference. Claude models run in Claude Code; local models run in one of six tools (the "wrappers") inside a sandbox, and a first stage picks which. A review test shows how well each model reviews.

## Scope
In:
- An invented C# project (a neighbourhood tool library, "Toolshed") and 15 example tickets in 5 tiers, all in this repository as files.
- Claude models in Claude Code on the normal login, local models through Ollama.
- A sandbox (Docker Sandboxes, `sbx`) around every session of a local model and around every build and test the runner starts.
- First stage: a comparison of six wrappers for the local models: Claude Code, OpenCode 1.19.6, Codex CLI, Pi, Qwen Code and Goose. The winner is used for every later setup with a local model that names no wrapper.
- Setups: one session, one session with self-review (a fresh session of the same model), and writer plus a different reviewer.
- A review test: every model reviews the same fixed changes, some clean and some with a planted defect.
- With skills: the full way of working, for writer and reviewer alike: the repository's `CLAUDE.md` and the `AGENTS.md` it imports, its `.claude` folder (with its own `writing-plans` skill), superpowers and subagents. Without skills: bare.

Stand-ins with skills: the ticket file is the tracker, a throwaway bare repository on disk replaces GitHub, nobody answers questions, and steps that need GitHub or a tracker are skipped. So a result differs from real work: no user accepts a spec or a plan, no pull request, review comment or CI, and a local model also runs the subagents a skill would give to Opus.

Out: a real tracker, a real remote, pull requests, publishing results, Claude models in another wrapper, comparing wrappers with skills or with a reviewer, OpenCode 2 (its headless `run` flags are not documented or verified; 1.19.6 has them), and other sandboxes.

Open:
- A winner other than Claude Code may not get subagents and superpowers the way Claude Code does. How it does is added to this spec before any with-skills setup with a local model in another wrapper is built or run. Skills are settled (Design), and are built with that change.
- Not tried on any computer: that each wrapper works inside `sbx`, and how fast builds are there.

Assumptions:
- Writing a ticket's reference solution (`--reference`) is not a benchmark run: it may happen before the whole feature is merged.
- A setup passes a tier with at least 8 of its 9 runs (3 tickets, 3 repeats).
- The review cases come from three one-line bugs and one change across files: strong models may all score high, and reviewing of larger or harder changes is not measured.
- First stage: the models `gpt-oss:20b` and `gemma4:12b` (the command takes others), the tier 1 tickets and `3-3-loan-limit`, a context of at least 64000 tokens, one repeat.
- The user installs `sbx` once and signs in with a free Docker account. Its deny-all preset and rules are global, so other work with `sbx` on that computer is affected; the README says so.
- Commands that need a sandbox run only on a computer with `sbx`, not in CI or cloud sessions; tests use a fake, and criteria 2, 22 to 24, 26 and 27 wait for the user to confirm them.
- With skills, the runner puts the pinned superpowers version into the session's work folder, outside the copy.
- The runner is C#, like all code here (`writing-code-well`).
- Everything is public, hidden tests and reference solutions included. Future models may be trained on them; that is accepted.
- A Claude model's own session runs `dotnet test` on the computer, on code it wrote, with the user's rights, and can so get around the shell list and the path flag. The README says so.

## Acceptance criteria

### Tickets and project
- [ ] 1. Given a ticket, then `ticket.md` has Story, In scope, Out of scope and Acceptance criteria as in `handling-tickets` (no How to test, no Links), and everything its hidden tests check follows from that text and the project. A tier 5 ticket describes only the symptom. A fresh reviewer given ticket, project and hidden tests confirms this before the ticket is used.
- [ ] 2. Given the self-test, then every ticket's start passes the project's check (so no visible test gives the bug away); its hidden tests fail on that start, naming whether by assertion or by missing member; and on the reference solution hidden tests and check pass 5 times in a row.
- [ ] 3. Given a run, then the model works in a new copy outside any repository, with one commit that holds the ticket's start, the repository's build rules and, only for a setup with skills, `CLAUDE.md`, `AGENTS.md`, `.claude` and `.githooks`. The copy lies in a work folder outside any repository, with a temporary folder for the session beside it. With skills the work folder also holds the copy's one remote, `origin`, a bare repository with that commit. No ticket folder, hidden test, reference solution or history.
- [ ] 4. Given a session of a Claude model, then it works only in its work folder, with no user settings, user plugins, memory, MCP or web. Without skills it has the listed file and shell tools: no `CLAUDE.md`, skills or subagents. With skills it also has the copy's `CLAUDE.md` and `AGENTS.md`, skills and hooks, superpowers at a pinned version that the runner loads, and subagents. What Claude Code always adds (the account email, built-in plugins and skills) is accepted.

### Running
- [ ] 5. Given a setup, then its tiers run in order from 1 and stop after the first tier it does not pass.
- [ ] 6. Given a run, then its result is the files in the copy when the session ends, committed or not and without build output (`bin/`, `obj/`), and it passes only if the hidden tests pass on the model's `src/` and the project's check passes on the whole change with the build rules, check script, `CLAUDE.md`, `AGENTS.md`, `.claude` and `.githooks` restored from the start and added `Directory.Build.*`, `.editorconfig` and `.globalconfig` files removed. Any addition that weakens warnings or analyzers fails the check, such as `NoWarn`, `WarningsNotAsErrors`, `TreatWarningsAsErrors`, `RunAnalyzers`, `EnforceCodeStyleInBuild`, `#pragma warning disable` or `SuppressMessage`. Both results are recorded, and whether the model touched any of this.
- [ ] 7. Given a reviewer, then a fresh session, with skills or without as the setup says, gets the bench review prompt, the ticket, the diff and the check result the runner measured, works in its own work folder with a duplicate of the copy and of `origin`, and the writer fixes Critical or Important findings at most 3 times. A review without a readable verdict ends the rounds and is recorded as unreadable.
- [ ] 8. Given a local model, then its wrapper is told the server's context size, and thinking is on or off as the setup says (a model that cannot switch it off thinks at its lowest level), for writer and reviewer each. Subagents of a local role run on that local model. For a Claude setup, subagents run on the model the skill names, or else the session's; the report names the models used beside the setup.
- [ ] 9. Given a usage limit, then the runner waits and repeats the run. Given a failed login or connection, or a session or sandbox that cannot start, or a sandbox or the runner's proxy that stops or is lost during a session, build or test, then it stops with the reason. Neither is stored as a result.
- [ ] 10. Given a model that reaches the turn cap (the session's own turns), the session time cap (its subagents included) or its context limit, or work whose build or tests exceed their time limit, then the run is stored as failed with that reason. Tokens of a call that was cut off are counted from the messages it did send; its weighted figure is unknown, so the report marks a mean that holds such a run as too low.
- [ ] 11. Given a finished run, then it is not run again, unless the ticket, its start, hidden tests, build rules, skills, writer or review prompt, limits, context size or exact model ID have changed, or the shell list or grading rules, for a local role the runner's proxy rules and the wrapper's start arguments and settings, or with skills `CLAUDE.md`, `AGENTS.md`, `.claude`, `.githooks`, the superpowers version or the exact ID behind a model name that the skills give subagents (the models a run really used are stored for the report only). Runs that differ in any of these are never added up. The version of the wrapper (for Claude setups, Claude Code) is also stored with each run; the report names differing versions but counts their runs together. Another wrapper is another setup. What the sandbox template gives a build (system image, SDK, packages) and its network rules count too; its wrapper versions are only stored and named. Rebuilding the same template changes nothing. An unfinished run's result folder and work folders, the reviewer's too, are emptied before it is repeated.
- [ ] 12. Given a session of a Claude model, then a shell command is refused unless it is on a list, for the session and its subagents alike. In both modes `cd` into the copy, `2>&1`, the null device and cutting output with `head` or `tail` are allowed. Scripts of the copy may run only unchanged since the start commit, the check script among them. Without skills the list otherwise only builds, tests or checks the copy. With skills it also has local git work, clone, fetch and push within the work folder, `cd`, build, test and check anywhere in it (temporary clones included), reading and changing files there, and running superpowers scripts. Network tools, package installs and other remotes are never on it. A run in which a file tool or command was given a path outside its work folder (its temporary folder is inside), other than the null device, Claude Code's own output files of that session and reading the superpowers files, is stored as failed and shown as flagged. Superpowers files cannot be written, and its scripts run only unchanged from the pinned version. No file tool, file command (`cp`, `mv`, `rm`, `mkdir`) or redirect of a Claude session writes under `.git`, `.claude` or `.githooks`, git takes no settings or templates from a command, and a push is refused when the check script differs from the start. When a local model wrote code in the copy, the list only reads (files, and `git status`, `diff`, `log` and `show`), nothing can be written outside the temporary folder and no git hook is installed: a Claude reviewer only reads the work and gets the check result the runner measured.

### Reference, judging, report
- [ ] 13. Given `--reference`, then Opus at high effort solves the ticket with skills and without the hidden tests, and fresh Opus sessions review it until one finds nothing Critical or Important, at most 4 rounds. If round 4 still does, or the hidden tests or the project's check fail, no reference is stored and the ticket is not used until a person has looked.
- [ ] 14. Given `--judge`, then Opus scores passing diffs in groups of at most 4 that always include the reference, under random letters, by the rubric below. It sees only the changes under `src/` and `tests/`, so that specs and notes do not show the setup. Each score is stored with its judge session, judge model, diff, ticket, reference and rubric, and is scored again only when one of these changed.
- [ ] 15. Given the report, then it shows per setup and tier: passes out of 9, flagged runs, check failures and the number of runs per failure reason, mean blind score beside the reference's score, and per role (a subagent counts to the session that started it) and model the input, output, cache-write and cache-read tokens per run, and their weighted figure: Claude Code's cost at API prices, as a stand-in for usage (none for local models). The README says how to relate it to the limits: read them before and after one large batch with nothing else using the account.
- [ ] 16. Given resumed sessions, then their running totals are counted once, and turns are summed over all calls.

### First stage: the wrapper for local models
- [ ] 17. Given `--wrappers` with a list of wrappers (`claude`, `opencode`, `codex`, `pi`, `qwen`, `goose`) and local models, then each wrapper runs each model once on each first-stage ticket, without skills and without reviewer, with the same writer prompt, thinking off, context size, limits, sandbox and grading, and against the same model server. A Claude model is refused.
- [ ] 18. Given a session of a local model, in any wrapper, then inside its sandbox no command or path is restricted, and the wrapper has no user settings, user instruction files, memory, MCP or web; without skills it also reads no instruction files and has no skills or subagents, except skills a wrapper ships and cannot turn off (Goose has two). Criteria 3, 6, 10 and 11 hold for it.
- [ ] 19. Given a local model, then of the model server's failures only these stop the runner (criterion 9): it cannot be reached, it stops, or it cannot load the model. An error the model's output causes (the server rejects a malformed tool call, or the wrapper ends with an error although the server answered) stores the run as failed (model or wrapper error). A prompt the server refuses as too long is the context limit. A wrapper may compact its own conversation, as Claude Code does. No wrapper reaches the server in a way that lets it cut a prompt without saying so; one that can only do that is not a candidate.
- [ ] 20. Given a `--wrappers` call has made its runs, then its report shows per named wrapper and model the passed runs out of the first-stage tickets, failures per reason, turns and tokens, and the other candidates as not run. Turns and tokens are counted alike for every wrapper, from the requests to the model server and its answers. It counts only the wrappers and models named in that call, not other runs.
- [ ] 21. Given at least two wrappers are named and each has a current result for every named model and first-stage ticket, then that report names and records as winner the one with the most passed runs; in a tie Claude Code if it is among them, else the fewest input and output tokens. Otherwise, or with no passed run, it names none and the record stays as it was. A later setup with a local model that names no wrapper uses the recorded winner, or Claude Code while there is none.

### Sandbox
- [ ] 22. Given a session of a local model (writer, reviewer and their subagents), or a build or test of a copy that the runner starts (grading, the check for a reviewer, the self-test), then it runs in a new Docker Sandbox made from a prepared template that already holds the wrappers, the .NET SDK and the packages. A session's sandbox shares only that session's work folder; a build or test sandbox shares only its throwaway duplicate.
- [ ] 23. Given such a sandbox, then a session's only network target is the runner's model proxy, which passes only the two model calls to Ollama (no pull, push or delete), and a build or test has no network target.
- [ ] 24. Given the runner has made a sandbox, then before using it, it checks that a web request from inside fails, that a file outside the shared folder is not there, that no other allow rule applies, that for a session the proxy answers and for a build or test its port is closed. If a check fails, it stops with the reason and stores nothing.
- [ ] 25. Given a session of a local model has ended, then the runner trusts nothing in any folder a sandbox could write, by that session or by code it wrote: it takes only the plain files of the copy (no links, no `.git`) into a fresh repository it made from the start, outside those folders, and the diff, a reviewer's duplicate and its `origin`, and grading begin there. Builds and tests get a throwaway duplicate, of which only the exit status and output are read, as data. Before a reviewer or a Claude session sees such work, everything Claude Code or a wrapper reads as instructions, settings or ignore rules of its own (`CLAUDE.md`, `CLAUDE.local.md`, `AGENTS.md`, `AGENTS.override.md`, `CONTEXT.md`, `QWEN.local.md`, `.env`, `.claude`, `.mcp.json`, `.githooks`, `QWEN.md`, `.goosehints`, `.agents`, `.codex`, `.pi`, `.opencode`, `opencode.json`, `opencode.jsonc`, `.qwen`, `.goose`, `.qwenignore`, `.agentignore`, `.aiignore`, `.gooseignore`, `.ignore`, `.rgignore`), at any depth and in any letter case, ends up exactly as in the start: what was added, inside them too, is removed and what was changed is restored, as are the build rules; what the session had added, changed or removed there is recorded for criterion 6 first. This list is checked against each wrapper's version when its support is built and when the version changes. The runner never runs git or anything else on the computer in a folder a sandbox could write.
- [ ] 26. Given a ticket's first run with a template, then the ticket's unchanged start must restore and build in the sandbox; else the runner stops, says to prepare the template again, and stores nothing.

### Review test
- [ ] 27. Given the review cases, then each of the four first-stage tickets has three fixed changes to its start: the reference (clean) and the reference with one of two planted defects, each described in one line. Every case passes the project's check; a clean one passes the hidden tests and a planted one fails at least one of them, and the self-test verifies this. So only defects that a test can show are measured. A planted defect changes the reference's tests only as far as the check needs, and leaves a plausible passing test for every ticket criterion the reference tests, for example with weaker inputs. A fresh reviewer confirms the planted cases, their lines and their tests, as criterion 1 does for tickets.
- [ ] 28. Given `--review-test` with a list of `model[@level]`, then each reviews each of the 12 cases 3 times, each time in a fresh session without skills that gets what a reviewer gets in a run (criterion 7: bench review prompt, ticket, diff, measured check result, its own work folder), and nobody fixes anything. A reviewer has the tools and shell list it has after a writer of the same kind (a Claude reviewer may build and test), so the figures do not show a Claude reviewer of a local model's work, which only reads. Criteria 8 to 11 hold, a changed case counting like a changed ticket; so do criteria 22 to 24 for a local model. A local model runs in the recorded winner's wrapper, or else Claude Code. A review that fails or has no readable verdict is stored as such and finds nothing.
- [ ] 29. Given `--judge`, then Opus says for every Critical or Important finding of a stored review whether it names that case's planted defect, once, until the finding, the defect's line or the judge model changes. Given the report, then it shows per model, level and wrapper (wrappers are never added up): planted defects found (of 24, and of 3 for each of the 8 planted cases), findings that name no planted defect, clean cases answered with "Not clean" (of 12), failed or unreadable reviews and tokens as in criterion 15; reviews not yet judged are shown as such. The user picks the reviewer of a chain from these figures.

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
      planted-<n>.diff     first-stage tickets: a defect put on top of the reference
      planted-<n>.md       one line saying what that defect is
```

- Start of a ticket = `project/` + the repository's `Directory.Build.props`, `.editorconfig`, `.gitignore`, `.gitattributes`, `CodeMetricsConfig.txt`, `SonarLint.xml`, `global.json`, `.githooks/check` + `start.diff`. One copy of the build rules, so the benchmark follows the starter.
- Grading copy = the same start without its test classes (project file, lock file and shared helpers stay) + the model's `src/` + `hidden/`, so that a rightly changed test or signature fails nothing.
- The base project has members, loans, fees, a tool catalogue, simple reservations held in memory and file storage. Bugs are planted by `start.diff`; feature tickets extend what is there.
- Setup = `writer[@level]`, optional `reviewer[@level]`, `skills` yes or no, and the wrapper of its local roles (if none is named, the recorded winner, else `claude`; Claude roles always use Claude Code). A level is an effort (`low` to `max`), or for a model that only switches thinking `think` or `nothink`. A missing level means `low` or `nothink`.
- Sandbox: Docker Sandboxes (`sbx`), one new sandbox for each local session and each build or test, removed afterwards, from a template the user prepares once with the runner's script (temporary allow rules, removed again). The global network preset is deny-all with one rule, for the proxy's fixed port; a build or test sandbox is made with a deny rule for that port. Shared skills and MCP servers of `sbx` are off. Builds run on Linux. It needs a free Docker account.
- Local models are reached through a small proxy of the runner, for the two APIs a wrapper may use: Anthropic messages and OpenAI responses, which refuse a prompt that is too long. The OpenAI chat API cuts old messages silently, so the proxy refuses it. It sets thinking and counts requests, tokens and the largest prompt. It sends every responses call with `truncation: "disabled"`; a call whose prompt and answer together reach the context size is stored as the context limit, since the server may have shifted old text out while answering. The prompt is input plus cached input for Anthropic, input alone (cached included) for responses. Ollama stays on Windows, its context size set on the server, the same for all; only the proxy talks to it.
- The sandbox is the boundary for local sessions, the same for all six wrappers: each runs with its own permission questions and its own sandbox off, so none gets a shell list or a hook. Each gets its settings from a folder of its own inside the work folder. Each wrapper's version is pinned in the template.
- A wrapper without a turn cap is stopped by the runner at the cap.
- With skills, a wrapper that does not read `.claude/skills` (Codex CLI, Pi, Qwen Code) gets the copy's skills in `.agents/skills` of its own folder in the work folder, not in the copy, so they are in no diff. OpenCode and Goose read `.claude/skills` themselves.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build or test run. The named ticket option runs tickets outside the ladder.
- The prompt without skills says there is no remote, pull request or tracker, and not to clone, install or push. With skills it names the stand-ins: the ticket is the tracker entry, `origin` is all there is of GitHub, nobody answers, so decide and go on; put temporary clones in the temporary folder; leave the finished work, merged, checked out in the copy.
- Bench review prompt (`review.md`): the code review of `review-pass` with the ticket as the spec, no clone, edits or CI. It names no skill file and states the few rules it needs itself, so the text is the same with and without skills.
- Results (the result folder, which no session may use): `bench-results/runs/<ticket>/<setup>/<repeat>/` (folder names made safe for Windows) with `result.json`, transcripts, `change.diff`, `check.log`, the review test's in `bench-results/reviews/<ticket>/<case>/<setup>/<repeat>/`, and the scores and matched findings in `bench-results/scores/`. The report is built from these and the ticket folders. `bench-results/` is in `.gitignore`.
- Score rubric, against the reference: 5 as good or better; 4 small style or naming gaps; 3 works but clearly harder to maintain or untested edges; 2 a defect the tests missed or unasked changes; 1 would be rejected in review.

| Tier | Kind of work | Tickets |
|---|---|---|
| 1 | One-line bug | late fee charged on the due day; search misses other capitals; a returned tool stays unavailable |
| 2 | One function from a clear rule | read opening hours; due date skips closed days; late fee with grace days and a cap |
| 3 | Change across files | tool condition from catalogue to saved file; member discount with the fee rules in one place; loan limit on borrowing and reserving |
| 4 | State, errors, concurrency | reservations queue and expire; saving survives a half-written file; reminders sent once, with retries |
| 5 | Symptom only, find the cause | "charged twice"; "reservations vanish after a restart" (its start saves them, badly); "overdue list is wrong around midnight" |

## Slices
0. Probe on the user's Windows computer, before any runner code: a sandbox shares a folder, builds offline, reaches only the proxy's port; each wrapper starts once inside it against a fake server; builds are timed. A wrapper that fails is left out and shown as not run. If the sandbox itself fails, the spec is revisited.
1. Runner core, one PR each: copy and isolation (3, 4); session and stored result (9, 16); sandbox for builds (22, 24, 26); grading (6); limits and repeats (10, 11).
2. Shell rules and outside-path flag (12).
3. Reviewer loop and bench review prompt (7, 25).
4. With skills: the copy, its `origin`, superpowers, subagents and the wider shell list (3, 4, 12).
5. Local server, proxy, context size and thinking switch (8, 23).
5a. Local sessions in the sandbox, one PR per wrapper: Claude Code, OpenCode, Codex CLI, Pi, Qwen Code, Goose (18, 19, 22); the first also takes a local session's files out safely (25), before any of them is used.
6. Project skeleton, one PR per module.
7. Self-test (2).
8. `--reference` (13).
9. Tier 1 tickets and one tier 3 ticket, one PR each with its hidden tests and reference (1).
10. Ladder and report without scores (5, 15).
10a. First stage command, its report and the recorded winner (17, 20, 21).
11. `--judge` and the score column (14, 15).
11a. Review cases: the planted changes and their self-test (27).
11b. Review test: the command, the judging of findings and the report figures (28, 29).
12. The other tickets, one PR each.
13. Pilot, after everything else is merged: tier 1 and the tier 3 ticket with `haiku@low`, without and with skills, and the review test with `haiku@low`; report what it used of the limits. Then the first stage, before any other run with a local model.
14. After the first stage, only for a winner other than Claude Code: resumed sessions, so that it can write with a reviewer and review (7).
