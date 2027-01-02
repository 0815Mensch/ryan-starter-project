# model-bench: Tickets and running

Part of the [model-bench spec](spec.md): the tickets, how a setup runs, and the checks before a call.

## Decided by the owner

- A call that the guard refused for a path outside the allowed folders does not reject a run: its grade decides, and the report names the call. (No other refusal ever rejected one.) A path outside the allowed folders that got through, a hole in the guard, throws the run out: it is stored neither as a pass nor as a fail of the model, the report names it as a hole to fix, and the run is made again later. This holds for reference runs and benchmark runs (the user decided on 30 Dec 2026; criterion 12; this replaces that a run with such a path is stored as failed).
- Context size of local models (31 Dec 2026, SFGR-662): the owner approved criteria 66 to 68.
  - The minimum is 64000 tokens. The screen and the finals already assume it, the compaction probe tells every wrapper this size, and in an earlier trial `gpt-oss` given 64k reached prompts of 62000 tokens, so less would measure the window and not the model. So Ollama's 32k setting is refused, and a model that allows less than 64000 cannot be benchmarked.
  - The runner only checks the context size and does not set it: it stays a setting of the model server, and each model may have its own. Setting it from the runner would take a copy of each model in Ollama with a size of its own, under another name and exact ID.
  - A model partly on the processor at 64000 tokens or more runs: that costs time, not quality, and only quality counts. The report shows the share (criterion 64).
  - The rehearsal is checked too, so that a too small context does not look like a broken wrapper.

## Assumptions, for the owner to change

- A setup passes a tier with at least 8 of its 9 runs.
- Writing a reference (`--reference`, `--reference-spec`) is not a benchmark run and may happen before everything is merged.
- A first-run ticket starts with a reference written by its author; `--reference` replaces it in stage 2.
- A stage command tries a stopped run 3 more times, 5 minutes apart.
- The session of the start check (criterion 47) talks to a mock model of the runner, so it costs no tokens. It finds faults of the launch, the guard and the end of a session, not of the login, the usage limit or the real model (SFGR-602).
- A local model's session has no guard (the sandbox holds it), so a call without a Claude model gets the trial build only: the launch and the session end of a local wrapper are not checked.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Tickets and project
- [ ] 1. Given a ticket, then it is one `ticket.md` in the tracker's story format, and everything its hidden tests check follows from that text and the project. A tier 5 ticket describes only the symptom. A fresh reviewer confirms this before the ticket is used.
- [ ] 2. Given the self-test, then for every ticket the start passes the project's check, the hidden tests fail on the start, and hidden tests and check pass on the reference 5 times in a row.
- [ ] 3. Given a run, then the model works in a new copy outside any repository: one commit with the ticket's start, and no hidden test, reference solution or history. A writing run's copy also holds the approved spec (criterion 48); a spec test's copy never does, and holds the ticket (criterion 50). With skills the copy also holds the repository's instructions and skills and has a throwaway `origin`.
- [ ] 4. Given a session of a Claude model, then it works only in its work folder, with no user settings, user plugins, memory, MCP or web; what Claude Code always adds (the account email, built-in plugins and skills) is accepted. Of the user's environment variables only a fixed list is handed to it and to builds of its code, and no variable for an access token is on it. Without skills a writer's, reviewer's or reference's session has file, shell and todo tools only (a judge's and a finding matcher's session has no tools). With skills it also has the copy's instructions, skills, agent types and, except in a handoff and in a review of a review test (criterion 87), subagents.

### Running
- [ ] 5. Given a setup, then its tiers run in order from 1 and stop after the first tier it does not pass. Given named tickets, then only those run, outside the ladder.
- [ ] 6. Given a run, then it passes only if the hidden tests pass on the model's `src/` and the project's check passes on the whole change, with the build rules and instruction files restored from the start. A change that weakens warnings or analyzers fails the check. Both results are recorded.
- [ ] 7. Given a reviewer in a fallback run without skills (criterion 61), then a fresh session gets the bench review prompt, the ticket, the approved spec, the diff and the check result the runner measured, and the writer fixes Critical or Important findings at most 4 times.
- [ ] 59. (The number follows criterion 58.) Given a clean review with Minor findings, in any way of running that has reviews, then the writer gets them once to fix, within its turn and time limits, and the runner starts no further review of its own and sets no flag. A clean review without findings starts no session for a fix.
- [ ] 8. Given a local model, then its wrapper is told the server's context size, and thinking is on or off as the setup says. Subagents of a local role run on that local model. The report names the models a run used.
- [ ] 9. Given a usage limit, then the runner waits and repeats the run. Given a failed login or connection, or a session or sandbox that cannot start or is lost, then it stops with the reason. Neither is stored as a result. The exception: a run that finished is stored when its boot-id read after the command fails twice. The grade log of a build names the failed read; the check before a review and a local session's run do not record it. A boot id that changed still loses the run. Accepted risk: a sandbox that dies with another exit code than a lost one, while its boot-id read fails, is graded as a run. A stage command (`--wrappers-skills`, `--finals`) first tries such a run again after a wait, a few times; then it skips it, goes on and lists what is missing. A sandbox that cannot be removed after a second try stops the call, a stage command too, with no further try: it names the sandbox and the folder to remove by hand, touches nothing in that folder and stores nothing. Where a call was stopped or killed while a sandbox shared one of the run's work folders, the next call that repeats the run removes that sandbox before it empties the run's folders; if it cannot, it stops in the same way. The sandbox of a build or test, whose folder no later call empties, stays.
- [ ] 10. Given a run that reaches the turn cap, the time cap, the context limit or the time limit of a build, then it is stored as failed with that reason.
- [ ] 11. Given a finished run, then it is not run again unless something it depends on has changed: the ticket, the approved spec (every run and review but the spec test's), a prompt, a limit, the exact model, the rules, the skills, the sandbox template, where it was built. Runs that differ in any of these are never added up.
- [ ] 12. Given a session of a Claude model, then a shell command is refused unless it is on a list: build, test and check the copy, and with skills also local git work inside the work folder. Network tools, installs and other remotes are never on it. A call with a path outside the work folder that the guard refused does not fail the run: its grade decides, and the report names the call. Where such a call got through, a hole in the guard, the run is stored neither as passed nor as failed, the report names it as a hole to fix, and the run is made again later. Both hold for benchmark runs, the spec test's too, reference runs, those of reference specs too, and the reviews of the review test and the spec review test. Reading the .NET install folders (below the root of the .NET that runs the guard, `/usr/share/dotnet`, `/usr/lib/dotnet` or `~/.dotnet`) is no such use: with `Read`, `Glob`, `Grep`, or a shell command of `ls`, `cat`, `grep`, `head`, `tail`, `wc` or `sha256sum`. Below a root inside the home folder that means only its install folders, such as `packs`, `sdk` and `shared`. Writing there stays one. With `--builds bwrap` a shell command is held neither to the list nor to the path rule (criterion 36); the file tools' paths are refused as always.
- [ ] 47. (The number follows criterion 46.) Given a call of setups, a stage, `--reference`, `--reference-spec`, `--spec-test`, `--review-test` or `--spec-review-test`, then before its first session the runner builds a trivial project where the builds of the call run and, if a Claude model takes part, makes one guarded session in Claude Code for each mode its Claude sessions use (without skills, handoff, continuous), against a mock model of its own, each running one Bash command. It stops before any session of a model if the build fails, a command is not in the guard log or did not succeed, or one of these sessions does not end as completed.

### Repeats
Numbers 92 to 94 follow criterion 91 (SFGR-261).
- [ ] 92. Given `--repeats`, with or without `--ticket`, then each of the four tests makes that many runs or reviews of each ticket or case, fewer than 3 too; without `--repeats` it makes 3.
- [ ] 93. Given stored runs or reviews of a repeat above 3, then every one counts in that test's leaderboard, which shows how many a row has, and each ticket or case weighs there as 3 runs or reviews of it.
- [ ] 94. Given further repeats, then a tier's pass, where a setup stops, the fallbacks of criteria 61 and 62 and which runs or reviews a rank needs made are decided on repeats 1 to 3 alone; every stored further one still needs its score or judging. A row without all of those has no rank, and a writing call of setups without `--ticket` and with fewer than 3 repeats decides no tier and no fallback: it runs tier 1 alone.

### With skills first
Numbers 60 and 61 follow criterion 59.
- [ ] 60. Given a call of setups that names a setup without skills, then it is refused before any session.
- [ ] 61. Given a setup on the ladder, the screen round or the finals whose runs with skills there are all stored, and fewer than 1 in 5 of them passed (it fails nearly everything), then the same call also runs it without skills, over the ladder or the tickets and repeats it had with skills, and the report shows both. A setup without a separate reviewer runs without them as one writer session and a fresh self-review session of the same model (criterion 7). Where the setup cannot run without skills (a reviewer, its self-review included, for a local writer whose session cannot be resumed), the report says so instead.

### Context size of local models
Numbers 66 to 68 follow criterion 65 (SFGR-662).
- [ ] 66. Given a call that would start a session of a local model (setups, the screen round, the finals, the review test, the spec review test, the spec test, the rehearsal), then before its first session of any model the runner loads each local model of the call, and where one is loaded with fewer than 64000 tokens of context it stops with nothing run or stored. The message names each such model, its loaded size, the minimum and how to set a larger size in Ollama.
- [ ] 67. Given every local model of a call is loaded with 64000 tokens or more, then the call runs as before, also where part of a model is on the processor.
- [ ] 68. Given a call with Claude models only, then it needs no model server and runs as before.
