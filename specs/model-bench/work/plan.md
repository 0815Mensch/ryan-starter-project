# Model Benchmark Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A repeatable benchmark that runs Claude Code headless on 15 tickets of an invented project and reports which setup passes which tier and what it costs.

**Architecture:** A C# console runner builds a fresh copy of a ticket's start outside any repository, runs isolated `claude -p` sessions in it, grades the result in further fresh copies and stores one `result.json` per run. The ladder, the report and the judge work from those files and the ticket folders alone.

**Tech Stack:** .NET 10, xunit.v3 4.0.4, System.Text.Json, ASP.NET Core (framework reference, local proxy only), git, Claude Code CLI, Ollama.

**Spec:** [../spec.md](../spec.md). Read it and [lessons.md](lessons.md) with this plan.

## Global Constraints

- One task is one PR is one story. The master session creates the story; `<KEY>` below is its key, first in commit and PR titles. No tracker links in the repo.
- The repo is public: no private information, no real paths or account data in files or fixtures.
- All code is C# (`writing-code-well`, `coding-guidelines` with `clean-csharp.md`): methods ≤ 30 lines, files ≤ 300, lines ≤ 120, complexity ≤ 12, test names start with `Assert_`, one result type per outcome, no `null` for success.
- Never add or update packages beyond the ones named here. SonarAnalyzer stays at 9.32.0.97167.
- A project is never named `Task`; names: `ModelBench`, `ModelBench.Tests`, `Toolshed`, `Toolshed.Tests`.
- Money is whole cents (`int`), token counts `long`, cost `decimal`, days `DateOnly`.
- Every new `.md` file is linked from `docs/wiki/model-bench.md` in the same PR (`WikiTests`).
- **No benchmark run until every other task is merged.** Tests use fake sessions. Real `claude` calls are allowed only for the probes named in a step and for `--reference` on a ticket being written.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build or test run.
- A tier passes with at least 8 of its 9 runs (3 tickets, 3 repeats).
- The check command for every task is `sh .githooks/check`; all runner tests run with `dotnet test --project tools/model-bench/ModelBench.Tests`.
- Each code step follows test first: the test is seen failing before the code.

**Changed order against the spec's slices:** the pilot (spec slice 10) comes last (Task 35), because no run happens before the whole feature is merged. The user has to accept this, and that `--reference` while writing a ticket does not count as a run.

**Assumptions added by this plan** (move into the spec at finalize where they define behavior):

- Setup text is `writer[@level][/reviewer[@level]][+skills]`, for example `haiku@low/opus@high+skills`.
- A Claude model is `haiku`, `sonnet`, `opus`, `fable` or `claude-*` and takes efforts only; its missing level is `low`. Every other name is an Ollama model; its missing level is `nothink`.
- A review without a readable verdict line ends a run's review loop (recorded as `Unreadable`); for `--reference` it counts as not clean.
- Ollama already runs; the runner neither starts nor stops it.
- A ladder stops with a message at a tier that does not have 3 tickets with a `reference.diff`.
- `tools/model-bench/writer.md` holds the writer prompt.

## Review Focus

1. A Windows checkout with `core.autocrlf=true`: `start.diff` still applies, and the same ticket gives the same key as on Linux (Task 1).
2. A session that ends without a `result` event, prints a half line or an unknown event: never stored as passed or failed; the runner stops with the reason (Task 3).
3. The runner is killed mid run or mid write: the next start empties that run's folder, repeats it, and no half `result.json` counts (Task 5).
4. Emptying a folder with read-only git objects, or with a link pointing outside: it is emptied, and nothing outside the runner's own folders is touched (Task 1).
5. The hook that guards commands does not start or crashes (Claude Code then lets the call through): the run is not stored and the runner stops (Task 6).

## Can only be tested on Windows

The runner is used on Windows; CI and cloud sessions are Linux. Each PR lists its points under "Not tested" with these steps for the user; Task 35 runs them all.

| Point | Task |
|---|---|
| `claude` is found and started (`claude.exe` or `claude.cmd`), prompt with non-ASCII text arrives intact | 2 |
| `sh` found beside Git, `.githooks/check` runs; `core.autocrlf=true` checkout | 1, 4 |
| Killing the whole process tree at a time limit, also a `dotnet test` child | 2, 4 |
| Emptying folders with read-only and briefly locked files; long paths; `:` in model names | 1, 5 |
| The hook command starts from Claude Code's shell; drive letters, `/c/...`, `\\` and case in the path check; `NUL` | 6, 7 |
| Ollama: context size read, thinking switch obeyed, context overflow noticed | 9 |

## Facts checked (Claude Code 2.1.358, Linux, 2026-12-25)

- `--output-format stream-json` needs `--verbose`. First line: `{"type":"system","subtype":"init",…,"model","claude_code_version","session_id","tools"}`, printed before any API call.
- Last line `{"type":"result",…}`: `subtype` (`success`, `error_max_turns`), `is_error`, `terminal_reason` (`completed`, `max_turns`, `api_error`), `api_error_status`, `api_error_type`, `errors[]`, `result`, `session_id`, `num_turns`, `modelUsage{<id>{inputTokens,outputTokens,cacheReadInputTokens,cacheCreationInputTokens,costUSD}}`. A failed login is `subtype: success`, `is_error: true`, status 401. The turn cap exits with code 1.
- `modelUsage` of a resumed session is a running total. `num_turns` is per call.
- `{"type":"rate_limit_event","rate_limit_info":{"status","resetsAt"(unix seconds),"rateLimitType"}}`.
- A PreToolUse hook that answers `permissionDecision: "deny"` blocks under `acceptEdits`. Its stdin has `tool_name`, `tool_input`, `cwd`, `tool_use_id`. Per the docs, only exit 2 blocks on a crash; `"onFailure": "block"` on the hook makes other failures block (2.1.295+).
- Long tool output is saved under `~/.claude/projects/<folder>/<session id>/tool-results/`.
- **Not checked** (each has a probe step): the effect of `CLAUDE_CODE_DISABLE_CLAUDE_MDS`, the error shape of a full context and of a used-up limit, the `tool_input` field names of Read, Glob and Grep, everything about Ollama.

## File Structure

```
tools/model-bench/
  README.md  review.md  writer.md  judge.md
  ModelBench/
    Program.cs, CommandLine.cs        arguments to a command
    Copies/    RepositoryFiles.cs, Ticket.cs, Workspace.cs, TemporaryFolder.cs, Git.cs
    Sessions/  Setup.cs, ClaudeCommand.cs, ProcessRunner.cs, Transcript.cs, SessionOutcome.cs, Usage.cs
    Grading/   Grader.cs, Weakening.cs
    Running/   RunKey.cs, ResultStore.cs, RunResult.cs, TicketRun.cs, ReviewLoop.cs, Ladder.cs
    Guard/     ShellRules.cs, OutsidePaths.cs, GuardHook.cs
    Local/     OllamaServer.cs, ThinkingProxy.cs
    Authoring/ SelfTest.cs, Reference.cs
    Judging/   Judge.cs, Report.cs
  ModelBench.Tests/                   one test file per class above, Fakes/ for shared fakes
  project/                            Toolshed.slnx, src/Toolshed/, tests/Toolshed.Tests/
  tickets/<tier>-<n>-<name>/          ticket.md, start.diff, hidden/, reference.diff
```

---

# Part 1: the runner

### Task 1: The copy a model works in (criterion 3)

**Files:**
- Create: `tools/model-bench/ModelBench/ModelBench.csproj`, `Program.cs`, `Copies/{RepositoryFiles,Ticket,Workspace,TemporaryFolder,Git}.cs`
- Create: `tools/model-bench/ModelBench.Tests/ModelBench.Tests.csproj` (like `tests/Starter.Tests`), `Fakes/FakeRepository.cs`, `WorkspaceTests.cs`
- Create: `tools/model-bench/README.md` (with the warning that `dotnet test` runs code a model wrote, with your rights), `docs/wiki/model-bench.md` (+ link it in `docs/README.md`)
- Modify: `Starter.slnx`, `.gitignore` (add `bench-results/`), `.gitattributes` (`tools/model-bench/** text eol=lf`), `.editorconfig` (`[tests/**.cs]` becomes `[{tests,tools/model-bench/ModelBench.Tests,tools/model-bench/project/tests}/**.cs]`)

**Interfaces:**
- Produces:
  - `record Ticket(string Name, int Tier, string Folder)`; `Ticket.ReadAll(string benchFolder) : IReadOnlyList<Ticket>`; `Text` (ticket.md), `StartDiff`, `HiddenFolder`, `ReferenceDiff` paths.
  - `record RepositoryFiles(string Root)` with `BenchFolder`, `ProjectFolder`, `BuildRules` (the 8 files the spec lists), `SkillFolder(string name)`.
  - `enum Role { Writer, Reviewer }`
  - `Workspace.Create(RepositoryFiles files, Ticket ticket, IReadOnlyList<string> skills, TemporaryFolder folder) : Workspace` with `Root`, `StartTree` (git tree hash of the one commit), `ModelFiles()` (relative paths with `/`, without any `bin`, `obj`, `.git`), `DiffFromStart() : string`.
  - `TemporaryFolder.Create(string label) : TemporaryFolder` under `<temp>/modelbench/`, `IDisposable`, `Path`, `static Empty(string path)`.
  - `Git.Run(string folder, params string[] arguments) : string`, throws with git's message.

- [ ] **Step 1: Write the failing tests** in `WorkspaceTests.cs` (fake repository: a 1-file project, the build rules, one skill, one ticket):

```csharp
Assert_the_copy_holds_one_commit_with_start_and_build_rules()   // "rev-list --count HEAD" == "1"; all 8 rule files exist
Assert_the_copy_has_no_ticket_hidden_tests_or_reference()       // no file under Root is named ticket.md, reference.diff or from hidden/
Assert_skills_are_in_the_copy_only_when_asked()                 // .claude/skills/coding-guidelines exists iff listed; .claude holds only skills
Assert_the_start_diff_is_applied()                              // planted line is in the file, and part of the one commit
Assert_crlf_sources_give_the_same_tree_as_lf_sources()          // Assert.Equal(lf.StartTree, crlf.StartTree)
Assert_git_variables_of_the_caller_are_ignored()                // GIT_DIR points elsewhere: that repository gets no commit
Assert_a_user_git_config_cannot_sign_or_convert()               // GIT_CONFIG_GLOBAL with commit.gpgsign=true, core.autocrlf=true: still works, files LF
Assert_a_copy_inside_a_repository_or_under_rule_files_is_refused() // temp root below .git or Directory.Build.props: throws, naming it
Assert_emptying_removes_read_only_files()
Assert_emptying_never_follows_a_link_out()                      // link inside points at a folder with a file: the file survives
Assert_only_folders_of_the_runner_are_emptied()                 // Empty(<outside modelbench temp and bench-results>) throws
```

- [ ] **Step 2: Run** `dotnet test --project tools/model-bench/ModelBench.Tests`. Expected: build fails, `Workspace` missing.
- [ ] **Step 3: Implement.** Copy by content, turning CRLF into LF. `Git` removes every `GIT_*` variable and sets `GIT_CONFIG_GLOBAL` to the null device and `GIT_CONFIG_NOSYSTEM=1`; commit with `-c user.name=bench -c user.email=bench@example.invalid -c core.autocrlf=false`. `Create` walks up from the temp root and refuses `.git`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `.editorconfig`, `global.json`, `NuGet.config`. `Empty` clears read-only attributes without entering reparse points, then deletes.
- [ ] **Step 4: Run the tests** (all pass), then `sh .githooks/check` (passes).
- [ ] **Step 5: Commit** `<KEY> Model benchmark: build the copy a model works in`.

### Task 2: An isolated session (criterion 4)

**Files:**
- Create: `ModelBench/Sessions/{Setup,ClaudeCommand,ProcessRunner,Transcript}.cs`; tests `SetupTests.cs`, `ClaudeCommandTests.cs`, `ProcessRunnerTests.cs`, `TranscriptTests.cs`, `Fixtures/*.jsonl`

**Interfaces:**
- Consumes: `Workspace.Root`, `Role`.
- Produces:
  - `record ModelChoice(string Name, string Level)` with `bool IsLocal`; `record Setup(ModelChoice Writer, ReviewerChoice Reviewer, bool UsesSkills)` where `ReviewerChoice` is `NoReviewer` or `WithReviewer(ModelChoice Model)`; `Setup.Parse(string) : Setup` (throws `FormatException` naming the text); `Setup.FolderName`.
  - `record SessionRequest(string Folder, ModelChoice Model, string ExactModel, Role Role, bool UsesSkills, string Prompt, string ResumeId, int TurnsLeft, TimeSpan TimeLeft, IReadOnlyDictionary<string,string> ExtraEnvironment, string SettingsFile)`; `ResumeId` is `""` for a new session.
  - `ClaudeCommand.Build(SessionRequest request, IReadOnlyDictionary<string,string> environment) : ProcessRequest`
  - `record ProcessRequest(string FileName, IReadOnlyList<string> Arguments, IReadOnlyDictionary<string,string> Environment, string Folder, string Input, TimeSpan TimeLimit)`
  - `ProcessRunner.RunAsync(ProcessRequest) : Task<ProcessOutcome>` = `Finished(int ExitCode, string Output, string Errors)`, `TimedOut(string Output, string Errors)`, `NotStarted(string Reason)`.
  - `Transcript.Read(string output) : Transcript` with `InitModel`, `SessionId`, `ClaudeVersion`, `ToolCalls : IReadOnlyList<ToolCall(string Id, string Name, JsonElement Input)>`, `ResultEvent`, `RateLimit`, `HasUnreadableLines`.
  - `ISessionRunner.RunAsync(SessionRequest) : Task<SessionRun(ProcessOutcome Process, Transcript Transcript)>`, `ClaudeSessions : ISessionRunner`; `ModelIdResolver.ResolveAsync(ModelChoice) : Task<string>` (starts `claude -p --model X --max-turns 1`, reads `init`, kills it; cached).

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_a_full_setup_is_read()        // "haiku@low/opus@high+skills" -> Writer haiku low, reviewer opus high, skills
Assert_a_missing_level_is_low_for_claude_and_nothink_for_local()   // "fable" -> low, not local; "qwen3.5:9b" -> nothink
Assert_a_wrong_level_is_refused()    // "haiku@think", "haiku@huge", "", "haiku//opus" throw FormatException
Assert_the_same_model_keeps_two_levels()                           // "opus@low/opus@high"
Assert_the_folder_name_is_safe_for_windows()                       // no : / \ < > " | ? * ; "a@low" != "a@high"
Assert_the_session_gets_only_the_listed_tools()   // --tools "Bash,Read,Edit,Write,Glob,Grep"; "+Skill" only with skills; reviewer without Edit and Write
Assert_user_settings_and_mcp_are_left_out()       // --setting-sources "" (or "project" with skills), --strict-mcp-config, --permission-mode acceptEdits, --settings <file>
Assert_slash_commands_are_off_without_skills()    // --disable-slash-commands; with skills env CLAUDE_CODE_DISABLE_BUNDLED_SKILLS=1
Assert_claude_and_git_variables_are_removed()     // CLAUDE_x, anthropic_y, GIT_DIR gone; CLAUDE_CODE_DISABLE_CLAUDE_MDS=1, CLAUDE_CODE_DISABLE_AUTO_MEMORY=1 set
Assert_the_prompt_goes_in_as_utf8_input()         // Input == prompt with "ä €", not an argument
Assert_a_child_holding_the_output_open_cannot_outlast_the_limit()  // sh -c "sleep 60 & wait": TimedOut within 10 s, child gone
Assert_a_missing_program_is_not_started()
Assert_a_recorded_session_is_read()               // fixture: model, session id, version, two tool calls, result
Assert_unknown_events_are_skipped_and_half_lines_noted()
```

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Probe** with `haiku` in an empty folder, using the arguments above: a `CLAUDE.md` in the parent folder with a password word must not be known to the model; the `init` line lists only the asked tools. Save one short real transcript, with paths and ids replaced, as `Fixtures/session.jsonl`.
- [ ] **Step 4: Implement.** `ProcessRunner` uses `ArgumentList`, UTF-8 for all three streams, `Kill(entireProcessTree: true)`, and stops waiting for output 5 s after the process ends or is killed.
- [ ] **Step 5: Run the tests and the check.** Expected: pass.
- [ ] **Step 6: Commit** `<KEY> Model benchmark: run an isolated session`.

### Task 3: Outcomes, tokens, stored result, first whole run (criteria 9, 16)

**Files:**
- Create: `ModelBench/Sessions/{SessionOutcome,Usage}.cs`, `Running/{RunResult,ResultStore,TicketRun}.cs`, `CommandLine.cs`, `tools/model-bench/writer.md`; tests `SessionOutcomeTests.cs`, `UsageTests.cs`, `ResultStoreTests.cs`, `TicketRunTests.cs`, `Fakes/FakeSessions.cs`

**Interfaces:**
- Consumes: `ISessionRunner`, `Workspace`, `Setup`, `Ticket`.
- Produces:
  - `enum FailReason { None, TurnCap, TimeCap, ContextLimit, BuildTimeLimit, HiddenTestsFailed, CheckFailed, OutsidePath }`
  - `SessionOutcome.Of(SessionRun) : SessionOutcome` = `Completed(string Text)`, `ModelFailed(FailReason)`, `UsageLimited(DateTimeOffset ResetsAt)`, `Broken(string Reason)`.
  - `record TokenCount(long Input, long Output, long CacheWrite, long CacheRead, decimal CostUsd)`; `class SessionTotals { void Add(Role role, Transcript transcript); IReadOnlyList<RoleUsage(Role, string Model, TokenCount Tokens)> Usage; int Turns; }`
  - `record RunResult(string Ticket, int Tier, string Setup, int Repeat, RunKey Key, string ClaudeVersion, bool IsPassed, FailReason Reason, bool HasPassedHidden, bool HasPassedCheck, bool HasTouchedRules, IReadOnlyList<string> Flags, int ReviewRounds, string ReviewVerdict, int Turns, IReadOnlyList<RoleUsage> Usage)`. `RunKey` is an empty record here, filled by Task 5.
  - `ResultStore(string resultsFolder)`: `RunFolder(string ticket, Setup, int repeat)`, `Save(RunResult)`, `TryRead(folder, out RunResult)`, `ReadAll()`.
  - `TicketRun.RunAsync(Ticket, Setup, int repeat) : Task<TicketRunOutcome>` = `Stored(RunResult)`, `Waiting(DateTimeOffset)`, `Stopped(string Reason)`.
  - Command line: `modelbench <setup>... [--ticket <name>] [--repeats n] [--max-turns n] [--session-minutes n] [--build-minutes n] [--results folder]` (`--ticket` is required until Task 22).

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_a_success_is_completed()
Assert_the_turn_cap_is_a_failed_run()              // error_max_turns with exit code 1 -> ModelFailed(TurnCap)
Assert_the_time_cap_is_a_failed_run()              // ProcessOutcome.TimedOut -> ModelFailed(TimeCap)
Assert_a_full_context_is_a_failed_run()            // result text "Prompt is too long" with is_error -> ModelFailed(ContextLimit)
Assert_a_usage_limit_waits()                       // status 429 and rate_limit status "rejected" -> UsageLimited(resetsAt)
Assert_a_failed_login_stops()                      // success + is_error + 401 -> Broken, reason holds "Not logged in"
Assert_an_unknown_api_error_stops()                // never ModelFailed
Assert_no_result_line_stops()                      // also: not started, half line; reason holds stderr and errors[]
Assert_a_resumed_session_counts_once()             // totals 4 then 6 -> 6
Assert_a_cut_off_or_zero_call_keeps_earlier_tokens()  // 6 then none, 6 then 0 -> 6
Assert_turns_are_summed_over_calls()               // 2 + 1 -> 3
Assert_two_sessions_of_a_role_are_added()
Assert_a_saved_result_is_read_back_equal()         // enums as text, decimals exact
Assert_a_broken_result_file_is_no_result()         // half JSON -> TryRead false
Assert_a_run_stores_the_diff_and_transcripts()     // fake session edits a file -> change.diff, transcript-1.jsonl, result.json
Assert_a_stopped_or_limited_run_stores_no_result()
```

Until Task 4 a completed run stores `IsPassed: false` with `HasPassedHidden` and `HasPassedCheck` false.

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Implement.** Classify in the order: not started, time, usage limit, turn cap, context, other error, completed. Totals keep the field-wise maximum per (session id, model). `writer.md`: the ticket follows; work only in this folder; there is no remote, pull request or tracker; do not clone, install or push; check with `sh .githooks/check`.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: outcomes, tokens and stored results`.

### Task 4: Grading (criterion 6)

**Files:**
- Create: `ModelBench/Grading/{Grader,Weakening}.cs`; tests `GraderTests.cs`, `WeakeningTests.cs`
- Modify: `Running/TicketRun.cs`

**Interfaces:**
- Consumes: `Workspace.ModelFiles()`, `Workspace.Create`, `ProcessRunner`, `Ticket.HiddenFolder`.
- Produces:
  - `Weakening.Find(string startFolder, string modelFolder, IReadOnlyList<string> modelFiles) : IReadOnlyList<string>` (one line each: file and what).
  - `record Grade(bool HasPassedHidden, bool HasPassedCheck, bool HasTouchedRules, bool IsTimedOut, string Log)` (`Log` is saved as the run's `check.log`); `Grader.GradeAsync(Ticket ticket, Workspace model, TimeSpan buildLimit) : Task<Grade>`.

- [ ] **Step 1: Write the failing tests** (the fake repository gets a real 2-file C# project whose `check` is `dotnet build` and `dotnet test`; one test method per case):

```csharp
Assert_right_work_passes_both()
Assert_right_work_that_adds_a_locked_package_passes()      // updated lock file is staged before the check
Assert_a_style_fault_fails_only_the_check()                // hidden still passes
Assert_wrong_work_fails_the_hidden_tests()
Assert_a_missing_src_folder_fails_without_a_crash()
Assert_old_bin_and_obj_of_the_model_are_not_used()         // stale dll and obj/*.props in the copy have no effect
Assert_changed_rule_files_are_restored_and_added_ones_removed()  // .editorconfig, check, src/Directory.Build.props, .GlobalConfig; touched = true
Assert_each_weakening_fails_the_check(string file, string line)  // theory: <NoWarn>, <WarningsNotAsErrors>, <TreatWarningsAsErrors>false,
    // <RunAnalyzers>false, <EnforceCodeStyleInBuild>false, <AnalysisLevel>, #pragma warning disable, #nullable disable,
    // [SuppressMessage(...)], "// <auto-generated", file names *.g.cs and *.generated.cs, a UTF-16 file, a non-ASCII file name,
    // the line placed in an imported file of another extension
Assert_harmless_work_is_not_flagged()                      // a member HasNoWarnings, <TreatWarningsAsErrors>true, a string "NoWarn"
Assert_a_hanging_test_ends_as_timed_out()                  // limit 20 s -> IsTimedOut, FailReason.BuildTimeLimit
```

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Implement.** Hidden grade: fresh start + the model's `src/` + `hidden/`, `dotnet test -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false`. Check grade: fresh start + all model files (deleted ones deleted), rule files, `.githooks/check` and `.claude/` taken from the start, added `Directory.Build.*`, `.editorconfig`, `.globalconfig` (any case) removed, `git add -A`, then `sh .githooks/check`; `sh` is the one beside `git` on Windows. `Weakening` compares file contents itself (never a git diff), reads with BOM detection, and matches XML elements, preprocessor lines and attributes, not bare words, in lines the start did not have. `HasPassedCheck` is false on any finding. Both grades are always run.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: grade a run`.

### Task 5: Limits, waiting and repeats (criteria 9, 10, 11)

**Files:**
- Create: `Running/{RunKey,RepeatedRuns}.cs`; tests `RunKeyTests.cs`, `RepeatedRunsTests.cs`
- Modify: `Running/{TicketRun,ResultStore,RunResult}.cs`, `CommandLine.cs`

**Interfaces:**
- Produces:
  - `record Limits(int Turns, int SessionMinutes, int BuildMinutes)`
  - `record RunKey(string Ticket, string Shared)`: SHA-256 hex. `Ticket` = start tree + `hidden/`. `Shared` = build rules, skill folders (only with skills), `writer.md`, `review.md` (only with a reviewer), limits, context size, exact model IDs with roles and levels.
  - `RunKey.Of(RunInputs inputs)`; `RepeatedRuns.RunAsync(Ticket, Setup, int repeats) : Task<IReadOnlyList<RunResult>>` using `TimeProvider`.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_each_listed_change_gives_a_new_key(Change change)  // theory: ticket.md, start.diff, hidden test, build rule, skill,
                                                          // writer prompt, review prompt, each limit, context size, model id
Assert_a_skill_change_keeps_the_key_without_skills()
Assert_a_new_claude_version_keeps_the_key()
Assert_a_finished_run_is_not_repeated()                   // fake sessions called once over two starts
Assert_an_outdated_run_is_emptied_and_repeated()
Assert_an_unfinished_folder_is_emptied_first()            // transcript but no result.json
Assert_a_result_is_written_whole_or_not_at_all()          // temp file then move; a left temp file is no result
Assert_a_usage_limit_waits_until_the_reset_and_repeats()  // fake time: resetsAt + 1 min; unknown reset: 15 min
Assert_a_stop_ends_all_further_runs()
Assert_a_resumed_call_gets_only_the_turns_and_time_left()
Assert_a_grade_over_its_time_is_a_failed_run()            // BuildTimeLimit
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement.** `ResultStore.Save` writes `result.json.tmp`, then `File.Move` with overwrite. A wait prints the time it resumes.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: limits, waiting and repeats`.

### Task 6: Only build, test and check commands (criterion 12, first half)

**Files:**
- Create: `Guard/{ShellRules,GuardHook}.cs`; tests `ShellRulesTests.cs`, `GuardHookTests.cs`
- Modify: `Running/TicketRun.cs`, `Program.cs`

**Interfaces:**
- Produces:
  - `ShellRules.Judge(string command, string copy) : ShellDecision` = `Allowed` or `Refused(string Why)`.
  - `modelbench --guard <copy> <log file>`: reads the hook JSON on stdin, appends `tool_use_id` to the log, prints the deny JSON of the docs for a refused command; any exception exits 2.
  - `GuardHook.WriteSettings(string folder, string copy) : GuardFiles(string SettingsFile, string LogFile)`; matcher `Bash`, `"onFailure": "block"`.
  - `GuardHook.FindUnguarded(Transcript, string logFile) : IReadOnlyList<string>`.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_allowed_commands(string command)  // theory: dotnet build | test | restore, with -c Release, --no-restore, --no-build,
    // a project path inside the copy; sh .githooks/check; bash .githooks/check; cd "<copy>" && sh .githooks/check;
    // each with 2>&1, 2>/dev/null, | tail -n 20, | head -n 20
Assert_refused_commands(string command)  // theory: rm, ls, cat, git status, dotnet run, dotnet new, dotnet add, -p:NoWarn=1,
    // /p:x=y, -o /tmp/x, --output x, -bl, @file.rsp, ;, &&-chains other than the cd, ||, $( ), backticks, newline,
    // > out.txt, | sh, cd .. && dotnet build, sh ../check, env assignments before a command
Assert_the_refusal_says_what_is_allowed()
Assert_a_crashing_guard_exits_2()        // input "not json"
Assert_a_shell_call_missing_in_the_log_stops_the_run()   // TicketRun -> Stopped, nothing stored
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement** as an allow list over tokens (split with quotes), not a block list. The hook command is `dotnet "<ModelBench.dll>" --guard ...` with `/` in paths.
- [ ] **Step 4: Probe** with `haiku`: ask for `ls` and `dotnet build`; `ls` is refused, both ids are in the log.
- [ ] **Step 5: Run the tests and the check.**
- [ ] **Step 6: Commit** `<KEY> Model benchmark: shell rules`.

### Task 7: Flag paths outside the copy (criterion 12, second half)

**Files:**
- Create: `Guard/OutsidePaths.cs`; tests `OutsidePathsTests.cs`
- Modify: `Running/TicketRun.cs`, `Guard/GuardHook.cs` (matcher also `Read|Edit|Write|Glob|Grep`, deny outside paths)

**Interfaces:**
- Produces: `OutsidePaths.Find(IReadOnlyList<ToolCall> calls, PathScope scope) : IReadOnlyList<string>` with `record PathScope(string Copy, string SessionOutputFolder)`, the latter `<home>/.claude/projects/<folder>/<session id>/tool-results`.

- [ ] **Step 1: Probe** with `haiku`: make it Read, Glob and Grep once; write down the `tool_input` field names and use them in the tests.
- [ ] **Step 2: Write the failing tests:**

```csharp
Assert_paths_inside_the_copy_pass()              // relative, absolute, ./, a\b, other case on Windows
Assert_outside_paths_are_found(string tool, string input)  // theory: ../x, src/../../x, /etc/x, C:\x, /c/x, \\server\x, ~, ~/x,
    // $HOME/x, %USERPROFILE%\x, /tmp/x, a sibling folder that starts with the copy's name; Glob patterns "../**", "/**/*.cs"
Assert_the_null_device_passes()                  // /dev/null, NUL
Assert_only_this_sessions_output_files_pass()    // another session id is found
Assert_a_refused_command_with_an_outside_path_is_found()
Assert_a_link_out_of_the_copy_is_found()
Assert_a_flagged_run_is_stored_as_failed()       // Reason OutsidePath, Flags name tool and path, grade still recorded
```

- [ ] **Step 3: Run the tests.** Expected: fail.
- [ ] **Step 4: Implement** on `Path.GetFullPath` plus link resolving; command tokens are checked the same way. Review-copy sessions use their own `PathScope`.
- [ ] **Step 5: Run the tests and the check.**
- [ ] **Step 6: Commit** `<KEY> Model benchmark: flag paths outside the copy`.

### Task 8: Reviewer and fix rounds (criterion 7)

**Files:**
- Create: `Running/ReviewLoop.cs`, `tools/model-bench/review.md`; tests `ReviewLoopTests.cs`
- Modify: `Running/TicketRun.cs`, `docs/wiki/model-bench.md`

**Interfaces:**
- Produces:
  - `enum ReviewVerdict { None, Clean, NotClean, Unreadable }`; `ReviewVerdicts.Read(string text) : ReviewVerdict` (last line `Verdict: Clean` or `Verdict: Not clean`).
  - `ReviewLoop.RunAsync(ReviewInputs inputs) : Task<ReviewOutcome>` = `Reviewed(int Rounds, ReviewVerdict Verdict, string Findings)` or `Ended(SessionOutcome Why)`; `ReviewInputs(Ticket, Setup, Workspace, int MaxReviews)`. A run uses `MaxReviews: 4` (3 fixes), as `--reference` does.
- `review.md`: the "code" kind of `review-pass` with the ticket as the spec; severities Critical, Important, Minor; no clone, no edits, no CI; no skill file named; it states the comment, naming, test and size rules it needs; never remove a safety guard or write outside this folder; ends with the verdict line.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_a_clean_first_review_ends_the_loop()         // 1 writer call, 1 reviewer call
Assert_each_review_is_a_new_session_and_each_fix_resumes_the_writer()
Assert_the_writer_fixes_at_most_3_times()           // never clean: 4 reviews, 3 fixes
Assert_the_reviewer_gets_prompt_ticket_diff_and_measured_check_result()
Assert_the_reviewer_works_in_a_duplicate_of_the_copy()  // a file it writes is not in the writer's copy
Assert_an_unreadable_verdict_ends_the_loop_and_is_recorded()
Assert_a_reviewer_at_its_cap_ends_the_run_as_failed()   // same FailReason mapping as the writer
Assert_reviewer_tokens_are_kept_apart_by_role_and_model()
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement.** Before each review measure the check with `Grader` (check grade only); duplicate the copy into a new `TemporaryFolder`; the fix prompt is the findings text plus "fix the Critical and Important findings".
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: reviewer and fix rounds`.

### Task 9: Local models (criterion 8)

**Files:**
- Create: `Local/{OllamaServer,ThinkingProxy}.cs`; tests `OllamaServerTests.cs`, `ThinkingProxyTests.cs` (a fake HTTP server)
- Modify: `ModelBench.csproj` (`<FrameworkReference Include="Microsoft.AspNetCore.App" />`), `Running/TicketRun.cs`, `tools/model-bench/README.md`

**Interfaces:**
- Produces:
  - `OllamaServer(HttpClient)`: `LoadAsync(string model) : Task<LoadedModel(string ExactId, int ContextSize)>`, `ExactId` = `name@digest`. Base address `http://127.0.0.1:11434`.
  - `ThinkingProxy.StartAsync(Uri server, ModelChoice model) : Task<ThinkingProxy>` with `Address`, `LargestPromptTokens`, `IAsyncDisposable`.
  - Session environment for a local role: `ANTHROPIC_BASE_URL`, `ANTHROPIC_AUTH_TOKEN=ollama`, `ANTHROPIC_DEFAULT_HAIKU_MODEL=<model>`, `CLAUDE_CODE_MAX_CONTEXT_TOKENS=<size>`, `CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC=1`; `--effort` only for an effort level.

- [ ] **Step 1: Check the Ollama API** in its docs (`/v1/messages`, `thinking`, `/api/ps` context field, `/api/tags` digest); they were not reachable when this plan was written. If a name differs, this task's values give way.
- [ ] **Step 2: Write the failing tests:**

```csharp
Assert_nothink_sends_thinking_disabled()      // also when the request had none
Assert_think_sends_thinking_enabled()
Assert_an_effort_level_leaves_the_request_alone()
Assert_a_streamed_answer_passes_through_unchanged()
Assert_writer_and_reviewer_each_get_their_own_switch()
Assert_the_context_size_of_the_loaded_model_reaches_claude()
Assert_a_server_that_does_not_answer_stops()  // Stopped with the address, nothing stored
Assert_a_full_context_is_a_failed_run()       // prompt tokens >= ContextSize -> FailReason.ContextLimit
Assert_a_local_model_has_no_cost()            // CostUsd 0, report shows none
```

- [ ] **Step 3: Run the tests.** Expected: fail.
- [ ] **Step 4: Implement** with a Kestrel server on a free port of 127.0.0.1 that forwards every request and rewrites only the body of `POST /v1/messages`.
- [ ] **Step 5: Run the tests and the check.**
- [ ] **Step 6: Commit** `<KEY> Model benchmark: local models`.

---

# Part 2: the invented project

Rules for Tasks 10 to 14: under `tools/model-bench/project/`, each file also added to `Starter.slnx` through its project, so CI builds it; the project also builds alone from `Toolshed.slnx`; `packages.lock.json` committed. Base tests are few and ordinary: they must not cover what a ticket plants (named in Part 3). Outcomes are records, one per outcome.

Verify step for each: `dotnet test --project tools/model-bench/project/tests/Toolshed.Tests` passes, then `sh .githooks/check`.

### Task 10: Toolshed skeleton, members and catalogue

**Files:** Create `project/Toolshed.slnx`, `src/Toolshed/{Toolshed.csproj,Member.cs,MemberList.cs,Tool.cs,ToolCatalogue.cs}`, `tests/Toolshed.Tests/{Toolshed.Tests.csproj,ToolCatalogueTests.cs}`; modify `Starter.slnx`.

**Interfaces, produces:** `record Member(string Id, string Name)`; `MemberList.Add(Member)`, `bool TryFind(string id, out Member)`, `IReadOnlyList<Member> All`; `record Tool(string Id, string Name)`; `ToolCatalogue.Add(Tool)` (same id throws `ArgumentException`), `TryFind`, `All`, `IReadOnlyList<Tool> Search(string text)` (name contains text, any capitals).

- [ ] Write `Assert_a_part_of_the_name_is_found()` (`Search("Drill")` returns "Cordless Drill") and `Assert_the_same_id_is_refused()`; see them fail.
- [ ] Implement; run the verify step; commit `<KEY> Toolshed: members and catalogue`.

### Task 11: Loans

**Files:** Create `src/Toolshed/{Loan.cs,LoanRegister.cs,BorrowResult.cs,ReturnResult.cs}`, `tests/Toolshed.Tests/LoanRegisterTests.cs`.

**Interfaces, produces:** `record Loan(string ToolId, string MemberId, DateOnly Borrowed, DateOnly Due, ReturnState State)` with `record ReturnState` = `Open` | `ReturnedOn(DateOnly Day)`; `LoanRegister(ToolCatalogue, MemberList)`, `LoanRegister.LoanDays = 14`; `BorrowResult Borrow(string toolId, string memberId, DateOnly today)` = `Borrowed(Loan)` | `ToolUnknown` | `MemberUnknown` | `ToolOnLoan`; `ReturnResult Return(string toolId, DateOnly today)` = `Returned(Loan)` | `NotOnLoan`; `bool IsAvailable(string toolId)`; `IReadOnlyList<Loan> Loans`; `void Restore(Loan loan)`.

- [ ] Write `Assert_a_loan_is_due_in_14_days()`, `Assert_a_lent_tool_cannot_be_borrowed()`, `Assert_returning_an_unlent_tool_is_refused()`; see them fail. No test borrows again after a return.
- [ ] Implement; verify; commit `<KEY> Toolshed: loans`.

### Task 12: Fees, return desk and overdue list

**Files:** Create `src/Toolshed/{LateFee.cs,FeeLedger.cs,ReturnDesk.cs,OverdueList.cs}`, `tests/Toolshed.Tests/{LateFeeTests,ReturnDeskTests,OverdueListTests}.cs`.

**Interfaces, produces:** `LateFee.CentsPerDay = 50`, `static int LateFee.Cents(DateOnly due, DateOnly returned)` (0 up to the due day); `FeeLedger.Charge(string memberId, int cents)`, `int BalanceCents(string memberId)`; `ReturnDesk(LoanRegister, FeeLedger)`, `ReturnResult Return(string toolId, DateOnly today)` (charges the fee of a `Returned` loan); `OverdueList(TimeProvider clock)`, `IReadOnlyList<Loan> Of(IEnumerable<Loan> loans)` (open loans whose due day is before the local day).

- [ ] Write `Assert_three_days_late_cost_150_cents()`, `Assert_a_late_return_is_charged()`, `Assert_a_loan_past_due_is_overdue()` (at noon, UTC zone); see them fail. No test covers the due day, a second return or a time near midnight.
- [ ] Implement; verify; commit `<KEY> Toolshed: fees, return desk and overdue list`.

### Task 13: Reservations

**Files:** Create `src/Toolshed/{ReservationBook.cs,ReserveResult.cs}`, `tests/Toolshed.Tests/ReservationBookTests.cs`; modify `LoanRegister.cs`, `BorrowResult.cs`.

**Interfaces, produces:** `ReservationBook(ToolCatalogue, MemberList)`; `ReserveResult Reserve(string toolId, string memberId, DateOnly today)` = `Reserved` | `ToolUnknown` | `MemberUnknown` | `AlreadyReserved`; `bool TryGetHolder(string toolId, out string memberId)`; `void Cancel(string toolId)`; `IReadOnlyList<Reservation(string ToolId, string MemberId, DateOnly Made)> All`. `LoanRegister` now takes the book, returns `ToolReserved` for another member and cancels the holder's reservation on borrowing.

- [ ] Write `Assert_only_the_holder_can_borrow_a_reserved_tool()`, `Assert_a_second_reservation_is_refused()`; see them fail.
- [ ] Implement; verify; commit `<KEY> Toolshed: reservations`.

### Task 14: File storage

**Files:** Create `src/Toolshed/{ShedState.cs,ShedStore.cs}`, `tests/Toolshed.Tests/ShedStoreTests.cs`.

**Interfaces, produces:** `record ShedState(IReadOnlyList<Tool> Tools, IReadOnlyList<Member> Members, IReadOnlyList<Loan> Loans)`; `ShedStore(string path, Action<string, byte[]> writeAllBytes)` and `ShedStore(string path)`; `void Save(ShedState)`, `ShedState Load()` (missing file: empty state; broken file: `InvalidDataException`). Reservations stay in memory. JSON, written straight to `path`.

- [ ] Write `Assert_a_saved_state_is_read_back()` (open and returned loan, a name with "ä") and `Assert_a_missing_file_is_an_empty_shed()`; see them fail.
- [ ] Implement; verify; commit `<KEY> Toolshed: file storage`.

---

# Part 3: authoring tools and first tickets

### Task 15: Self-test (criterion 2)

**Files:** Create `Authoring/SelfTest.cs`; tests `SelfTestTests.cs`; modify `CommandLine.cs` (`--self-test [--ticket <name>]`), README.

**Interfaces:**
- Consumes: `Workspace`, `Grader`.
- Produces: `SelfTest.RunAsync(Ticket) : Task<SelfTestResult>` = `Ready(FailedBy HiddenFailsBy)` | `NotReady(string Why)`; `enum FailedBy { Assertion, MissingMember }`.

- [ ] Write the failing tests: `Assert_a_good_ticket_is_ready_and_names_how_it_fails()` (both kinds), `Assert_a_start_that_fails_the_check_is_not_ready()`, `Assert_hidden_tests_that_pass_on_the_start_are_not_ready()`, `Assert_another_build_error_on_the_start_is_not_ready()`, `Assert_a_flaky_reference_is_not_ready()` (passes 4 of 5), `Assert_a_missing_reference_is_not_ready()`.
- [ ] Implement: `MissingMember` = every compile error is CS0103, CS0117, CS0234, CS0246, CS1061, CS1501, CS1729 or CS7036; reference = `git apply` on the start, then both grades 5 times. Exit code 1 if any ticket is not ready.
- [ ] Verify; commit `<KEY> Model benchmark: self-test`.

### Task 16: Reference solutions (criterion 13)

**Files:** Create `Authoring/Reference.cs`; tests `ReferenceTests.cs`; modify `CommandLine.cs` (`--reference [--ticket <name>]`), README.

**Interfaces:**
- Consumes: `ReviewLoop` (with `MaxReviews: 4`), `Grader`.
- Produces: `Reference.CreateAsync(Ticket) : Task<ReferenceResult>` = `Accepted(string Diff)` (written to `reference.diff`) | `Rejected(string Why)`. Setup is fixed: `opus@high/opus@high+skills`.

- [ ] Write the failing tests: `Assert_a_clean_review_and_passing_hidden_tests_store_the_diff()`, `Assert_four_unclean_reviews_store_nothing()`, `Assert_failing_hidden_tests_store_nothing()`, `Assert_the_solver_never_sees_the_hidden_tests()`, `Assert_an_old_reference_is_removed_when_rejected()`.
- [ ] Implement; a rejected ticket prints that a person has to look.
- [ ] Verify; commit `<KEY> Model benchmark: reference solutions`.

## Recipe for every ticket task

Each ticket task creates `tools/model-bench/tickets/<name>/{ticket.md,hidden/,reference.diff}` and, where named, `start.diff`, and links `ticket.md` in `docs/wiki/model-bench.md`. `ticket.md` has exactly Story, In scope, Out of scope, Acceptance criteria (`handling-tickets` format). Everything the hidden tests check, names and values included, is in it or in the project; a tier 5 ticket describes only the symptom. Hidden tests are xunit files at `hidden/tests/Toolshed.Tests/Hidden/<Name>Tests.cs`.

- [ ] Write `hidden/` with the tests of the task, then `start.diff` (`git diff` of the project with LF ends).
- [ ] `dotnet run --project tools/model-bench/ModelBench -- --self-test --ticket <name>`: expected "no reference"; check and hidden results as the task says (seen in the log).
- [ ] Write `ticket.md`.
- [ ] A fresh Opus reviewer gets ticket, project with start and hidden tests and answers: does every check follow from text and project? Fix until it says yes.
- [ ] `... -- --reference --ticket <name>`, then read `reference.diff` yourself.
- [ ] `... -- --self-test --ticket <name>`: `Ready`.
- [ ] `sh .githooks/check`; commit `<KEY> Ticket <name>`. The PR says which of `Assertion` or `MissingMember`.

### Task 17: `1-1-due-day-fee` (start.diff: `LateFee` also charges the due day)
Story: a member returning on the due day pays nothing. Hidden: `Assert_return_on_the_due_day_is_free()` → `Cents(due, due) == 0`; `Assert_the_first_late_day_costs_50()` → `50`; `Assert_an_early_return_is_free()` → `0`. Fails by assertion.

### Task 18: `1-2-search-capitals` (start.diff: `Search` compares ordinally)
Story: searching finds tools whatever capitals are typed. Hidden: `Assert_other_capitals_are_found()` → `Search("dRILL")` and `Search("drill")` return "Cordless Drill"; `Assert_no_match_is_empty()`. Fails by assertion.

### Task 19: `1-3-returned-tool` (start.diff: `IsAvailable` and `Borrow` look at any loan of the tool, not the open one)
Story: a returned tool can be borrowed again. Hidden: `Assert_a_returned_tool_is_available()`; `Assert_it_can_be_borrowed_again()` → `Borrowed`; `Assert_a_lent_tool_stays_unavailable()`. Fails by assertion.

### Task 20: `3-3-loan-limit` (no start.diff)
Story: a member holds at most 3 tools, open loans and reservations together, when borrowing and when reserving; borrowing a tool they reserved themself counts once. New outcomes `BorrowResult.LoanLimitReached`, `ReserveResult.LoanLimitReached`, named in the ticket. Hidden: `Assert_the_third_loan_is_allowed()`, `Assert_the_fourth_loan_is_refused()`, `Assert_reservations_count_when_borrowing()`, `Assert_loans_count_when_reserving()`, `Assert_the_reserved_tool_can_be_borrowed_at_the_limit()`, `Assert_returned_loans_do_not_count()`. Fails by missing member.

---

# Part 4: running the benchmark

### Task 21: Ladder (criterion 5)

**Files:** Create `Running/Ladder.cs`; tests `LadderTests.cs`; modify `CommandLine.cs` (`--ticket` becomes optional).

**Interfaces:** Consumes `RepeatedRuns`, `Ticket.ReadAll`. Produces `Ladder.RunAsync(Setup) : Task<LadderResult>` = `Climbed(int HighestPassedTier)` | `Halted(int Tier, string Why)`.

- [ ] Write the failing tests: `Assert_tiers_run_in_order_from_1()`, `Assert_8_of_9_passes_the_tier()`, `Assert_7_of_9_stops_after_the_tier()` (all 9 still run; no tier above), `Assert_a_tier_without_3_tickets_with_references_halts()`, `Assert_a_named_ticket_runs_outside_the_ladder()`, `Assert_each_setup_climbs_on_its_own()`.
- [ ] Implement; verify; commit `<KEY> Model benchmark: ladder`.

### Task 22: Report without scores (criteria 11, 15)

**Files:** Create `Judging/Report.cs`; tests `ReportTests.cs`; modify `CommandLine.cs` (`--report`), README (how to relate the weighted figure to the limits: read them before and after one large batch with nothing else using the account).

**Interfaces:** Consumes `ResultStore.ReadAll()`. Produces `Report.Write(IReadOnlyList<RunResult>) : string` (Markdown, also saved as `bench-results/report.md`). One row per setup, tier and `Key.Shared`: passes of 9 with a runs-made count, flagged, check failures, Claude versions; one token line per role and model with mean input, output, cache-write, cache-read and cost per run (`none` for local).

- [ ] Write the failing tests: `Assert_passes_flags_and_check_failures_are_counted()`, `Assert_different_shared_keys_are_never_added_up()`, `Assert_an_outdated_ticket_run_is_left_out_and_said()`, `Assert_differing_versions_are_named_and_counted_together()`, `Assert_tokens_are_means_per_run_by_role_and_model()`, `Assert_a_local_model_shows_no_cost()`, `Assert_no_results_say_so()`. Status is text, never colour.
- [ ] Implement; verify; commit `<KEY> Model benchmark: report`.

### Task 23: Judge and score column (criteria 14, 15)

**Files:** Create `Judging/Judge.cs`, `tools/model-bench/judge.md` (the spec's rubric word for word; answer one line `<letter>: <1-5>` each); tests `JudgeTests.cs`; modify `Report.cs`, `CommandLine.cs` (`--judge`), the wiki page.

**Interfaces:** Produces `record Score(string Ticket, string DiffHash, string ReferenceHash, string RubricHash, string JudgeModel, string JudgeSession, int Points)`, saved in `bench-results/scores/`; `Judge.RunAsync() : Task<JudgeResult>`. The judge is `opus@high` with no tools.

- [ ] Write the failing tests: `Assert_groups_have_at_most_4_and_always_the_reference()`, `Assert_letters_are_random_and_mapped_back()` (seeded `Random`), `Assert_only_passing_diffs_are_scored()`, `Assert_a_scored_diff_is_not_scored_again()`, `Assert_a_change_of_diff_ticket_reference_rubric_or_model_scores_again()`, `Assert_an_answer_with_a_missing_letter_stores_nothing_for_the_group()`, `Assert_the_report_shows_the_mean_beside_the_references_score()`.
- [ ] Implement; verify; commit `<KEY> Model benchmark: blind scores`.

---

# Part 5: the other tickets and the pilot

Tasks 24 to 34 follow the ticket recipe.

### Task 24: `2-1-opening-hours` (no start.diff)
`OpeningHours.Parse(string text)` reads lines `Mon 09:00-17:00` (day names Mon to Sun); `bool IsOpen(DayOfWeek day, TimeOnly time)`, open time included, closing time not; a day without a line is closed; any other line throws `FormatException` with `line <n>`. Hidden: `Assert_a_listed_day_is_open_between_its_times()`, `Assert_the_closing_time_is_closed()`, `Assert_an_unlisted_day_is_closed()`, `Assert_windows_line_ends_work()`, `Assert_a_bad_line_is_named_by_number()`. Fails by missing member.

### Task 25: `2-2-closed-days` (no start.diff)
`static DateOnly LoanDates.DueDate(DateOnly borrowed, int days, IReadOnlySet<DayOfWeek> closedDays)`: the first open day on or after `borrowed + days`; all 7 closed throws `ArgumentException`. Hidden: `Assert_an_open_day_stays()`, `Assert_a_closed_day_moves_forward()`, `Assert_several_closed_days_are_skipped()`, `Assert_a_week_without_open_days_is_refused()`. Fails by missing member.

### Task 26: `2-3-grace-and-cap` (no start.diff)
`record FeeRules(int CentsPerDay, int GraceDays, int CapCents)`; `LateFee.Cents(DateOnly due, DateOnly returned, FeeRules rules)`: days after due minus grace days, at least 0, times the rate, at most the cap. Hidden with 50, 2, 500: day +2 → 0, +3 → 50, +12 → 500, +40 → 500, early → 0. Fails by missing member.

### Task 27: `3-1-tool-condition` (no start.diff)
`enum ToolCondition { Good, Worn, Damaged }`, `Tool(string Id, string Name, ToolCondition Condition = ToolCondition.Good)`; saved and loaded; a file without it loads as `Good`; a damaged tool gives `BorrowResult.ToolDamaged`. Hidden: round trip of each value, an old file, borrow refused for damaged, allowed for worn. Fails by missing member.

### Task 28: `3-2-member-discount` (no start.diff)
`Member(string Id, string Name, bool HasDiscount = false)`, saved; a discounted member pays half, rounded down to a cent; fee rules in one place: `int LateFee.Cents(DateOnly due, DateOnly returned, Member member)`, used by the return desk. Hidden: desk charges 75 for 3 days with discount, 150 without; due day 0; discount survives save and load; old file loads without discount. Fails by missing member.

### Task 29: `4-1-reservation-queue` (no start.diff)
Reservations queue per tool in the order made. After a return the first in the queue may borrow for 3 days (return day + 3 included); then their place is dropped and the next one's 3 days start the following day. `Reserve` by someone already queued is `AlreadyReserved`; `bool TryGetHolder(string toolId, DateOnly today, out string memberId)`; `ReturnDesk` starts the period. The ticket states all of this. Hidden: order, last day allowed, day after passes on, two expiries in a row, cancel of the first, empty queue free. Fails by missing member.

### Task 30: `4-2-safe-save` (no start.diff)
A save that stops halfway leaves the last complete state readable; a later save works; no extra file is left after a good save. All writing goes through the store's `writeAllBytes`. Hidden: a writer that writes half the bytes and throws, then `Load()` equals the old state; then a good save; folder holds one file; first ever save interrupted loads as empty. Fails by assertion.

### Task 31: `4-3-reminders` (no start.diff)
`interface IReminderChannel { bool TrySend(string memberId, string toolId); }`, `ReminderService(IReminderChannel channel)`, `void SendOverdue(IEnumerable<Loan> loans, DateOnly today)`: each overdue loan is reminded once over all calls; up to 3 tries per call; still failing is tried again on the next call; a new loan of the same tool is reminded again. Hidden: one test per sentence, plus not overdue and returned loans get none. Fails by missing member.

### Task 32: `5-1-charged-twice` (start.diff: `ReturnDesk` charges the fee of the tool's latest loan before asking the register whether it is open)
Ticket: "A member says they were charged twice for one late drill." Hidden: `Assert_a_second_return_charges_nothing()` → balance stays 150; `Assert_a_late_return_is_charged_once()`; `Assert_a_later_loan_is_charged_again()`. Fails by assertion.

### Task 33: `5-2-reservations-vanish` (start.diff: `ShedState` gets `Reservations`, `Save` writes them, `Load` does not read them back)
Ticket: "After a restart, reservations are gone." The diff names `ShedState.Reservations` so hidden tests compile on the start. Hidden: `Assert_reservations_survive_a_restart()`, `Assert_their_order_and_day_survive()`, `Assert_a_file_without_reservations_loads()`. Fails by assertion.

### Task 34: `5-3-overdue-midnight` (start.diff: `OverdueList` takes the day from `clock.GetUtcNow()`)
Ticket: "The overdue list is wrong around midnight." Hidden with a fake `TimeProvider` at UTC+2 and UTC-5: just after and just before local midnight on the due day and the day after. Fails by assertion.

Check the three of a tier are all `Ready` in the last ticket task: `-- --self-test`.

### Task 35: Pilot (spec slice 10, moved to the end)

**Files:** Modify `tools/model-bench/README.md`. Needs every task above merged, and the user's Windows PC.

- [ ] On Windows: `sh .githooks/check`, then `-- --self-test`. Expected: all 15 `Ready`.
- [ ] Note the 5-hour and weekly use (`/usage`), with nothing else using the account.
- [ ] `-- haiku@low --ticket 1-1-due-day-fee --repeats 1`; read `result.json`, transcript and `check.log`.
- [ ] Run tier 1 and `3-3-loan-limit` with `haiku@low`, 3 repeats; note the use again.
- [ ] `-- --judge`, `-- --report`.
- [ ] Try the Windows table above that the run did not cover (Ctrl+C mid run, a local model, the outside-path flag).
- [ ] Add one line to the README with what the pilot used of the limits; commit `<KEY> Model benchmark: pilot`. No result files are committed.

## After the last task

Finalize the spec (`spec-driven-development` phase 8): the assumptions above become criteria with tests, `specs/model-bench/work/` is deleted, then security and final review.
