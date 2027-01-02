# model-bench: Records and the campaign

Part of the [model-bench spec](spec.md): what a run records, the campaign, the full run and what is kept after it.

## Decided by the owner

- From a design review of the benchmark (30 Dec 2026):
  - With skills a run counts in a ranking only if it passed and followed the workflow (criterion 41).
  - The finals skip a model for which no finalist passed a screen run.
  - Claude Code gets its todo tool in the benchmark. The sampling settings of the wrappers are recorded, not made equal.
  - The campaign runs from a worktree at a tagged commit (criterion 44), and a stage command goes past a stop (criterion 9).
  - Claude Code's launch is checked in every session and compared between cloud and PC (criterion 43).
  - Times, versions and requests are recorded (criterion 42), and every wrapper is probed for compaction (criterion 19).
- The full run is split (30 Dec 2026, to save PC days). A setup whose models are all Claude runs in cloud sessions with `--builds bwrap`; a setup with a local model, as writer or reviewer, runs on the PC. The two parts may run side by side on the same Claude login, and their results are compared as one, under Task 36: the same commit and tag, the same Claude Code version and launch hash (criterion 43), the same key hashes and skills hashes, the same judge, the same limits (turns, session and build minutes) and repeats. A difference is named in the reports, and that side's part is redone before it is compared. Timing is not compared: the parts share one login, so a usage-limit wait (criterion 9) may stretch one part. Raw result files are not committed (the repository is public); each part's `report.md` text is what reaches Fable's comparison.
- For a later comparison with new models (SFGR-700, 1 Jan 2027), before any real run: every result keeps when and on what machine it was made, a local model's results keep the server's settings and the model's exact build, and a cloud session hands out its result files before it ends (criteria 74 to 78).
- The full run tests Haiku at every effort level from low to max (low, medium, high, xhigh, max) and Sonnet at low, medium and high (2 Jan 2027, SFGR-261). The small first run (choice A in spec.md) is unchanged.

## Assumptions, for the owner to change

- Claude Code's todo tool is `TodoWrite`, one list tool as in OpenCode, not the four task tools.
- The yardstick launch is the launch of a Claude setup's session.
- After the finalists' subagents are built, the worktree moves to a second tag. They lie in files that only continuous runs depend on, so the screen results stay current.
- The facts of criteria 74 to 76 are stored in each `result.json`; no report shows them, no run key holds them, and results stored earlier stay current without them.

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
- [ ] 46. Given a copy with skills, then its `AGENTS.md` is the repository's file without the line that starts with `"Start as master session` and without the `## First session` section (none in a project that has done its setup, project-setup step 7), with its sentence on the last turn's line replaced by one that asks for what the first message asks, everything else as it is; the stripping fails loudly unless the line and that sentence are each found once and the section at most once, and the run key of a run with skills holds the text the copy gets, so such a stored result is outdated (criterion 11).
- [ ] 74. (The number follows criterion 73.) Given a writing run, a spec test run, a review or a spec review, on Windows or Linux, then its stored result names the operating system with its version, the processor, the RAM and, per graphics card, its name, VRAM and driver version. A fact that cannot be read is stored as `unknown`, and no run stops for it.
- [ ] 75. Given such a run with a local model, then its stored result also holds Ollama's `OLLAMA_` settings, `OLLAMA_KV_CACHE_TYPE` among them (secrets hidden), and for each local model its name, digest, quantization and context size, all as plain text.
- [ ] 76. Given such a run, then its stored result holds when it started, in UTC.
- [ ] 77. Given `--pack`, then `results.zip` in the results folder holds every stored result with its change or spec, every score and the reports. The README tells a cloud session to make it after judging and reporting and to hand it to the user before the session ends.
- [ ] 78. The README lists where stored files can hold a user name or a user path, which the publishing step (SFGR-695) must remove, and says that judging with a new judge model covers the stored changes of earlier and new runs together.
