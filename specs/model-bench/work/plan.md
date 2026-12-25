# Plan: model-bench

## Shared
- Runner: `tools/model-bench/ModelBench` (console) and `ModelBench.Tests` (xunit.v3 4.0.4), both in `Starter.slnx`, under the repository's build rules, with lock files. No packages beyond the framework.
- Tests are named `Assert_...`. No test starts `claude`, `ollama` or the network: processes go through one interface, `IProcess.Run(file, args, folder, env, stdin, limit)`, faked in tests. `git` and file tests use real temp folders.
- Branches are stacked, one per slice. Nothing is pushed or opened as a PR until the user asks.
- Before slice 1: delete the untracked Python prototype in `tools/model-bench`.
- `IProcess` also has `Start` returning a handle to stop, for `ollama serve`. `sh.exe` is found beside the Git installation; without it the runner stops with a message.
- Every new `.md` is linked from `docs/wiki/model-bench.md` (WikiTests), which `docs/README.md` links.

## Seen in two probe runs (Claude Code 2.1.356)
- `--setting-sources ""` with `--strict-mcp-config` and environment variables `CLAUDE*`/`ANTHROPIC*` removed: the normal login works, no user settings, memory or installed plugins.
- With skills, `--setting-sources project` loads the copy's `.claude/skills`; `doctor` and `plugin-authoring` also appear.
- `modelUsage` gives per model the four token counts and `costUSD`.

## Slices

| # | Files | Steps and tests |
|---|---|---|
| 1 | `Program.cs` (entry point, options added by later slices), `Ticket.cs`, `Workspace.cs`, `.gitignore` | Read a ticket folder. Build the start: project, listed rule files, `start.diff`, skill folders if asked; `git init` with `core.autocrlf=false`, one commit; under the temp folder, refused if inside a repository. Tests: contents exactly as listed, no `tickets/`, one commit, diff applied, skills only when asked, leftover folder emptied. `bench-results/` ignored. |
| 2 | `Setup.cs`, `Claude.cs`, `Transcript.cs`, `RunStore.cs` | Parse `writer[@level][,reviewer[@level]][,skills]`. Build the command and environment as probed. Read init, result and tool events, with tokens and cost; no cost for local models (tested). Resumed session: last totals count, turns summed. Store `result.json`; safe folder names. Tests on recorded event lines, including a cut-off transcript. |
| 3 | `Grader.cs` | Restore rule files, check script and skills; `src/` is replaced, not overlaid; remove added `Directory.Build.*`, `.editorconfig`, `.globalconfig`; scan the diff's added lines for the suppressions of criterion 6; run the check; build the grading copy (start + `src/` + `hidden/`) and run its tests. Tests: each way of weakening fails; failing hidden test fails; a renamed file stays renamed. |
| 4 | `Limits.cs`, `Fingerprint.cs` | Turn, session, build and test limits; a reached limit or full context is a failed run. Usage limit waits and repeats; login, connection or start failure stops. Hash of everything in criterion 11; skip a finished run with the same hash, empty an unfinished one. A small table maps aliases to full model IDs before the run passes the full ID, and stops with nothing stored if the init event names another model (tested); local models are hashed by their Ollama digest. The hash is stored in `result.json`. Tests: each listed input changes the hash; usage limit waits, login failure stops; a reached limit is stored as failed. |
| 5 | `Claude.cs`, `Hook.cs`, `PathGuard.cs` | A PreToolUse hook, passed with `--settings` (so hooks are not disabled there) and run by the runner itself, denies every shell command except `dotnet build`, `dotnet test` and `sh .githooks/check`, each optionally after `cd` into the copy, with no chaining or redirect beyond the null device and `2>&1`; it also denies file tools outside the copy, except reading this session's own output files (saved long output). The writer prompt lists the allowed forms (the reviewer prompt in slice 6). Tests: deny `ls`, `rm x`, `dotnet build && rm x` and another session's output file; allow this session's output file, `dotnet build 2>&1` and `cd <copy> && dotnet test`. The transcript is scanned for `file_path`, `path`, Glob `pattern` and command arguments outside the copy, including `~`, `$HOME`, `$TEMP`, `/c/...`, `/tmp` and `..`; near misses `/dev/null`, an absolute path inside the copy and reading this session's output file pass; another session's file is flagged. Then one live Haiku probe shows the hook denies in `acceptEdits`. |
| 5b | `RunOnce.cs` | One run: copy, write, check, grade, store. Test with a faked process from ticket to `result.json`. |
| 6 | `Reviewer.cs`, `review.md`, `RunOnce.cs` | Fresh session without Edit or Write, same hook; prompt, ticket, diff, measured check result; the diff must be unchanged afterwards; resume the writer on Critical or Important, at most 3 times. Tests: third fix round is the last; a missing or unclear verdict is not clean; a changed copy fails the run. |
| 7 | `LocalServer.cs`, `ThinkingProxy.cs` | Own `ollama serve` with `OLLAMA_CONTEXT_LENGTH`; `CLAUDE_CODE_MAX_CONTEXT_TOKENS` the same; loopback proxy that sets `thinking: disabled` for `nothink`, per session. Proxy tested against a fake upstream. |
| 8 | `project/` | One branch per module: skeleton with solution and test project; members and catalogue; loans and fees; reservations; file storage. Each passes the check. |
| 9 | `SelfTest.cs` | `--self-test` as criterion 2. Tested on a tiny fixture ticket. |
| 10 | `Reference.cs` | `--reference` as criterion 13; writes `reference.diff` only when accepted. Tests: clean in round 1; findings in round 4 and a failing hidden test store nothing. |
| 11 | `tickets/` | Tier 1 and one tier 3 ticket, one branch each: ticket, start diff, hidden tests (written from the ticket), fresh reviewer confirms (criterion 1), then `--reference` and `--self-test`. |
| 12 | `Ladder.cs`, `Report.cs`, `Program.cs`, `README.md` | Tiers in order, stop at the first not passed; `--ticket` outside the ladder; report as criterion 15 without scores; the README says how to relate the cost figure to the limits. Ladder and report count only results with the current hash. Tests: 8 of 9 passes, 7 does not; a folder with mixed hashes; tokens and cost per role and model. |
| 13 | - | Pilot: tier 1 and the tier 3 ticket with `haiku@low`, 3 repeats. With nothing else using the account, read the limits before and after, and report that beside the weighted figure before going on. |
| 14 | `Judge.cs` | `--judge` as criterion 14; score column. Tests: groups of at most 4 with the reference in each; random letters; rescored only after a change. |
| 15 | `tickets/` | The other tickets, one branch each, after the pilot. |
