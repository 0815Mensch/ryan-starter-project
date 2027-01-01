# model-bench: Records and the campaign

Part of the [model-bench spec](spec.md): what a run records, the campaign and the full run.

## Decided by the owner

- From a design review of the benchmark (30 Dec 2026):
  - With skills a run counts in a ranking only if it passed and followed the workflow (criterion 41).
  - The finals skip a model for which no finalist passed a screen run.
  - Claude Code gets its todo tool in the benchmark. The sampling settings of the wrappers are recorded, not made equal.
  - The campaign runs from a worktree at a tagged commit (criterion 44), and a stage command goes past a stop (criterion 9).
  - Claude Code's launch is checked in every session and compared between cloud and PC (criterion 43).
  - Times, versions and requests are recorded (criterion 42), and every wrapper is probed for compaction (criterion 19).
- The full run is split (30 Dec 2026, to save PC days). A setup whose models are all Claude runs in cloud sessions with `--builds bwrap`; a setup with a local model, as writer or reviewer, runs on the PC. The two parts may run side by side on the same Claude login, and their results are compared as one, under Task 36: the same commit and tag, the same Claude Code version and launch hash (criterion 43), the same key hashes and skills hashes, the same judge, the same limits (turns, session and build minutes) and repeats. A difference is named in the reports, and that side's part is redone before it is compared. Timing is not compared: the parts share one login, so a usage-limit wait (criterion 9) may stretch one part. Raw result files are not committed (the repository is public); each part's `report.md` text is what reaches Fable's comparison.

## Assumptions, for the owner to change

- Claude Code's todo tool is `TodoWrite`, one list tool as in OpenCode, not the four task tools.
- The yardstick launch is the launch of a Claude setup's session.
- The spec test's [reference contestant](spec-test.md) is a Claude setup that every spec test call runs. So in the split full run, a PC part that runs the spec test makes its Fable runs too, on the PC.
- After the finalists' subagents are built, the worktree moves to a second tag. They lie in files that only continuous runs depend on, so the screen results stay current.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Records and the campaign
- [ ] 42. Given a run, then its sessions and the run store their wall time; a local run also stores Ollama's version, and the proxy writes one line per request: path, prompt tokens, output tokens, milliseconds, status (at most 10,000 lines per session, then a count of the rest; a path is cut at 200 characters). Reports name differing Ollama versions.
- [ ] 63. (The number follows criterion 62.) Given a run with a local model, then for each of its sessions it stores the largest prompt in tokens, the context size, how much of the model was on the graphics card and how much on the processor, and whether the server refused a prompt as too long.
- [ ] 64. Given the report, then per setup, role and local model it shows the context size, the largest prompt and the shares of the model on the graphics card and on the processor, and it names each run where a prompt was refused as too long.
- [ ] 65. Given the report, then beside the score it shows per row the mean time of a run. It is information only: no order, pass or winner uses it.
- [ ] 43. Given a session in Claude Code, then the runner stores the tools, MCP servers, slash commands, skills, plugins and agents of its first transcript line and stops when one differs from the fixed list of its mode (without skills, handoff, continuous, or judging, without tools). Once per machine the yardstick launch runs against the mock server, and the first request's system text and tools are compared between cloud and PC, after the version in the billing line is replaced and the two Windows paragraphs of the Bash tool's description are removed (only their exact text; another wording gives another hash). A change to `ClaudeCommand.cs` or `PassedVariables.cs` outdates the results of Claude setups.
- [ ] 44. Given the campaign (trial, screen, finals), then it runs from a worktree at a tagged commit, and each report prints the commit, the key hashes of the tickets and one hash for each different set of the copy's skills.
- [ ] 45. Given `--rehearse`, then each wrapper runs once without skills and once in each skill mode built for it, on `3-1-tool-condition` with `gpt-oss:20b@nothink` unless another ticket or local model is named, with short turn and time limits that leave the benchmark's own as they are. A setup fails if its run is stopped or not stored, the wrapper or the model server broke, or the model gave no output; a task not solved is no failure. A failed setup does not stop the others. A summary names every setup, and the exit code is not 0 if one failed. Each call runs everything afresh and keeps its results apart from the benchmark's. With `--list` the setups are only named.
- [x] 46. Given a copy with skills, then its `AGENTS.md` is the repository's file without the line that starts with `"Start as master session` and without the `## First session` section (none in a project that has done its setup, project-setup step 7), everything else as it is; the stripping fails loudly unless the line is found once and the section at most once, and the run key of a run with skills holds the text the copy gets, so such a stored result is outdated (criterion 11).
