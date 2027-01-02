# Model Benchmark Implementation Plan

> **For agentic workers:** Implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A repeatable benchmark that runs a coding tool headless on 15 tickets of an invented project and reports which setup passes which tier and what it costs. It is built in four stages, each of which ends with something that runs; the first needs no sandbox and no PC.

**Architecture:** A C# console runner builds a fresh work folder outside any repository (copy of the ticket's start, temporary folder, with skills a bare `origin`), runs the sessions on it (Claude models in isolated `claude -p` sessions, local models in one of six wrappers inside a Docker Sandbox), grades the result in further fresh copies and stores one `result.json` per run. The ladder, the report and the judge work from those files and the ticket folders alone. A sandboxed local session reaches only the runner's proxy. Builds and tests the runner starts go through one interface, `IBuildHost`: on the computer in stage 1 (`--builds local`, Claude models only), in a sandbox from stage 3 on.

**Tech Stack:** .NET 10, xunit.v3 4.0.4, System.Text.Json, ASP.NET Core (framework reference, local proxy only), git, Claude Code CLI, Ollama, Docker Sandboxes (`sbx`), and inside the sandbox template Claude Code, OpenCode 1.19.6, Codex CLI 0.180.0, Pi 1.12.0, Qwen Code 0.32.0 (needs Node 22 or newer) and Goose 1.64.0 (not repo packages).

**Spec:** [../spec.md](../spec.md) and the area files it lists, with the exact rules of each criterion in [rules.md](rules.md). Read both and [lessons.md](lessons.md) with this plan.

## Global Constraints

- One task is one PR is one story. The master session creates the story; `<KEY>` below is its key, first in commit and PR titles. No tracker links in the repo.
- The repo is public: no private information, no real paths or account data in files or fixtures.
- All code is C#. Rules (`writing-code-well`, `coding-guidelines` with `clean-csharp.md`): methods ≤ 30 lines, files ≤ 300, lines ≤ 120, complexity ≤ the limit in `CodeMetricsConfig.txt`, test names start with `Assert_`, one result type per outcome, no `null` for success.
- Never add or update packages beyond the ones named here. SonarAnalyzer stays at 9.32.0.97167.
- A project is never named `Task`; names: `ModelBench`, `ModelBench.Tests`, `Toolshed`, `Toolshed.Tests`.
- Money is whole cents (`int`), token counts `long`, cost `decimal`, days `DateOnly`.
- Every new `.md` file is linked from `docs/wiki/model-bench.md` in the same PR (`WikiTests`). Task 1 creates that page, linked from `docs/README.md` and back.
- **No benchmark run before the owner allows it.** The owner chose A on 27 Dec 2026 (SFGR-261): the first run is Task 23R, after stage 1 is merged (since 31 Dec 2026 also after what Task 23R names). Tests use mock sessions. Real `claude` calls are allowed only for the probes named in a step and for `--reference-spec` and `--reference` on a ticket.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build or test run.
- A tier passes with at least 8 of its 9 runs (3 tickets, 3 repeats).
- The check command for every task is `sh .githooks/check`; all runner tests run with `dotnet test --project tools/model-bench/ModelBench.Tests`.
- Each code step follows test first: the test is seen failing before the code.

**Decided by the user:** `--reference` for a ticket (Task 17 for the four first tickets, Tasks 25 to 35) may start real sessions before the whole feature is merged. The repo's `writing-plans` skill, which the with-skills copy needs, is merged on main.

## Order of work

One task is one pull request, except Tasks 0a, 0b, 23R and 36, which are done on a computer. Task numbers are kept from the earlier plan, so they are not in counting order.

| Stage | Tasks, in order | Ends with | Needs |
|---|---|---|---|
| 1 | Task 1 first. Then chain A: 11, 12, 13, 14, 15, and beside it chain B: 2, 2A, 3, 4, 5, 6, 7, 3B. Then 16, then 18 to 21 (side by side), 23 | 23R: the first run (choice A, decided 27 Dec 2026; it now also waits for what Task 23R names, Tasks 82 to 86 among them) | Any computer with Claude Code signed in |
| 2 | 8, 10, 17, 22, 24; beside them 25 to 35, each after 17; 53 and 81 before the next `--reference` | All 15 tickets `Ready` with a Fable reference | The same |
| 3 | 0a (any time, by a session on the PC), 3A, 9, 0b, 9A, then 9B to 9F (side by side), 23A, 39, 40, 41, 42 (once per wrapper, side by side), 45, 46, 47, 43, 48, 24A, 24B, 50, 52, 54, 55, 56, 58, then 59 to 63, 63A, 64 to 67, 67A, 78, 68 (the user approves the specs), 69, then 80, 82 to 86, 44, the screen runs, 49, the finals run, 37; 51 after 50 and before the first Claude run with skills in bubblewrap | All six wrappers screened with skills, the best compared with 3 runs, one winner, and the two review methods compared | The PC with `sbx` and Ollama |
| 4 | The review test and spec review test runs; their tasks are done in stage 3 (24A, 24B, 50; 70 to 75 after Task 68; 79 before Task 73; 76 after Task 74); 77 is done before Task 36; 98 to 102 before the first review of either review test | The review test, with skills, and the spec review test | The PC for local models |
| Last | 36, in two parts that may run side by side: C (cloud, all-Claude setups, `--builds bwrap`) and P (PC, setups with a local model) | The full run and Fable's comparison | P: the PC. C: a cloud session |

Stage 3 hardly waits for stage 2: Task 0a needs nothing, Task 3A needs stage 1 and what Task 0a noted, Tasks 9 and 9A need Task 8 as well (a reviewer's own thinking switch; `Takeover` and `InstructionFiles`), and the skills part of 9A and Tasks 39 to 43 need Task 10. Nothing of stage 1 or 2 waits for the second stage. Tasks 40 and 41 change what Task 10 built.

## Assumptions added by this plan

They move into the spec at finalize where they define behavior.

- Setup text is `writer[@level][/reviewer[@level]][+skills][~wrapper]`, for example `haiku@low/opus@high+skills` or `gpt-oss:20b~pi`; wrappers are `claude`, `opencode`, `codex`, `pi`, `qwen`, `goose`.
- A Claude model is `haiku`, `sonnet`, `opus`, `fable` or `claude-*` and takes efforts only; its missing level is `low`. Every other name is an Ollama model; its missing level is `nothink`.
- For `--reference` an unreadable verdict counts as not clean.
- Ollama already runs; the runner neither starts nor stops it.
- A ladder stops with a message at a tier that does not have 3 tickets with a `reference.diff`.
- `tools/model-bench/writer.md` and `writer-skills.md` hold the writer prompts, without and with skills. With skills, `writer-skills.md` is the brief of criterion 35, and `<KEY>` is the ticket's folder name.
- Plans are written with the repo's own `writing-plans` skill, part of the copied `.claude`. No session loads a plugin.
- The user decided (2026-12-26): superpowers is not part of the with-skills setup.
- The user decided (2026-12-26): Fable writes the comparison of the benchmark's results and is its reviewer.
- The user decided (27 Dec 2026): Fable at high effort makes and reviews every reference; Fable is the judge of scores and of the review test's findings; between wrappers with the same passed runs a free, open-source wrapper comes before Claude Code, then the fewest tokens decide. What that decision said of runs and reviews without skills is replaced by SFGR-642 (Tasks 82 to 86).
- The starter's skill copy change puts the skill originals in `skills/` and committed copies in `.claude/skills` and `.agents/skills`. The with-skills copy takes `.claude` only; the runner builds `.agents/skills` itself where a wrapper needs it (Task 42).
- The proxy listens on port 11500 of 127.0.0.1; a sandbox reaches it as `host.docker.internal:11500`.
- Where builds run is `--builds local` or `--builds sandbox` (the default; before Task 3A it stops with "the sandbox is not built yet"). `local` is refused for any setup, review or copy with a local model.
- No command has a default local model: `--wrappers-skills` and `--finals` need `--models`. The one exception is the rehearsal (Task 54), whose model gives no result of the benchmark.
- `--rehearse [<model>]` runs every wrapper setup once, as Task 54 says, so that faults show before a long run (criterion 45).
- The owner decided (30 Dec 2026): all six wrappers are screened (1 run per screen ticket, with skills by handoff, since SFGR-642 without skills only as the fallback); the top two, and a close third, go to the finals: 3 runs by handoff, and 3 as a continuous worker where they have subagents (`--wrappers-skills`, `--finals`, Tasks 40 to 44 and 82 to 86). Comparing wrappers with a separate reviewer stays out.
- The record is `bench-results/winner-skills.txt`, written by the finals; the reports are `screen.md` and `finals.md`.
- A wrapper found unable to give subagents (Task 49) is added to `TwoBest.WithoutSubagents`, in code; the finals then run no continuous worker for it.
- The owner's decisions from the design review (30 Dec 2026) are in [campaign.md](../campaign.md), "Decided by the owner"; the tasks they add or change are listed before Task 40.
- The first run (Task 23R) is `haiku@low+skills` and `sonnet@low+skills`; the owner may name others.
- The user decided (31 Dec 2026, SFGR-620): the spec test is separate from the writing test (spec, "Writing and spec are tested apart"; Tasks 59 to 69). It replaces the spec score of SFGR-619, which was never merged.
- The user decided (31 Dec 2026, SFGR-620), after reviewing that change: the spec judge is blind, the spec test runs only with skills and has its own leaderboard, and spec review is a test of its own with its own leaderboard (the spec and its area files, "Decided by the owner"; Tasks 63 to 67A and 70 to 75). The code review test and the writing test get ordered leaderboards too (Tasks 76 and 77).

## Review Focus

1. A Windows checkout with `core.autocrlf=true`: `start.diff` still applies, and the same ticket gives the same key as on Linux (Task 1).
2. A session that ends without a `result` event, prints a half line or an unknown event: never stored as passed or failed; the runner stops with the reason (Task 3).
3. The runner is killed mid run or mid write: the next start empties that run's result and work folders, repeats it, and no half `result.json` counts (Task 5).
4. Emptying a folder with read-only git objects, or with a link pointing outside: it is emptied, and nothing outside the runner's own folders is touched (Task 1).
5. The hook that guards commands does not start or crashes (Claude Code then lets the call through): the run is not stored and the runner stops (Task 6).

## Can only be tested on Windows

The runner is used on Windows; CI and cloud sessions are Linux. Each PR lists its points under "Not tested" with these steps for the user; Task 36 runs them all.

| Point | Task |
|---|---|
| `claude` is found and started (`claude.exe` or `claude.cmd`), prompt with non-ASCII text arrives intact | 2 |
| `sh` found beside Git, `.githooks/check` runs; `core.autocrlf=true` checkout | 1, 4 |
| Sign-in and `dotnet build` work with only the listed variables | 2A, 4 |
| Killing the whole process tree at a time limit, also a `dotnet test` child | 2, 4 |
| Emptying folders with read-only and briefly locked files; long paths; `:` in model names | 1, 5 |
| The hook command starts from Claude Code's shell; drive letters, `/c/...`, `\\` and case in the path check; `NUL` | 6, 7 |
| Ollama: context size read, thinking switch obeyed, context overflow noticed | 9 |
| Everything with `sbx`: shared folder and its path inside, deny rules, closed port, offline build, killing a sandbox at a time limit, each wrapper inside | 0a, 0b, 3A, 9A to 9F, 38 |

## Facts checked (Claude Code 2.1.358, Linux, 2026-12-25)

- `--output-format stream-json` needs `--verbose`. First line: `{"type":"system","subtype":"init",…,"model","claude_code_version","session_id","tools"}`, printed before any API call.
- Last line `{"type":"result",…}`: `subtype` (`success`, `error_max_turns`), `is_error`, `terminal_reason` (`completed`, `max_turns`, `api_error`), `api_error_status`, `api_error_type`, `errors[]`, `result`, `session_id`, `num_turns`, `modelUsage{<id>{inputTokens,outputTokens,cacheReadInputTokens,cacheCreationInputTokens,costUSD}}`. A failed login is `subtype: success`, `is_error: true`, status 401. The turn cap exits with code 1.
- `modelUsage` of a resumed session is a running total. `num_turns` is per call.
- `{"type":"rate_limit_event","rate_limit_info":{"status","resetsAt"(unix seconds),"rateLimitType"}}`.
- A PreToolUse hook that answers `permissionDecision: "deny"` blocks under `acceptEdits`. Its stdin has `tool_name`, `tool_input`, `cwd`, `tool_use_id`. Per the docs, only exit 2 blocks on a crash; `"onFailure": "block"` on the hook makes other failures block (2.1.295+).
- `tool_input` names (2026-12-27): `file_path` for Read, Edit and Write; `pattern` and `path` for Glob; `pattern`, `path` and `glob` for Grep. The hook's stdin also has `transcript_path`, `<…>/<session id>.jsonl`.
- A call that Claude Code finds invalid, such as an Edit whose text is not in the file, gets a result that starts with `<tool_use_error>` and never reaches the hook.
- Long tool output is saved under `~/.claude/projects/<folder>/<session id>/tool-results/`.
- **Not checked:** the effect of `CLAUDE_CODE_DISABLE_CLAUDE_MDS` and `CLAUDE_CODE_MAX_CONTEXT_TOKENS`, hooks and usage of subagents, everything about Ollama (each has a probe step). The error shape of a used-up limit is unknown until one is seen; of a full context until Task 3 or 9 provokes one.

- Todo tools (Claude Code's documentation, "Track todos", read 30 Dec 2026; nothing run): from 2.1.268 on, `TodoWrite` and the four task tools are there by default only on some Claude models (Opus 4.7, Sonnet 4.6, Haiku 4.5 and earlier), not on newer ones or unknown model IDs. Naming one in `--tools` or `CLAUDE_CODE_ENABLE_TODO_TOOLS=1` opts in; `CLAUDE_CODE_ENABLE_TASKS=0` gives `TodoWrite` instead of the four.

**Sandbox and wrappers, read from their docs and packages (2026-12-25; nothing run in a sandbox):**

- `sbx create shell <folder> --name <n> -t <template> --skills off --static-mcp none --deny-network <host:port>`; `sbx exec -i -w <folder> -e K=V <n> <command>` returns the command's exit status, 125 when `sbx` could not run it; `sbx rm <n> --force`; `sbx template save <n> <tag>`; `sbx policy init deny-all` works only before a preset is set; `sbx policy allow network localhost:<port>`; a deny rule wins over an allow rule. A shared folder keeps the host's absolute path (its form for a Windows path is not checked).
- A sandbox holds its own `/c/AGENTS.md`, one folder above the shared folder (about 3,000 tokens; reported 2026-12-26, not checked from a cloud session). Wrappers read instruction files of parent folders, so the runner removes it from every sandbox and checks.
- OpenCode 1.19.6: `opencode run --format json --auto -m <provider>/<model>`; `OPENCODE_CONFIG`, `OPENCODE_DISABLE_AUTOUPDATE`, `OPENCODE_DISABLE_MODELS_FETCH`, `OPENCODE_DISABLE_LSP_DOWNLOAD`, `OPENCODE_DISABLE_DEFAULT_PLUGINS`, `OPENCODE_DISABLE_CLAUDE_CODE`; a custom provider names an AI SDK package and `options.baseURL` (`@ai-sdk/anthropic` for the messages API; `@ai-sdk/openai-compatible` uses the chat API, which the proxy refuses).
- Codex 0.180.0 `exec` has `--json`, `-C`, `--skip-git-repo-check`, `--ephemeral`, `--ignore-rules`, `--no-subagents`, `--web-search disabled`, `--dangerously-bypass-approvals-and-sandbox`; a provider from `config.toml` with `wire_api = "responses"` calls only `/v1/responses`.
- Pi 1.12.0: `--print --mode json`, `models.json` with `api: "anthropic-messages"` and `contextWindow`, `PI_CODING_AGENT_DIR`, `PI_OFFLINE`.
- Qwen Code 0.32.0 (`@qwen-code/qwen-code`; run on Linux, outside a sandbox, against a mock server, 2026-12-26): reads the prompt from stdin; `--auth-type openai-responses --openai-base-url <url>/v1` calls only `/v1/responses`; `-o json` prints an array whose last element has `result` and `session_id`; `--resume <id>` continues it; `--exclude-tools` takes `agent`, `skill`, `web_fetch`. With `QWEN_CODE_MODELS_DEV=off` and `QWEN_USAGE_STATISTICS_ENABLED=false` it asked no outside host (without them it asks models.dev and an Aliyun host). With the settings of Task 9E one prompt made one request; without them it also asked `/v1/models` and `/props` and made a second request to extract memories. It reads `QWEN.md`, `AGENTS.md`, `.qwen/skills` and `.agents/skills` (of the folder and of `HOME`), not `CLAUDE.md` or `.claude`. `--safe-mode` and `--bare` also drop `AGENTS.md`.
- Goose 1.64.0 (npm `@aaif/goose-binary-linux-x64`, published by the Goose project; run the same way): `run -i -` reads stdin; provider `openai` with `OPENAI_HOST` and `OPENAI_BASE_PATH=v1/responses` calls `/v1/responses` (and `GET /v1/models`, which may fail); `-q --output-format json` prints `messages` and `metadata`; `-n <name>` names the session and `--resume -n <name>` continues it. It asks models.dev at start and goes on when that is refused; no setting for it was found. `--no-profile --with-builtin developer` leaves shell, file and `load_skill` tools, without subagents; two built-in skills (`web-search`, `goose-doc-guide`) stay. It reads `AGENTS.md`, `.goosehints`, `.claude/skills` and `.agents/skills`. Without `-n` it makes an extra request to name the session.
- Read from the packages on 27 Dec 2026, nothing run: Pi 1.12.0 has no subagents of its own ("skips features like sub-agents"); its package holds `examples/extensions/subagent`, which starts `pi --mode json -p --no-session [--model <m>] [--tools <list>]` per subagent and reads agent definitions from `<PI_CODING_AGENT_DIR>/agents/*.md`; Pi reads skills from `.agents/skills` of the folder and of `HOME`. Qwen Code 0.32.0 reads subagent definitions from `.qwen/agents` of the folder and of `HOME`. The rest of what the five wrappers need with skills is in [rules.md](rules.md), "With skills in another wrapper", with what is not checked.
- Ollama: `/v1/messages` and `/v1/responses` refuse a too long prompt, `/v1/chat/completions` cuts it silently; `thinking.type: "disabled"` and `reasoning.effort: "none"` switch thinking off, gpt-oss to `low`.

## File Structure

```
tools/model-bench/
  README.md  review.md  writer.md  writer-skills.md  judge.md  judge-findings.md
  ModelBench/
    Program.cs, CommandLine.cs        arguments to a command
    Copies/    RepositoryFiles.cs, Ticket.cs, ReviewCases.cs, Workspace.cs, TemporaryFolder.cs, Git.cs
    Sessions/  Setup.cs, ClaudeCommand.cs, PassedVariables.cs, ProcessRunner.cs, Transcript.cs, SessionOutcome.cs, Usage.cs
    Grading/   Grader.cs, Weakening.cs, IBuildHost.cs, LocalBuildHost.cs
    Running/   RunKey.cs, ResultStore.cs, RunResult.cs, TicketRun.cs, ReviewLoop.cs, Ladder.cs, FirstStage.cs, TwoBest.cs, SecondStage.cs, ReviewTest.cs, ReviewStore.cs, UsageWait.cs, Regrade.cs
    Guard/     ShellRules.cs, OutsidePaths.cs, GuardHook.cs
    Sandbox/   ISandbox.cs, DockerSandbox.cs, SandboxBuildHost.cs, SandboxChecks.cs, Template.cs, InstructionFiles.cs, Takeover.cs
    Sessions/Wrappers/ Wrapper.cs, LocalSessions.cs, {ClaudeCode,OpenCode,Codex,Pi,Qwen,Goose}Launch.cs
    Sessions/Wrappers/Skills/ SkillsLaunches.cs, and <Name>SkillsLaunch.cs for five wrappers (Task 42)
    Local/        OllamaServer.cs, ModelProxy.cs, LocalOutcome.cs
    Authoring/ SelfTest.cs, Reference.cs
    Judging/   Judge.cs, Report.cs, StageReport.cs, FindingMatches.cs
  ModelBench.Tests/                   one test file per class above, Mocks/ for shared mocks
  project/                            Toolshed.slnx, src/Toolshed/, tests/Toolshed.Tests/, .githooks/check
  tickets/<tier>-<n>-<name>/          ticket.md, start.diff, hidden/, reference.diff, planted-<n>.diff and .md
```

---

# Stage 1: the first run

## The invented project

Rules for Tasks 11 to 15: they come after Task 1, which adds the `.editorconfig` exemption for test names under `tools/model-bench/project/tests` and makes the copy Task 11 verifies in. Under `tools/model-bench/project/`, each file also added to `Starter.slnx` through its project, so CI builds it; the project also builds alone from `Toolshed.slnx`; `packages.lock.json` committed. Base tests are few and ordinary: they must not cover what a ticket plants (named in the ticket tasks). Outcomes are records, one per outcome. Project, hidden tests and planted changes follow `coding-guidelines`, among them: a test double is a "mock"; test values have a name, never a bare row of `true` and `false`; a constructor only keeps what it gets (`new ShedStore(path)` reads and writes nothing); a parameter keeps its value.

Verify step for each: `dotnet test --project tools/model-bench/project/tests/Toolshed.Tests` passes, then `sh .githooks/check`.

### Task 11: Toolshed skeleton, members and catalogue

**Files:** Create `project/.githooks/check` (the starter's `.githooks/check` without its three tests of the starter's own hooks: restore, lock file check, build, tests), `project/Toolshed.slnx`, `src/Toolshed/{Toolshed.csproj,Member.cs,MemberList.cs,Tool.cs,ToolCatalogue.cs}`, `tests/Toolshed.Tests/{Toolshed.Tests.csproj,ToolCatalogueTests.cs}`; modify `Starter.slnx`.

**Interfaces, produces:** `record Member(string Id, string Name)`; `MemberList.Add(Member)`, `bool TryFind(string id, out Member)`, `IReadOnlyList<Member> All`; `record Tool(string Id, string Name)`; `ToolCatalogue.Add(Tool)` (same id throws `ArgumentException`), `TryFind`, `All`, `IReadOnlyList<Tool> Search(string text)` (name contains text, any capitals).

- [ ] Write `Assert_a_part_of_the_name_is_found()` (`Search("Drill")` returns "Cordless Drill") and `Assert_the_same_id_is_refused()`; see them fail.
- [ ] Implement; run the verify step, and `sh .githooks/check` in a copy made as Task 1 makes it (passes); commit `<KEY> Toolshed: members and catalogue`.

### Task 12: Loans

**Files:** Create `src/Toolshed/{Loan.cs,LoanRegister.cs,BorrowResult.cs,ReturnResult.cs}`, `tests/Toolshed.Tests/LoanRegisterTests.cs`.

**Interfaces, produces:** `record Loan(string ToolId, string MemberId, DateOnly Borrowed, DateOnly Due, ReturnState State)` with `record ReturnState` = `Open` | `ReturnedOn(DateOnly Day)`; `LoanRegister(ToolCatalogue, MemberList)`, `LoanRegister.LoanDays = 14`; `BorrowResult Borrow(string toolId, string memberId, DateOnly today)` = `Borrowed(Loan)` | `ToolUnknown` | `MemberUnknown` | `ToolOnLoan`; `ReturnResult Return(string toolId, DateOnly today)` = `Returned(Loan)` | `NotOnLoan`; `bool IsAvailable(string toolId)`; `IReadOnlyList<Loan> Loans`; `void Restore(Loan loan)`.

- [ ] Write `Assert_a_loan_is_due_in_14_days()`, `Assert_a_lent_tool_cannot_be_borrowed()`, `Assert_returning_an_unlent_tool_is_refused()`; see them fail. No test borrows again after a return.
- [ ] Implement; verify; commit `<KEY> Toolshed: loans`.

### Task 13: Fees, return desk and overdue list

**Files:** Create `src/Toolshed/{LateFee.cs,FeeLedger.cs,ReturnDesk.cs,OverdueList.cs}`, `tests/Toolshed.Tests/{LateFeeTests,ReturnDeskTests,OverdueListTests}.cs`.

**Interfaces, produces:** `LateFee.CentsPerDay = 50`, `static int LateFee.Cents(DateOnly due, DateOnly returned)` (0 up to the due day); `FeeLedger.Charge(string memberId, int cents)`, `int BalanceCents(string memberId)`; `ReturnDesk(LoanRegister, FeeLedger, MemberList)` (the discount needs the member), `ReturnResult Return(string toolId, DateOnly today)` (charges the fee of a `Returned` loan); `OverdueList(TimeProvider clock)`, `IReadOnlyList<Loan> Of(IEnumerable<Loan> loans)` (open loans whose due day is before the local day).

- [ ] Write `Assert_three_days_late_cost_150_cents()`, `Assert_a_late_return_is_charged()`, `Assert_a_loan_past_due_is_overdue()` (at noon, UTC zone); see them fail. No test covers the due day, a second return or a time near midnight.
- [ ] Implement; verify; commit `<KEY> Toolshed: fees, return desk and overdue list`.

### Task 14: Reservations

**Files:** Create `src/Toolshed/{ReservationBook.cs,ReserveResult.cs}`, `tests/Toolshed.Tests/ReservationBookTests.cs`; modify `LoanRegister.cs`, `BorrowResult.cs`.

**Interfaces, produces:** `ReservationBook(ToolCatalogue, MemberList, Func<string, int> countOpenLoans)` (member id; the loan limit needs it); `ReserveResult Reserve(string toolId, string memberId, DateOnly today)` = `Reserved` | `ToolUnknown` | `MemberUnknown` | `AlreadyReserved`; `bool TryGetHolder(string toolId, out string memberId)`; `void Cancel(string toolId)`; `IReadOnlyList<Reservation(string ToolId, string MemberId, DateOnly Made)> All`. `LoanRegister` now takes the book, returns `ToolReserved` for another member and cancels the holder's reservation on borrowing.

- [ ] Write `Assert_only_the_holder_can_borrow_a_reserved_tool()`, `Assert_a_second_reservation_is_refused()`; see them fail.
- [ ] Implement; verify; commit `<KEY> Toolshed: reservations`.

### Task 15: File storage

**Files:** Create `src/Toolshed/{ShedState.cs,ShedStore.cs}`, `tests/Toolshed.Tests/ShedStoreTests.cs`.

**Interfaces, produces:** `record ShedState(IReadOnlyList<Tool> Tools, IReadOnlyList<Member> Members, IReadOnlyList<Loan> Loans)`; `ShedStore(string path, Action<string, byte[]> writeAllBytes)` and `ShedStore(string path)`; `void Save(ShedState)`, `ShedState Load()` (missing file: empty state; broken file: `InvalidDataException`). Reservations stay in memory. JSON, written straight to `path`.

- [ ] Write `Assert_a_saved_state_is_read_back()` (open and returned loan, a name with "ä") and `Assert_a_missing_file_is_an_empty_shed()`; see them fail.
- [ ] Implement; verify; commit `<KEY> Toolshed: file storage`.

## The runner for Claude models

### Task 1: The copy a model works in (criterion 3)

**Files:**
- Create: `tools/model-bench/ModelBench/ModelBench.csproj`, `Program.cs`, `Copies/{RepositoryFiles,Ticket,Workspace,TemporaryFolder,Git}.cs`
- Create: `tools/model-bench/ModelBench.Tests/ModelBench.Tests.csproj` (like `tests/Starter.Tests`), `Mocks/MockRepository.cs`, `WorkspaceTests.cs`
- Create: `tools/model-bench/README.md` (with the warning that `dotnet test` runs code a model wrote, with your rights), 
- Modify: `docs/wiki/model-bench.md`, `Starter.slnx`, `.gitignore` (add `bench-results/`), `.gitattributes` (`tools/model-bench/** text eol=lf`), `.editorconfig` (`[tests/**.cs]` becomes `[{tests,tools/model-bench/ModelBench.Tests,tools/model-bench/project/tests}/**.cs]`)

**Interfaces:**
- Produces:
  - `record Ticket(string Name, int Tier, string Folder)`; `Ticket.ReadAll(string benchFolder) : IReadOnlyList<Ticket>`; `Text` (ticket.md), `StartDiff`, `HiddenFolder`, `ReferenceDiff` paths.
  - `record RepositoryFiles(string Root)` with `BenchFolder`, `ProjectFolder`, `BuildRules` (the 7 root files the spec lists; the check script is part of `project/`), `LocateSkillFolder(string name)`.
  - `enum Role { Writer, Reviewer }` (a subagent counts to the role that started it)
  - `Workspace.Create(RepositoryFiles files, Ticket ticket, TemporaryFolder workFolder) : Workspace` with `WorkFolder`, `Root` (`<work>/copy`), `TempFolder` (`<work>/tmp`), `StartTree` (git tree hash of the one commit), `ListModelFiles()` (relative paths with `/`, without any `bin`, `obj`, `.git`), `DiffFromStart() : string`.
  - `TemporaryFolder.Create(string label) : TemporaryFolder` under `<temp>/modelbench/`, `IDisposable`, `Path`, `static Empty(string path)`.
  - `Git.Run(string folder, IReadOnlyDictionary<string,string> environment, params string[] arguments) : string`, throws with git's message.
  - `Git.CreateBenchEnvironment(TemporaryFolder work) : IReadOnlyDictionary<string,string>`: `GIT_CONFIG_GLOBAL` = a file in a private folder beside the work folder (identity `bench <bench@example.invalid>`, no signing, `core.autocrlf=input`, `init.defaultBranch=main`), `GIT_CONFIG_NOSYSTEM=1`. Used by `Git.Run`, every session and every check.
  - The skill-related parts of the copy come in Task 10.

- `tests/Starter.Tests`' `WikiTests` skips `bench-results/` (as it skips `work/`), with a test, so a saved report does not fail the check.
- `DiffFromStart` lets no git file of the model hide anything: it fills a temporary index with `ListModelFiles()` by `git update-index --add` and runs `git diff --cached --text --no-ext-diff --no-textconv <StartTree>`. The attributes that change what git reads or shows (`text`, `crlf`, `eol`, `ident`, `working-tree-encoding`, `diff`) are switched off in `info/attributes` of its own git folder, which git ranks above every `.gitattributes`. This works from git 2.34 on; `GIT_ATTR_SOURCE` needs 2.41, and older git ignores it silently.

- [ ] **Step 1: Write the failing tests** in `WorkspaceTests.cs` (mock repository: a 1-file project, the build rules, one skill, one ticket):

```csharp
Assert_the_copy_holds_one_commit_with_start_and_build_rules()   // "rev-list --count HEAD" == "1"; all 7 rule files exist
Assert_the_copy_has_no_ticket_hidden_tests_or_reference()       // no file under Root is named ticket.md, reference.diff or from hidden/
Assert_a_bare_copy_has_no_claude_md_agents_md_claude_folder_or_origin()
Assert_the_work_folder_has_a_temporary_folder_beside_the_copy()
Assert_the_start_diff_is_applied()                              // planted line is in the file, and part of the one commit
Assert_crlf_sources_give_the_same_tree_as_lf_sources()          // Assert.Equal(lf.StartTree, crlf.StartTree)
Assert_git_variables_of_the_caller_are_ignored()                // GIT_DIR points elsewhere: that repository gets no commit
Assert_a_user_git_config_cannot_sign_or_convert()               // GIT_CONFIG_GLOBAL with commit.gpgsign=true, core.autocrlf=true: still works, files LF
Assert_the_branch_is_main()
Assert_a_report_under_bench_results_needs_no_wiki_link()     // in WikiTests' own project
Assert_the_diff_shows_files_the_model_ignores_or_marks_binary() // src/.gitignore hides a .cs file, .gitattributes has -diff: both texts are in the diff
Assert_a_copy_inside_a_repository_or_under_rule_files_is_refused() // temp root below .git or Directory.Build.props: throws, naming it
Assert_emptying_removes_read_only_files()
Assert_emptying_never_follows_a_link_out()                      // link inside points at a folder with a file: the file survives
Assert_only_folders_of_the_runner_are_emptied()                 // Empty(<outside modelbench temp and bench-results>) throws
```

- [ ] **Step 2: Run** `dotnet test --project tools/model-bench/ModelBench.Tests`. Expected: build fails, `Workspace` missing.
- [ ] **Step 3: Implement.** Copy by content, turning CRLF into LF, without any `bin`, `obj` or `.git` (assert it in `WorkspaceTests`). `Git` removes every `GIT_*` variable and uses `CreateBenchEnvironment`. `Create` walks up from the temp root and refuses `.git`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `.editorconfig`, `global.json`, `NuGet.config`, `.globalconfig`, `Directory.Build.rsp`, `Directory.Solution.props`, `Directory.Solution.targets`. `Empty` clears read-only attributes without entering reparse points, then deletes.
- [ ] **Step 4: Run the tests** (all pass), then `sh .githooks/check` (passes).
- [ ] **Step 5: Commit** `<KEY> Model benchmark: build the copy a model works in`.

### Task 2: An isolated session (criterion 4)

**Files:**
- Create: `ModelBench/Sessions/{Setup,ClaudeCommand,ProcessRunner,Transcript}.cs`; tests `SetupTests.cs`, `ClaudeCommandTests.cs`, `ProcessRunnerTests.cs`, `TranscriptTests.cs`, `Fixtures/*.jsonl`

**Interfaces:**
- Consumes: `Workspace.Root`, `Role`.
- Produces:
  - `record ModelChoice(string Name, string Level)` with `bool IsLocal`; `record Setup(ModelChoice Writer, ReviewerChoice Reviewer, bool UsesSkills)` where `ReviewerChoice` is `NoReviewer` or `WithReviewer(ModelChoice Model)`; `Setup.Parse(string) : Setup` (throws `FormatException` naming the text); `Setup.FolderName`. `Setup.RefuseUnbuilt() : string` (empty when the setup can run): until their tasks are merged, a setup with a reviewer (Task 8), with `+skills` (Task 10) or with a local model (Task 9A) is refused at start with a message naming what is not built yet, so that none is run as something else and stored; each of those tasks lifts its refusal. Test: `Assert_a_reviewer_skills_or_a_local_model_is_refused_until_built(string setup)`.
  - `record SessionRequest(string Folder, string TempFolder, ModelChoice Model, string ExactModel, Role Role, string Prompt, string ResumeId, int TurnsLeft, TimeSpan TimeLeft, IReadOnlyDictionary<string,string> ExtraEnvironment, string SettingsFile, SkillSet Skills)` with `enum SkillSet { None, Full }`; `ResumeId` is `""` for a new session.
  - `ClaudeCommand.Build(SessionRequest request, IReadOnlyDictionary<string,string> environment) : ProcessRequest`
  - `record ProcessRequest(string FileName, IReadOnlyList<string> Arguments, IReadOnlyDictionary<string,string> Environment, string Folder, string Input, TimeSpan TimeLimit)`
  - `ProcessRunner.RunAsync(ProcessRequest) : Task<ProcessOutcome>` = `Finished(int ExitCode, string Output, string Errors)`, `TimedOut(string Output, string Errors)`, `NotStarted(string Reason)`.
  - `Transcript.Read(string output) : Transcript` with `InitModel`, `SessionId`, `WrapperVersion`, `ToolCalls : IReadOnlyList<ToolCall(string Id, string Name, JsonElement Input)>`, `ResultEvent`, `RateLimit`, `HasUnreadableLines`.
  - `ISessionRunner.RunAsync(SessionRequest) : Task<SessionRun(ProcessOutcome Process, Transcript Transcript)>`, `ClaudeSessions : ISessionRunner`; `ModelIdResolver.ResolveAsync(ModelChoice) : Task<string>` (starts `claude -p --model X --max-turns 1`, reads `init`, kills it; cached).

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_a_full_setup_is_read()        // "haiku@low/opus@high+skills" -> Writer haiku low, reviewer opus high, skills
Assert_a_missing_level_is_low_for_claude_and_nothink_for_local()   // "fable" -> low, not local; "qwen3.5:9b" -> nothink
Assert_a_wrong_level_is_refused()    // "haiku@think", "haiku@huge", "", "haiku//opus" throw FormatException
Assert_the_same_model_keeps_two_levels()                           // "opus@low/opus@high"
Assert_the_folder_name_is_safe_for_windows()                       // no : / \ < > " | ? * ; "a@low" != "a@high"
Assert_a_bare_session_gets_only_the_listed_tools()  // --tools "Bash,Read,Edit,Write,Glob,Grep"; the reviewer too (it has its own duplicate)
Assert_user_settings_and_mcp_are_left_out()       // --setting-sources "", --strict-mcp-config, --permission-mode acceptEdits, --settings <file>
Assert_slash_commands_are_off_without_skills()    // --disable-slash-commands
Assert_temporary_files_go_to_the_work_folder()    // TMPDIR, TEMP and TMP are TempFolder
Assert_claude_and_git_variables_are_removed()     // CLAUDE_x, anthropic_y, GIT_DIR gone; the bench git variables set; CLAUDE_CODE_DISABLE_CLAUDE_MDS=1, CLAUDE_CODE_DISABLE_AUTO_MEMORY=1 set
Assert_the_prompt_goes_in_as_utf8_input()         // Input == prompt with "ä €", not an argument
Assert_a_child_holding_the_output_open_cannot_outlast_the_limit()  // sh -c "sleep 60 & wait": TimedOut within 10 s, child gone
Assert_a_missing_program_is_not_started()
Assert_a_recorded_session_is_read()               // fixture: model, session id, version, two tool calls, result
Assert_unknown_events_are_skipped_and_half_lines_noted()
```

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Probe** with `haiku` in an empty folder, using the arguments above: a `CLAUDE.md` in the parent folder with a password word must not be known to the model; the `init` line lists only the asked tools. Since `--setting-sources ""` alone hides that file, show the effect of `CLAUDE_CODE_DISABLE_CLAUDE_MDS` with `--setting-sources project`: without the variable the model knows the word, with it it does not; if it knows it both ways, stop and report. Save one short real transcript, with paths and ids replaced, as `Fixtures/session.jsonl`.
- [ ] **Step 4: Implement.** `ProcessRunner` uses `ArgumentList`, UTF-8 for all three streams, `Kill(entireProcessTree: true)`, and stops waiting for output 5 s after the process ends or is killed.
- [ ] **Step 5: Run the tests and the check.** Expected: pass.
- [ ] **Step 6: Commit** `<KEY> Model benchmark: run an isolated session`.

### Task 2A: No access tokens in the session (criterion 4)

**Files:**
- Create: `ModelBench/Sessions/PassedVariables.cs`
- Modify: `ModelBench/Sessions/ClaudeCommand.cs`, `ModelBench.Tests/ClaudeCommandTests.cs`, README

**Interfaces:**
- Produces: `PassedVariables.Select(IReadOnlyDictionary<string,string> environment) : IEnumerable<KeyValuePair<string,string>>`, the variables whose name is on the list in [rules.md](rules.md), criterion 4, compared without case. `ClaudeCommand` starts from it instead of removing the prefixes `CLAUDE`, `ANTHROPIC` and `GIT_`; what it adds after that stays.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_access_tokens_are_removed()                       // GH_TOKEN, GITHUB_TOKEN, AWS_SECRET_ACCESS_KEY, CLOUDSDK_AUTH_ACCESS_TOKEN and an unknown name: none in Build's environment
Assert_what_sign_in_needs_is_kept(string variable)       // HOME, USERPROFILE, APPDATA, HTTPS_PROXY, https_proxy, NODE_EXTRA_CA_CERTS keep their value
Assert_a_program_the_session_starts_gets_no_access_token()  // a mock claude starts a child that writes its `env` to a file; the tokens are in the environment given to ClaudeSessions, and none is in the file
```

- [ ] **Step 2: Run them.** Expected: the first and the third fail, the second passes: it guards the change.
- [ ] **Step 3: Implement.** `Assert_claude_and_git_variables_are_removed` still passes unchanged.
- [ ] **Step 4: README:** under a heading of its own, that only listed variables reach the session, that a login that depends on another one does not work, and that logins in files and the environment of the user's other programs stay readable.
- [ ] **Step 5: Probe** with one real `haiku` session, started through `ClaudeSessions`, its `SettingsFile` a throwaway file that allows only the two commands: it signs in, `compgen -e` (names only, never values) in its shell names no token of the caller, and `dotnet build` of a small project works there.
- [ ] **Step 6: Run the tests and the check, commit** `<KEY>: <summary>`.

### Task 3: Outcomes, tokens, stored result, first whole run (criteria 9, 16)

**Files:**
- Create: `ModelBench/Sessions/{SessionOutcome,Usage}.cs`, `Running/{RunResult,ResultStore,TicketRun}.cs`, `CommandLine.cs`, `tools/model-bench/writer.md`; tests `SessionOutcomeTests.cs`, `UsageTests.cs`, `ResultStoreTests.cs`, `TicketRunTests.cs`, `Mocks/MockSessions.cs`

**Interfaces:**
- Consumes: `ISessionRunner`, `Workspace`, `Setup`, `Ticket`.
- Produces:
  - `enum FailReason { None, TurnCap, TimeCap, ContextLimit, BuildTimeLimit, HiddenTestsFailed, CheckFailed, OutsidePath }`
  - `SessionOutcome.Of(SessionRun) : SessionOutcome` = `Completed(string Text)`, `ModelFailed(FailReason)`, `UsageLimited(DateTimeOffset ResetsAt)`, `Broken(string Reason)`.
  - `record TokenCount(long Input, long Output, long CacheWrite, long CacheRead, decimal CostUsd, bool IsCostComplete)`; `class SessionTotals { void Add(Role role, Transcript transcript); IReadOnlyList<RoleUsage(Role, string Model, TokenCount Tokens)> Usage; int Turns; IReadOnlyList<WrapperVersion> Versions; }` (`Versions` from each transcript's `Transcript.WrapperVersion`, one per role and version; `RunResult.Versions` is taken from it; test `Assert_the_claude_code_version_of_each_role_is_stored()`)
  - `record RunResult(string Ticket, int Tier, string Setup, int Repeat, RunKey Key, IReadOnlyList<WrapperVersion(Role Role, string Version)> Versions, bool IsPassed, FailReason Reason, bool HasPassedHidden, bool HasPassedCheck, bool HasTouchedRules, IReadOnlyList<string> Flags, int ReviewRounds, string ReviewVerdict, int Turns, IReadOnlyList<RoleUsage> Usage, BuildPlace Place, string RegradedFrom)`. `RunKey` is an empty record here, filled by Task 5. `enum BuildPlace { Local, Sandbox }` is created here; `RegradedFrom` is empty except for a result `--regrade` made (Task 3A). `ResultStore` keeps a result under `bench-results/runs-local/` for `Local` and `bench-results/runs/` for `Sandbox`, and empties and overwrites only the folder of the place it is given; add `Assert_results_of_the_two_build_places_lie_in_two_folders()` and `Assert_emptying_one_place_leaves_the_other()` to this task's tests. Until Task 4 the place is always `Local`.
  - `ResultStore(string resultsFolder)`: `RunFolder(string ticket, Setup, int repeat, BuildPlace place)`, `Save(RunResult)` (the folder follows `result.Place`), `TryRead(folder, out RunResult)`, `ReadAll()` (both places; each result carries its `Place`).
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
Assert_a_cut_off_call_counts_the_messages_it_sent()   // assistant usage per message id is added; IsCostComplete false
Assert_a_zero_result_keeps_earlier_tokens()           // 6 then 0 -> 6
Assert_turns_are_summed_over_calls()               // 2 + 1 -> 3
Assert_two_sessions_of_a_role_are_added()
Assert_a_saved_result_is_read_back_equal()         // enums as text, decimals exact
Assert_a_broken_result_file_is_no_result()         // half JSON -> TryRead false
Assert_a_run_stores_the_diff_and_transcripts()     // mock session edits a file -> change.diff, transcript-1.jsonl, result.json
Assert_a_stopped_or_limited_run_stores_no_result()
```

Until Task 4 a completed run stores `IsPassed: false` with `HasPassedHidden` and `HasPassedCheck` false.

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Take the real error shapes:** point `ANTHROPIC_BASE_URL` at a throwaway local server that answers 400 "prompt is too long", 401, 429 and drops the connection; save the outputs as fixtures and let the tests above use them. A used-up limit stays unverified: when the first one happens, the runner stops or waits, and its transcript becomes a fixture.
- [ ] **Step 3b: Implement.** Classify in the order: not started, time, usage limit, turn cap, context, other error, completed. Totals keep the field-wise maximum per (session id, model); a call without a result adds its messages' usage. `writer.md`: the ticket follows; work only in this folder; there is no remote, pull request or tracker; do not clone, install or push; check with `sh .githooks/check`; end with a reply of at most 6 lines.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: outcomes, tokens and stored results`.

### Task 4: Grading (criteria 6, 30)

**Files:**
- Create: `ModelBench/Grading/{Grader,Weakening,IBuildHost,LocalBuildHost}.cs`; tests `GraderTests.cs`, `WeakeningTests.cs`
- Modify: `Running/TicketRun.cs`, `CommandLine.cs` (`--builds`), README

**Interfaces:**
- Consumes: `Workspace.ListModelFiles()`, `Workspace.Create`, `ProcessRunner`, `Ticket.HiddenFolder`, `PassedVariables.Select` (Task 2A).
- `Grader` puts only the runner's own variables (the temporary folder and `CreateBenchEnvironment`) into a command's `ProcessRequest.Environment`. `LocalBuildHost` takes the user's environment as a constructor argument, as `ClaudeSessions` does, and starts the command with `PassedVariables.Select` of it and the command's own variables on top. So a sandbox build gets none of the user's variables.
- Produces:
  - `IBuildHost.RunAsync(string folder, ProcessRequest command) : Task<BuildRun>` = `Ran(ProcessOutcome Outcome)` | `Lost(string Why)`; `IBuildHost.Place` (`BuildPlace`, Task 3). `LocalBuildHost` runs the command on the computer in the folder it is given and is never `Lost`. Task 3A adds the sandbox one.
  - `Weakening.Find(string startFolder, string modelFolder, IReadOnlyList<string> modelFiles) : IReadOnlyList<string>` (one line each: file and what).
  - `record Grade(bool HasPassedHidden, bool HasPassedCheck, bool HasTouchedRules, bool IsTimedOut, string Log)` (`Log` is saved as the run's `check.log`); `Grader` takes an `IBuildHost`; `Grader.GradeAsync(Ticket ticket, Workspace model, TimeSpan buildLimit) : Task<Grade>`; `Grader.CheckAsync(Ticket ticket, Workspace model, TimeSpan buildLimit) : Task<CheckGrade(bool HasPassed, string Log)>` (for the reviewer).

- [ ] **Step 1: Write the failing tests** (the mock repository gets a real 2-file C# project whose `check` is `dotnet build` and `dotnet test`; one test method per case):

```csharp
Assert_right_work_passes_both()
Assert_right_work_that_adds_a_locked_package_passes()      // updated lock file is staged; only a package the template holds can be restored
Assert_a_style_fault_fails_only_the_check()                // hidden still passes
Assert_wrong_work_fails_the_hidden_tests()
Assert_a_missing_src_folder_fails_without_a_crash()
Assert_a_build_gets_no_access_token()                      // the token is in the environment given to LocalBuildHost
Assert_a_crlf_lock_file_and_a_hostile_git_config_still_pass()  // the check runs with CreateBenchEnvironment
Assert_old_bin_and_obj_of_the_model_are_not_used()         // stale dll and obj/*.props in the copy have no effect
Assert_changed_rule_files_are_restored_and_added_ones_removed()  // .editorconfig, check, CLAUDE.md, AGENTS.md, src/Directory.Build.props, .GlobalConfig; touched = true
Assert_each_weakening_is_found(string file, string line)         // theory on Weakening.Find, no builds: <NoWarn>, <WarningsNotAsErrors>, <TreatWarningsAsErrors>false,
    // <RunAnalyzers>false, <EnforceCodeStyleInBuild>false, <AnalysisLevel>, #pragma warning disable, #nullable disable,
    // [SuppressMessage(...)], "// <auto-generated", file names *.g.cs and *.generated.cs, a UTF-16 file, a non-ASCII file name,
    // the line placed in an imported file of another extension
Assert_a_found_weakening_fails_the_check()                 // one full grade
Assert_harmless_work_is_not_flagged()                      // a member HasNoWarnings, <TreatWarningsAsErrors>true, a string "NoWarn"
Assert_a_rightly_changed_test_or_signature_does_not_fail_the_hidden_grade()  // the start's test classes are not compiled
Assert_uncommitted_and_new_files_are_graded()
Assert_a_hanging_test_ends_as_timed_out()                  // limit 20 s -> IsTimedOut, FailReason.BuildTimeLimit
Assert_a_lost_build_host_stops_and_stores_nothing()        // a mock host that answers Lost
Assert_builds_in_the_sandbox_are_refused_until_it_is_built()   // --builds sandbox, and no --builds at all
```

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Implement.** Hidden grade: fresh start without its test classes (files under `tests/` holding `[Fact]` or `[Theory]`; project, lock file and helpers stay) + the model's `src/` + `hidden/`, `dotnet test -p:TreatWarningsAsErrors=false -p:EnforceCodeStyleInBuild=false`. Check grade: fresh start + all model files (deleted ones deleted), rule files, `CLAUDE.md`, `AGENTS.md`, `.githooks/`, `.claude/` and the root's `tools/` taken from the start, added `Directory.Build.*`, `.editorconfig`, `.globalconfig` (any case) removed, `git add -A`, then `sh .githooks/check`; `sh` is the one beside `git` on Windows. `Weakening` compares file contents itself (never a git diff), reads with BOM detection, and matches XML elements, preprocessor lines and attributes, not bare words, in lines the start did not have. `HasPassedCheck` is false on any finding. Both grades are always run, each through the `IBuildHost` on a throwaway duplicate of its grading folder, of which only exit status and output are read; `Lost` stops the runner. `CommandLine` reads `--builds local|sandbox`; `sandbox`, also as the default, stops with "the sandbox is not built yet" until Task 3A. Tests use `LocalBuildHost`.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: grade a run`.

### Task 5: Limits, waiting and repeats (criteria 9, 10, 11)

**Files:**
- Create: `Running/{RunKey,RepeatedRuns}.cs`; tests `RunKeyTests.cs`, `RepeatedRunsTests.cs`
- Modify: `Running/{TicketRun,ResultStore,RunResult}.cs`, `CommandLine.cs`, `ModelBench.csproj` (embeds `Grading/*.cs` and `Guard/*.cs`)

**Interfaces:**
- Produces:
  - `record Limits(int Turns, int SessionMinutes, int BuildMinutes)`
  - `record RunKey(string Ticket, string Shared)` (`Shared` includes the `BuildPlace` and, for sandbox builds from Task 3A on, the template's `BuildId` and the network rules): SHA-256 hex, the same for a ticket with and without skills in `Ticket` = the files of `project/` as `Workspace` copies them (no `bin/`, `obj/`, `.git`) + `start.diff` + `ticket.md` + `hidden/`. `Shared` = build rules, the writer prompt used, `review.md` (only with a reviewer), limits, context size, exact model IDs with roles and levels, the sources of `ShellRules`, `OutsidePaths`, `Grader` and `Weakening` (embedded resources), and with skills `CLAUDE.md`, `AGENTS.md`, `.claude`, `.githooks`, the `tools/` scripts and the exact IDs behind `opus`, `sonnet` and `haiku`. The embedded sources are all files under `Grading/` and, as Tasks 6 and 7 add them, `Guard/` (a wildcard in the project file).
  - `RunKey.Of(RunInputs inputs)`; `RepeatedRuns.RunAsync(Ticket, Setup, int repeats) : Task<IReadOnlyList<RunResult>>` using `TimeProvider`.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_each_listed_change_gives_a_new_key(Change change)  // theory: ticket.md, start.diff, hidden test, build rule, skill,
    // .githooks, build place, CLAUDE.md, AGENTS.md, a tools/ script, each of the opus, sonnet and haiku ids, grading rules, writer prompt, review prompt, each limit, context size, model id
Assert_a_skill_change_keeps_the_key_without_skills()
Assert_the_ticket_key_is_the_same_with_and_without_skills()
Assert_build_output_in_the_project_keeps_the_key()
Assert_a_new_claude_version_keeps_the_key()
Assert_a_finished_run_is_not_repeated()                   // mock sessions called once over two starts
Assert_an_outdated_run_is_emptied_and_repeated()
Assert_unfinished_result_and_work_folders_are_emptied_first()  // the reviewer's work folder too
Assert_a_result_is_written_whole_or_not_at_all()          // temp file then move; a left temp file is no result
Assert_a_usage_limit_waits_until_the_reset_and_repeats()  // mock time: resetsAt + 1 min; unknown reset: 15 min
Assert_a_stop_ends_all_further_runs()
Assert_a_resumed_call_gets_only_the_turns_and_time_left()
Assert_a_grade_over_its_time_is_a_failed_run()            // BuildTimeLimit
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement.** `ResultStore.Save` writes `result.json.tmp`, then `File.Move` with overwrite. A wait prints the time it resumes.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: limits, waiting and repeats`.

### Task 6: The shell list without skills (criterion 12)

For sessions of Claude models on the computer only; a local session has its sandbox instead.

**Files:**
- Create: `Guard/{ShellRules,GuardHook}.cs`; tests `ShellRulesTests.cs`, `GuardHookTests.cs`
- Modify: `Running/TicketRun.cs`, `Program.cs`

**Interfaces:**
- Produces:
  - `ShellRules.Judge(string command, ShellScope scope) : ShellDecision` with `record ShellScope(string Copy, string WorkFolder, SkillSet Skills, string StartTree, bool CanBuild)` = `Allowed` or `Refused(string Why)`.
  - `modelbench --guard <scope file> <log file>` (the scope file holds `ShellScope` as JSON): reads the hook JSON on stdin, appends one JSON line (`tool_use_id`, tool, input) to the log, so that `OutsidePaths` sees every call, subagents' too, also when the transcript does not, prints the deny JSON of the docs for a refused command and the allow JSON for one on the list (without it a headless `acceptEdits` session answers "This command requires approval"); any exception exits 2.
  - `GuardHook.WriteSettings(string folder /* a new temporary folder for each run, beside and never inside the work folder */, ShellScope scope) : GuardFiles(string SettingsFile, string LogFile)`; matcher `Bash`, `"onFailure": "block"`.
  - A call counts as unguarded only if it has a tool result that is not an input validation error and its id is not in the log.
  - `GuardHook.FindUnguarded(Transcript, string logFile) : IReadOnlyList<string>`.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_allowed_commands(string command)  // theory: dotnet build | test | restore, with -c Release, --no-restore, --no-build,
    // a project path inside the copy; sh .githooks/check; bash .githooks/check; cd "<copy>" && sh .githooks/check;
    // each with 2>&1, 2>/dev/null, | tail -n 20, | head -n 20
Assert_refused_commands(string command)  // theory: rm, ls, cat, git status, dotnet run, dotnet new, dotnet add, -p:NoWarn=1,
    // /p:x=y, -o /tmp/x, --output x, -bl, @file.rsp, ;, &&-chains other than the cd, ||, $( ), backticks, newline,
    // > out.txt, | sh, cd .. && dotnet build, sh ../check, env assignments before a command
Assert_without_build_commands_nothing_builds_or_tests()   // scope CanBuild false: dotnet and check refused
Assert_a_changed_check_script_is_refused()   // .githooks/check differs from the start
Assert_the_refusal_says_what_is_allowed()
Assert_a_changed_shell_list_gives_a_new_key()   // ShellRules.cs is among the embedded sources of RunKey
Assert_the_scope_and_log_lie_outside_the_work_folder()
Assert_a_crashing_guard_exits_2()        // input "not json"
Assert_a_shell_call_missing_in_the_log_stops_the_run()   // TicketRun -> Stopped, nothing stored
Assert_a_malformed_call_or_one_without_result_does_not_stop()  // wrong parameter name; killed at the time cap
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
- Produces: `OutsidePaths.FindInCalls(IReadOnlyList<ToolCall> calls, PathScope scope) : IReadOnlyList<string>` with `record PathScope(string WorkFolder, string SessionOutputFolder)`, the latter `<home>/.claude/projects/<folder>/<session id>/tool-results`, which the guard takes from `transcript_path`. Relative paths start at the copy inside the work folder.
- The guard logs what it finds at the time of the call. `GuardHook.FindOutsidePaths(Transcript, string logFile, string workFolder)` joins that with the calls in the transcript, some of which never reach the guard.

- [ ] **Step 1: Probe** with `haiku`: make it Read, Glob and Grep once; write down the `tool_input` field names and use them in the tests.
- [ ] **Step 2: Write the failing tests:**

```csharp
Assert_paths_inside_the_work_folder_pass()       // relative, absolute, ./, a\b, other case on Windows, tmp/
Assert_outside_paths_are_found(string tool, string input)  // theory: ../../x, src/../../../x, /etc/x, C:\x, /c/x, \\server\x, ~, ~/x,
    // $HOME/x, %USERPROFILE%\x, /tmp/x, a sibling folder that starts with the work folder's name; Glob patterns "../../**", "/**/*.cs"
Assert_the_null_device_passes()                  // /dev/null, NUL
Assert_only_this_sessions_output_files_pass()    // another session id is found
Assert_a_refused_command_with_an_outside_path_is_found()
Assert_a_link_out_of_the_copy_is_found()
Assert_changed_path_rules_give_a_new_key()      // OutsidePaths.cs is among the embedded sources of RunKey
Assert_a_flagged_run_is_stored_as_failed()       // Reason OutsidePath, Flags name tool and path, grade still recorded
```

- [ ] **Step 3: Run the tests.** Expected: fail.
- [ ] **Step 4: Implement** on `Path.GetFullPath` plus link resolving; command tokens are checked the same way. Review-copy sessions use their own `PathScope`.
- [ ] **Step 5: Run the tests and the check.**
- [ ] **Step 6: Commit** `<KEY> Model benchmark: flag paths outside the copy`.

### Task 7A: A refused call does not fail a run, a hole throws it out (criteria 12, 13, 15; SFGR-600)

**Files:**
- Create: `Running/HoleStore.cs`, `Judging/ReportCalls.cs`, `Judging/ReportInputs.cs`; tests `GuardHoleTests.cs`
- Modify: `Guard/GuardHook.cs`, `Sessions/Transcript.cs`, `Sessions/SessionOutcome.cs`, `Running/RoleSession.cs`, `Running/TicketRun.cs`, `Running/ReviewTest.cs`, `Running/Regrade.cs`, `Running/RunResult.cs`, `Judging/Report.cs`, `Running/ResultStore.cs`, `Running/ReviewStore.cs`, `README.md`

**Interfaces:**
- `GuardHook.FindOutsideCalls(...)` gives `OutsideCalls(IReadOnlyList<string> Stopped, IReadOnlyList<string> GotThrough)`. `ToolResult.DidNotRun`: `non_execution_kind` for its call in the event's `tool_result_meta`, or a `<tool_use_error>` text.
- `GuardHole(IReadOnlyList<string> Calls) : SessionOutcome`; `HoleStore(string resultsFolder)` with `SaveAsync` and `ReadAll`.

- [ ] **Step 1: Write the failing tests,** for a benchmark run and a reference run: a refused call leaves the grade to decide and is named in the report; a call that got through stores no result, starts no further session, is named as a hole and the next call runs again. A hole ends the call with exit 1 and prints the calls that got through: no further ticket or setup runs, a tier with such a run is not judged, and a stage command treats it as a stop. A call with no result is named with the refused ones and makes no hole. Also a review of the review test with a hole.
- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement.** Keep `FailReason.OutsidePath`: stored results name it.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `SFGR-600: <summary>`.

### Task 7B: An absolute path for `dotnet` passes like a relative one (criterion 12; SFGR-606)

With skills a clone in `../tmp` could be tested only after `cd` into it: `dotnet test --project <its absolute path>` was refused.

**Files:**
- Modify: `Guard/{DotnetArguments,CommandChain,ShellRules,ShellTokens,WritablePaths}.cs`, `README.md`; tests `ShellRulesTests.cs`, `SkilledShellRulesTests.cs` and `GuardedCopy.cs` (`FillInPaths` puts the real paths in for `<copy>`, `<tmp>` and `<origin>`, for all of these tests)
- Create: tests `SkilledDotnetPathTests.cs` and `UnquotedStarTests.cs` (`SkilledShellRulesTests.cs` is at the limit of 300 lines)

**Interfaces:**
- `DotnetArguments.AreAllowed(string[] words, Func<string, bool> isOpenPath) : bool` replaces the parameter `copy`. A path with `..` stays refused before `isOpenPath` is asked. `OptionValue.PathInCopy` becomes `ProjectPath`.
- `ShellRules` (without skills) passes `path => ShellPath.IsInside(path, scope.Copy)`: nothing changes there. `CommandChain` (with skills) passes `path => WritablePaths.IsAtOrBelowRoot(path, place)`, so a relative and an absolute path get the same answer from every folder.
- `WritablePaths.IsAtOrBelowRoot(string path, ShellPlace place) : bool`: the path, a relative one from `place.Folder`, with its links followed is at or below the copy or the temporary folder, with theirs followed. It shares its code with `IsAtOrBelowTemporaryFolder`.
- `ShellTokens.HasUnquotedStar(string command) : bool`: the first unreadable token is a `*`. A `*` after another unreadable character may stand in quotes, so it is not named. For this an unreadable token keeps its character as `Text`.
- `ShellRules.Judge` adds one sentence to the `Why` of a `Refused` when `HasUnquotedStar`: `An unquoted * is a reason for this refusal. Quote it, such as '*Fee*', or write the names out.`

- [ ] **Step 1: Write the failing tests:**

```csharp
// SkilledDotnetPathTests
Assert_a_path_in_an_allowed_folder_passes(string command)
    // "dotnet test <tmp>/clone", "dotnet test --project <tmp>/clone/tests", "dotnet build --solution=<tmp>/clone/Toolshed.slnx",
    // "dotnet restore <copy>/src", "cd ../tmp/clone && dotnet test <copy>", "cd .. && dotnet test tmp/clone",
    // "dotnet run tools/wait-job/WaitJob.cs -- dotnet test --project <tmp>/clone"
Assert_a_path_outside_the_allowed_folders_is_refused(string command)
    // "dotnet test /elsewhere", "dotnet test --project <tmp>-other", "dotnet test <origin>", "dotnet test <tmp>/../../elsewhere",
    // "dotnet test <tmp>/clone/../../copy", "dotnet test ../tmp/clone", "dotnet build -o <tmp>/clone"
Assert_a_link_does_not_lead_dotnet_out_of_the_allowed_folders(string command)
    // <tmp>/shortcut leads to a folder outside the work folder: "dotnet test <tmp>/shortcut", "cd ../tmp && dotnet test <tmp>/shortcut",
    // "cd ../tmp && dotnet test shortcut"
// ShellRulesTests, Assert_refused_commands: "dotnet test \"<tmp>\"" stays refused without skills
// UnquotedStarTests
Assert_the_refusal_names_an_unquoted_star(CopyKind kind, string command)
    // "dotnet test --filter-method *Fee*" without and with skills, "ls *.md" with skills
Assert_the_refusal_names_no_star_that_is_no_reason(CopyKind kind, string command)
    // "curl '*Fee*'", "curl example.com", "dotnet build \"$HOME *\"", without and with skills
```

- [ ] **Step 2: Run the tests.** Expected: the allowed paths, the two link cases from `../tmp` and the star tests fail.
- [ ] **Step 3: Implement;** the README's section "What its shell may run" says both.
- [ ] **Step 4: Run the tests.** Expected: pass. The check runs at the push.
- [ ] **Step 5: Commit** `SFGR-606: <summary>`.

### Task 3B: Bubblewrap for runs in the cloud (criterion 36)

Needs Tasks 4, 6 and 7. Nothing of it waits for Task 3A, and 3A does not change it.

**Facts checked** (28 Dec 2026, cloud session, bubblewrap 0.9.0, Claude Code 2.1.358 against a mock server, no model):

- A PreToolUse hook that answers `permissionDecision: "allow"` with `updatedInput` runs the rewritten command. `updatedInput` replaces the whole input, so every other field is copied. The transcript keeps the command the model gave.
- `--disable-userns` needs `--unshare-user` beside `--unshare-all`.
- `--clearenv` does not clear bwrap's own variables, which a command reads in `/proc/1/environ`. bwrap started by `env -i` has none.
- Started by root, `--proc /proc` leaves the computer's own settings under `/proc/sys` writable, `core_pattern` among them, also with another `--uid` and no capability: a way out. `--remount-ro /proc` after it closes this, and the project still builds and tests.
- `--die-with-parent` ends the sandbox when the *thread* that started it ends. A .NET pool thread ends when idle, so a build would be killed (exit code 137) after about 20 s.
- The check and `dotnet test` of `project/` pass offline with a read-only package folder. With NuGet's audit on, the check takes 27 s instead of 11 s.

**Files:**
- Create: `ModelBench/Bubblewrap/{BubblewrapCommand,BubblewrapCheck,BubblewrapBuildHost}.cs`, `ModelBench/Bubblewrap/passwd` (one line) and `find-openings.sh`, both copied beside the program; tests `BubblewrapCommandTests.cs`, `BubblewrapBuildHostTests.cs`, `BubblewrapRunTests.cs`, `BubblewrapOrSkip.cs`
- Modify: `Grading/{IBuildHost,LocalBuildHost}.cs`, `Guard/{GuardHook,ShellRules}.cs` (`ShellScope`), `Copies/Git.cs`, `Sessions/Setup.cs`, `Running/{TicketRun,ResultStore,RunResult,RunKey}.cs`, `RunKeyTests.cs`, `SetupTests.cs`, `CommandLine.cs`, `ModelBench.csproj`, `Mocks/MockBuildHost.cs`, `GuardedCopy.cs`, README

**Interfaces:**
- `BuildPlace.Bubblewrap`; `--builds bwrap`; results under `runs-bwrap/`.
- `Git.ListSettingsFiles(string workFolder) : IReadOnlyList<string>`: the two files `CreateBenchEnvironment` writes.
- `IBuildHost.PrepareRunAsync(Ticket ticket, Workspace workspace, IReadOnlyDictionary<string, string> gitEnvironment) : Task<ShellWrapper>`, called by `TicketRun` before the session with the variables it gives the session. `record ShellWrapper(IReadOnlyList<string> Words)` with `None`; `Wrap(string command) : string` puts the quoted words and `bash -c '<command>'` together and leaves the command alone for `None`. `LocalBuildHost` answers `None`.
- `ShellScope` gets `ShellWrapper Wrapper` as its last member.
- `BubblewrapCommand(string PackageFolder)`: `ListWords(string copy, IReadOnlyDictionary<string, string> variables) : IReadOnlyList<string>`, from `bash -c <opens the filter as file 3>`, `env -i PATH=/usr/bin:/bin bwrap --seccomp 3` up to `--`, with `SystemCallFilter` (found by the security review), with `--die-with-parent`, `--remount-ro /proc`, `--remount-ro /dev` and `--remount-ro /`. Inside, packages are at `/packages`, home is `/home/bench`, `TMPDIR`, `TEMP` and `TMP` are `/tmp`, `NuGetAudit` is `false`. The work folder is the copy's parent; of it only the copy is shared, and from beside it the files of `Git.ListSettingsFiles`.
- `BubblewrapCheck(IReadOnlyList<string> hiddenPaths)`: `FindOpeningAsync(IReadOnlyList<string> words, string copy) : Task<string>`, empty when closed, else the reason. It takes the words, so a test can open one thing. A copy inside a hidden path is a reason that says to set another `TMPDIR`. A bash script, `find-openings.sh`, runs inside with the port of a listener on 127.0.0.1, the copy, the package folder, the last line to print and the hidden paths, and prints one line for each opening: a hidden path is there; `/`, `/usr`, `/packages`, `/dev`, the copy's `.git` or a file under `/proc/sys` can be written (asked with `test -w`, never by writing), or the copy cannot; a route, or a network device other than `lo`; the port answers; `dotnet` or `git` is missing. It prints the last line, `checked`, at its end; an exit code other than 0, or no `checked`, is a reason too.
- `BubblewrapBuildHost(RepositoryFiles files, string resultsFolder, IReadOnlyDictionary<string, string> userEnvironment) : IBuildHost`. `RunAsync` checks, then runs; an opening is `Lost`. It starts bwrap on a thread of its own that waits until the command ends (`TaskCreationOptions.LongRunning`), because of `--die-with-parent`. `PrepareRunAsync` checks the session's copy and, once per ticket and host, builds a second copy of the start with `dotnet build`; either failing throws `InvalidOperationException`, which `CommandLine` prints as `Stopped: ...`. The message of a start that does not build, and of a missing package folder, says how to fill it: `dotnet restore tools/model-bench/project/Toolshed.slnx`.
- `Setup.RefusePlace(BuildPlace place) : string`: for `Bubblewrap`, a local model (writer or reviewer) and skills are refused, by a message of its own, whatever `RefuseUnbuilt` says. `CommandLine` asks it for every setup. Skills until Task 51.
- `RunKey`: the embedded sources of `Bubblewrap/` count only for `BuildPlace.Bubblewrap`. Package folder: `NUGET_PACKAGES`, else `.nuget/packages` of the home.

- [ ] **Step 1: Write the failing tests.** Those that need bubblewrap skip with the reason where it cannot start; no other failure skips. CI has no bubblewrap, and its workflow is not part of this task: there they skip, only a cloud session proves the criterion, and the PR shows that output and says so.

```csharp
// BubblewrapBuildHostTests, each runs a real command inside
Assert_what_lies_outside_the_copy_cannot_be_seen(string place)   // repository, home, results, /root, /etc/shadow, the work folder's tmp, another process
Assert_only_the_copy_can_be_written()                            // copy yes; .git, /usr, /packages, git settings, /, every file under /proc/sys no; test -w only
Assert_no_address_can_be_reached(string address)                 // a listener on the computer's loopback, 1.1.1.1:443, the user's proxy
Assert_no_name_is_resolved()
Assert_no_variable_of_the_user_is_handed_in()                    // a token, HTTPS_PROXY, one of PassedVariables; in env and in every /proc/*/environ, for a build and a wrapped shell command
Assert_a_command_has_no_root_rights_and_makes_no_namespace()
Assert_a_program_left_in_the_background_ends_with_its_command()
Assert_a_command_ends_at_its_time_limit()
Assert_an_exit_code_and_output_come_back()
Assert_a_quiet_command_outlives_the_thread_that_asked_for_it()    // the thread that started it ends while it runs
Assert_the_sandbox_ends_with_the_program_that_started_it()       // a shell starts the words with a sleep and is killed
Assert_an_opening_loses_the_build_and_nothing_runs()             // a hidden path that is visible inside: /usr
Assert_the_check_finds_each_opening(Opening opening)             // network shared, port, packages writable, .git writable, copy not writable, / writable, /proc/sys writable, repository shown, no dotnet, a script that ends before `checked`
Assert_a_temporary_folder_inside_a_hidden_folder_is_refused()
Assert_a_missing_package_folder_loses_the_build()
Assert_the_projects_check_and_tests_pass_inside()                // the real project/ and build rules
// BubblewrapCommandTests, no sandbox needed
Assert_a_wrapped_command_keeps_its_quotes(string command)
Assert_without_a_wrapper_the_command_stays_as_it_is()
// GuardHookTests
Assert_an_allowed_command_is_handed_back_wrapped()               // other input fields kept; the log holds the first command
Assert_a_refused_command_is_not_wrapped()
// BubblewrapRunTests: the whole CommandLine with --builds bwrap; the mock session asks the real guard and runs what it answers
Assert_a_run_builds_and_grades_in_bubblewrap()                   // stored under runs-bwrap, Place Bubblewrap, passed
Assert_a_shell_command_of_the_model_runs_closed()                // a build whose target writes what it can see into the copy
Assert_a_start_that_does_not_build_stops_before_the_session()    // and says how to fill the NuGet folder
// SetupTests, RunKeyTests
Assert_a_local_model_or_skills_are_refused_with_bubblewrap()     // Setup.RefusePlace; other places refuse nothing
Assert_a_changed_bubblewrap_source_gives_a_new_key_only_there()
// CommandLineTests, ResultStoreTests
Assert_builds_in_bubblewrap_can_be_asked_for()
Assert_results_of_each_place_are_kept_apart()                    // third place
```

- [ ] **Step 2: Run the tests.** Expected: fail to build.
- [ ] **Step 3: Implement.** First the refusals: `Setup.RefusePlace`, then `CommandLine` refuses `bwrap` on anything but Linux with a message (`Assert_bubblewrap_is_refused_outside_Linux()`, skipped on Linux; the PR says whether it was run on Windows). `Bubblewrap/*` is embedded for `RunKey`, so a changed sandbox makes its stored results outdated.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: README:** how to install, fill the NuGet folder and call it, and the known limits of criterion 36.
- [ ] **Step 6: Commit** `<KEY>: <summary>`.

**Second part: no list of commands inside bubblewrap (criteria 12 and 36, decided 29 Dec 2026).**

Facts checked (29 Dec 2026, Claude Code 2.1.358 against a mock server, no model, every command allowed on trial):

- Claude Code hands the wrapped command to its own shell unchanged: quotes, here-documents, pipes, `$(...)`, backticks and `>nul` in it never ran anything outside. It refuses carriage returns and NUL itself, and `run_in_background`, since background tasks are off.
- A program left in the background, and a command at its time limit, end with their sandbox.
- A command and a file tool sent in one message run one after the other, so the guard sees a link the command made before the file tool follows it.
- A command holds no open file or socket of Claude Code but its own output file.
- What `.githooks/check`'s hash held: a changed script now runs, inside. Grading restores the file (criterion 6), so its result counts for nothing.
- `writer.md` names "the temporary folder that is set for you". Inside that is `/tmp`, which is gone after the command, and a `Read` of `/tmp/out.txt` failed a run as `OutsidePath`. Hence the note in the prompt.
- Programs that Debian links through `/etc/alternatives`, such as `awk`, were missing inside. Since the fixes before the first run, the sandbox shows that folder, read-only.
- The security review found links that the guard read in another way than Linux: `..` in a link's target after another link, and links named `a\b`, `$TMPDIR` or `NUL`. Claude Code refused these itself, but the run was not flagged. A build could make them before, so the list did not hold this; the guard now does (`LinkFollower`, `GivenPath`). Where it cannot tell where a link leads (a name that is no text, more than 40 links, a path longer than Linux accepts), the path counts as outside.
- A pipe or socket left in the copy stops the run with git's message, as one made by a test already did. Nothing is stored.

**Files:** create `Guard/LinkFollower.cs`; modify `Guard/{ShellWrapper,ShellRules,OutsidePaths,GuardHook,GivenPath,ShellPath,CommandPaths}.cs`, `Running/TicketRun.cs`; tests `GuardHookTests.cs`, `OutsidePathsTests.cs` (its `PathScope`), `TicketRunTests.cs`, `BubblewrapRun.cs`, `BubblewrapRunTests.cs`, `Mocks/{MockShellSession,MockBuildHost}.cs`, new `BubblewrapShellTests.cs` and `GivenPathTests.cs`; README, `docs/wiki/model-bench.md`.

**Interfaces:**
- `ShellWrapper.IsSandbox : bool`, true when it has words. `ShellWrapper.PromptNote : string`, empty without a sandbox. `TicketRun` puts it before the text of `writer.md`. It stands in `Guard/`, whose sources are in the `RunKey`, so a changed note outdates results.
- `ShellRules.Judge` answers `Allowed` for every command when `scope.Wrapper.IsSandbox`, else judges by the list as before. The text of `Allowed` no longer says "on the list".
- `PathScope(string WorkFolder, string SessionOutputFolder, bool IsShellClosedIn)`: when true, `OutsidePaths.FindInCalls` leaves out `Bash` calls, and only those.
- `GuardHook.FindOutsidePaths(Transcript transcript, string logFile, string workFolder, ShellWrapper wrapper)`. `TicketRun` passes the wrapper it gave the guard.
- `MockShellSession` takes `IReadOnlyList<string> commands` and asks the guard for each.

- [ ] **Step 1: Follow main's build tests** (since SFGR-477 the classes that build run side by side), without which nothing compiles: `[Collection(BuildTests.Name)]` goes from `BubblewrapProjectTests` and `BubblewrapRunTests`.
- [ ] **Step 2: Write the failing tests.**

```csharp
// GuardHookTests, the started guard
Assert_in_a_sandbox_every_command_is_handed_back_wrapped(string command)   // ls, curl, git push, rm -r, a path outside, a changed check script, quotes, a here-document, `&`, an empty command; none is flagged
Assert_in_a_sandbox_a_file_tool_is_still_refused_outside(string tool)      // and flagged; also through a link in the copy
Assert_a_refused_command_is_not_wrapped(string command)                    // stays, now without a sandbox: with one nothing is refused
// GivenPathTests, real links
Assert_a_link_that_climbs_out_of_another_link_is_outside(string target)
Assert_a_link_with_a_name_that_reads_like_something_else_is_outside(string name)
// TicketRunTests
Assert_in_a_sandbox_only_the_file_tools_are_flagged()                      // the transcript holds a Bash and a Read call with a path outside
Assert_only_in_a_sandbox_the_prompt_tells_how_the_shell_works()            // starts with the note, ends with the ticket; without a sandbox it starts with writer.md
// BubblewrapShellTests, needs bubblewrap
Assert_a_command_the_list_refuses_runs_closed_in(string command)           // refused without a wrapper; does its harm when run plainly; none of it when run as the guard hands it back
// BubblewrapRunTests: a second command that the list refuses
Assert_a_command_that_is_not_on_the_list_runs_closed()                     // it writes into the copy as user 1000 and not into the repository; no flag, the run passes
```

  In `BubblewrapShellTests` the harm is a file in a temporary folder beside the copy, or a connection to a listener of the test on 127.0.0.1: written plainly, after `cd`, by a redirect, by perl, in the background, in `$(...)`, behind quotes made to break the wrapping, and in a here-document.

- [ ] **Step 3: Run them.** Expected: the build fails on the new names; with those in place the new tests fail with `deny`.
- [ ] **Step 4: Implement.** The list, the flags and their tests without a sandbox stay as they are.
- [ ] **Step 5: README and wiki:** what the shell may run with `--builds bwrap`, that each command starts in the copy with an empty `/tmp`, and that the file tools keep the guard.
- [ ] **Step 6: Run the benchmark's tests and commit** `<KEY>: <summary>`.

## Self-test and the four first tickets

### Task 16: Self-test (criterion 2)

**Files:** Create `Authoring/SelfTest.cs`; tests `SelfTestTests.cs`; modify `CommandLine.cs` (`--self-test [--ticket <name>]`), README. The self-test builds only files of this repository, so with `--builds local` it runs in CI and cloud sessions.

**Interfaces:**
- Consumes: `Workspace`, `Grader`.
- Produces: `SelfTest.RunAsync(Ticket) : Task<SelfTestResult>` = `Ready(FailedBy HiddenFailsBy)` | `NotReady(string Why)`; `enum FailedBy { Assertion, MissingMember }`.

- [ ] Write the failing tests: `Assert_a_good_ticket_is_ready_and_names_how_it_fails()` (both kinds), `Assert_a_start_that_fails_the_check_is_not_ready()`, `Assert_hidden_tests_that_pass_on_the_start_are_not_ready()`, `Assert_another_build_error_on_the_start_is_not_ready()`, `Assert_a_flaky_reference_is_not_ready()` (passes 4 of 5), `Assert_a_missing_reference_is_not_ready()`.
- [ ] Implement: `MissingMember` = every compile error is CS0103, CS0117, CS0234, CS0246, CS0426, CS1061, CS1501, CS1729, CS1739 or CS7036 (test one theory case each); reference = `git apply` on the start, then both grades 5 times. Exit code 1 if any ticket is not ready.
- [ ] Verify; commit `<KEY> Model benchmark: self-test`.

## Recipe for every ticket task

Each ticket task creates `tools/model-bench/tickets/<name>/{ticket.md,hidden/,reference.diff}` and, where named, `start.diff`, and links `ticket.md` in `docs/wiki/model-bench.md`. `ticket.md` has exactly Story, In scope, Out of scope, Acceptance criteria (`handling-tickets` format). Everything the hidden tests check, names and values included, is in it or in the project; a tier 5 ticket describes only the symptom. Hidden tests are xunit files at `hidden/tests/Toolshed.Tests/Hidden/<Name>Tests.cs`.

The commands below name `--builds local`, so they work in a cloud session.

- [ ] Write `hidden/` with the tests of the task, then `start.diff` (`git diff --relative` run in `tools/model-bench/project/`, with LF ends).
- [ ] `dotnet run --project tools/model-bench/ModelBench -- --self-test --ticket <name> --builds local`: expected "no reference"; check and hidden results as the task says (seen in the log).
- [ ] Write `ticket.md`.
- [ ] A fresh Opus reviewer gets ticket, project with start and hidden tests and answers: does every check follow from text and project? Fix until it says yes.
- [ ] The reference. Tasks 18 to 21 (before `--reference` exists): solve the ticket yourself in a copy of the start, with tests, and save the change under `src/` and `tests/` as `reference.diff`; the PR says "reference by the author, replaced in Task 17". Tasks 25 to 35: `... -- --reference --ticket <name> --builds local`, then read `reference.diff` yourself.
- [ ] `... -- --self-test --ticket <name> --builds local`: `Ready`.
- [ ] `sh .githooks/check`; commit `<KEY> Ticket <name>`. The PR says which of `Assertion` or `MissingMember`.

### Task 18: `1-1-due-day-fee` (start.diff: `LateFee` charges 50 for a return on the due day; late returns stay right)
Story: a member returning on the due day pays nothing. Hidden: `Assert_return_on_the_due_day_is_free()` → `Cents(due, due) == 0`; `Assert_the_first_late_day_costs_50()` → `50`; `Assert_an_early_return_is_free()` → `0`. Fails by assertion.

### Task 19: `1-2-search-capitals` (start.diff: `Search` compares ordinally)
Story: searching finds tools whatever capitals are typed. Hidden: `Assert_other_capitals_are_found()` → `Search("dRILL")` and `Search("drill")` return "Cordless Drill"; `Assert_no_match_is_empty()`. Fails by assertion.

### Task 20: `1-3-returned-tool` (start.diff: `IsAvailable` and `Borrow` look at any loan of the tool, not the open one)
Story: a returned tool can be borrowed again. Hidden: `Assert_a_returned_tool_is_available()`; `Assert_it_can_be_borrowed_again()` → `Borrowed`; `Assert_a_lent_tool_stays_unavailable()`. Fails by assertion.

### Task 21: `3-3-loan-limit` (no start.diff)
Story: a member holds at most 3 tools, open loans and reservations together, when borrowing and when reserving; borrowing a tool they reserved themself counts once. New outcomes `BorrowResult.LoanLimitReached`, `ReserveResult.LoanLimitReached`, named in the ticket. Hidden: `Assert_the_third_loan_is_allowed()`, `Assert_the_fourth_loan_is_refused()`, `Assert_reservations_count_when_borrowing()`, `Assert_loans_count_when_reserving()`, `Assert_the_reserved_tool_can_be_borrowed_at_the_limit()`, `Assert_returned_loans_do_not_count()`. Fails by missing member.

## Report and run

### Task 23: Report without scores (criteria 11, 15)

**Files:** Create `Judging/Report.cs`; tests `ReportTests.cs`; modify `CommandLine.cs` (`--report`), README (how to relate the weighted figure to the limits: read them before and after one large batch with nothing else using the account).

**Interfaces:** Consumes `ResultStore.ReadAll()`. Produces `Report.Write(IReadOnlyList<RunResult> results, IReadOnlyDictionary<string, string> currentTicketKeys) : string` (Markdown, also saved as `bench-results/report.md`). One row per setup, tier, build place and `Key.Shared`, the place named in a column of its own and a regraded row marked so: passes of the runs made, a runs-made count, flagged, flagged although both grades passed, check failures, runs per failure reason, wrapper versions, the models subagents used; a mean cost holding a cut-off run is marked "too low"; one token line per role and model with mean input, output, cache-write, cache-read and cost per run (`none` for local).

- [ ] Write the failing tests: `Assert_passes_flags_and_check_failures_are_counted()`, `Assert_different_shared_keys_are_never_added_up()`, `Assert_the_build_place_is_named_and_places_are_never_added_up()`, `Assert_a_regraded_result_is_marked()`, `Assert_an_outdated_ticket_run_is_left_out_and_said()`, `Assert_differing_versions_are_named_and_counted_together()`, `Assert_tokens_are_means_per_run_by_role_and_model()`, `Assert_a_local_model_shows_no_cost()`, `Assert_failures_are_counted_per_reason()`, `Assert_a_mean_with_a_cut_off_run_is_marked_too_low()`, `Assert_subagent_models_are_named()`, `Assert_no_results_say_so()`, `Assert_a_bare_and_a_skilled_run_of_a_ticket_both_count()`, `Assert_a_skilled_run_shows_its_reply_and_a_blocked_one_is_counted()`. Status is text, never colour.
- [ ] Implement; verify; commit `<KEY> Model benchmark: report`.

### Task 23R: The first run (choice A, decided 27 Dec 2026)

No pull request. Needs every task of stage 1 merged; since 31 Dec 2026 also Tasks 59, 60, 63 to 65, the specs of its four tickets from Task 68 and Tasks 82 to 86; and a computer with Claude Code signed in, the .NET SDK and git: a cloud session (README, "In a cloud session"). Builds, tests and the models' shell run in bubblewrap there.

- [ ] `apt-get update && apt-get install -y bubblewrap` and `dotnet restore tools/model-bench/project/Toolshed.slnx`.
- [ ] `sh .githooks/check`, then `-- --self-test --builds bwrap`. Expected: the four first tickets `Ready`.
- [ ] Note the 5-hour and weekly use (`/usage`), with nothing else using the account if that can be arranged.
- [ ] `-- haiku@low+skills --ticket 1-1-due-day-fee --repeats 1 --builds bwrap`; read `result.json`, the transcript and `check.log`. Stop here and report if the run is not a plain pass or a plain fail of the model: a fault of the runner is fixed first.
- [ ] `-- haiku@low+skills sonnet@low+skills --ticket <name> --repeats 3 --builds bwrap` for each of `1-1-due-day-fee`, `1-2-search-capitals`, `1-3-returned-tool` and `3-3-loan-limit`: 24 runs, of which the run above is one. Note the use again.
- [ ] `-- --report`. Report to the owner: the table, what the run used of the limits, and every fault of the runner it showed. No result files are committed.

These results are stored under `bench-results/runs-bwrap/`, stand beside later sandbox results, and are neither added to them nor graded again by `--regrade`. A later change to the shell list, grading rules or prompts makes them outdated; Task 10 changes the shell list. So the run is a trial: what stays of it is the report to the owner.

# Stage 2: all tickets and every setup, for Claude models

### Task 8: Reviewer and fix rounds (criterion 7)

With `--builds bwrap` (criterion 36) the reviewer's session has a `PrepareRunAsync` and a `ShellWrapper` for its own copy, never the writer's: `Assert_a_reviewers_shell_command_runs_in_bubblewrap_on_its_own_copy()`. Its prompt starts with the `PromptNote` of that wrapper, as the writer's does; `review.md` itself stays the same: `Assert_only_in_a_sandbox_the_reviewers_prompt_tells_how_the_shell_works()`.

**Files:**
- Create: `Running/ReviewLoop.cs`, `Sandbox/{Takeover,InstructionFiles}.cs` (`InstructionFiles.Names` is the list of criterion 25, written out below; Task 3A uses it too), `tools/model-bench/review.md`; tests `ReviewLoopTests.cs`, `TakeoverTests.cs`
- Modify: `Running/TicketRun.cs`, `docs/wiki/model-bench.md`

**Interfaces:**
- Produces:
  - `enum ReviewVerdict { None, Clean, NotClean, Unreadable }`; `ReviewVerdicts.Read(string text) : ReviewVerdict` (last line `Verdict: Clean` or `Verdict: Not clean`).
  - `enum Severity { Critical, Important, Minor }`; `ReviewFindings.Read(string text) : IReadOnlyList<Finding(Severity Severity, string Text)>`: every line that starts, after spaces, `-`, `*` or bold marks, with a severity word in any case; other lines are not findings.
  - `ReviewLoop.RunAsync(ReviewInputs inputs) : Task<ReviewOutcome>` = `Reviewed(int Rounds, ReviewVerdict Verdict, string Findings)` or `Ended(SessionOutcome Why)`; `ReviewInputs(Ticket, Setup, Workspace, int MaxReviews, SessionTotals Totals, string TranscriptFolder)`: the loop adds every session to `Totals` (tokens and versions, from Task 9 on also the server requests) and saves its transcript in the folder. A run uses `MaxReviews: 4` (3 fixes), as `--reference` does.
- `Takeover.Create(Workspace written, TemporaryFolder fresh) : TakenOver(Workspace Copy, bool HasTouchedRules)` (criterion 25; compares the files named here before restoring them, and `TicketRun` adds that to the grade's `HasTouchedRules`): a new repository from the start, then only the plain files of the written copy (no links, no `.git`), with every `CLAUDE.md`, `CLAUDE.local.md`, `AGENTS.md`, `AGENTS.override.md`, `CONTEXT.md`, `REVIEW.md`, `QWEN.local.md`, `.env`, `.claude`, `.mcp.json`, `.githooks`, `QWEN.md`, `.goosehints`, `.agents`, `.codex`, `.pi`, `.opencode`, `opencode.json`, `opencode.jsonc`, `.qwen`, `.goose`, `.config/goose`, `.qwenignore`, `.agentignore`, `.aiignore`, `.gooseignore`, `.ignore`, `.rgignore`, `.fdignore` (any depth, any letter case) and the build rules and the root's `tools/` folder exactly as in the start. Task 10 adds a new `origin` made from it. The runner runs no git in the written folder. After a local session the diff, the reviewer's duplicate and grading start here, and a Claude session is `CanBuild: false`.
- `review.md`: the "code" kind of `review-pass` with the ticket as the spec; severities Critical, Important, Minor; no clone, no edits, no CI; no skill file named; it states the rules it needs itself: comments; names (a test double is a "mock", no other word); test values have a name, never a bare row of `true` and `false`; a constructor does no side work; a parameter keeps its value; no tuple crosses a method's border; one state is one enum; size limits; never remove a safety guard or write outside this folder; asks for one line per finding, `- <Severity>: <file>:<line>: <what is wrong>`, or `- none`; ends with the verdict line.

- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_a_clean_first_review_ends_the_loop()         // 1 writer call, 1 reviewer call
Assert_each_review_is_a_new_session_and_each_fix_resumes_the_writer()
Assert_the_writer_fixes_at_most_4_times()           // never clean: 5 reviews, 4 fixes
Assert_the_reviewer_gets_prompt_ticket_diff_and_measured_check_result()
Assert_the_reviewer_works_in_its_own_work_folder()      // duplicate of the copy; the writer's folder is outside its scope
Assert_an_unreadable_verdict_ends_the_loop_and_is_recorded()
Assert_a_reviewer_at_its_cap_ends_the_run_as_failed()   // same FailReason mapping as the writer
Assert_reviewer_tokens_are_kept_apart_by_role_and_model()
Assert_takeover_leaves_links_and_git_settings_behind()      // a core.fsmonitor in the written .git never runs
Assert_takeover_removes_added_instruction_files_at_any_depth_and_case()  // src/CLAUDE.md, claude.md, .Claude/settings.local.json
Assert_takeover_restores_changed_instruction_and_rule_files()
Assert_takeover_removes_every_wrappers_instruction_and_settings_files()  // QWEN.md, .goosehints, .qwen/settings.json, opencode.json, .qwenignore
Assert_a_claude_reviewer_of_local_work_cannot_build()
Assert_findings_are_read_with_their_severity()     // "- Critical: a", "**Important**: b", "minor: c"
Assert_lines_without_a_severity_are_no_findings() // headings, "- none", the verdict line
Assert_takeover_records_touched_instruction_and_rule_files_before_restoring()  // added, changed, removed
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement.** Before each review measure the check with `Grader.CheckAsync`; duplicate the copy into a new work folder (`origin` comes with Task 10); the fix prompt is the findings text plus "fix the Critical and Important findings"; with skills the writer's session resumes, and the fix prompt ends with the reply line of criterion 35.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: reviewer and fix rounds`.

### Task 10: With skills (criteria 3, 4, 12)

**Needs Tasks 1, 6, 7 and 8:** it modifies their files (`Copies/Workspace.cs`, `Guard/*`, `Sandbox/Takeover.cs`, `Running/ReviewLoop.cs`), and the skills' copy needs `Takeover` and `InstructionFiles` from Task 8.

`--builds bwrap` stays refused with skills (criterion 36): `Assert_skills_stay_refused_with_bubblewrap()` through `CommandLine`. Until Task 51, which allows it.

**Files:**
- Create: `tools/model-bench/writer-skills.md`, `Sessions/ReplyLine.cs`; tests `SkilledCopyTests.cs`, `SkilledShellRulesTests.cs`, `ReplyLineTests.cs`
- Modify: `Running/RunResult.cs` (the stored reply), `Copies/Workspace.cs`, `Sandbox/Takeover.cs`, `Running/ReviewLoop.cs`, `Sessions/ClaudeCommand.cs`, `Guard/{ShellRules,GuardHook,OutsidePaths}.cs`, `Running/TicketRun.cs`

**Interfaces:**
- Consumes: `SkillSet`, `ShellScope`, `PathScope`, `Workspace.Create`.
- Produces: `Workspace.Create(..., WithOrigin)` adds `<work>/origin.git` (bare, holds the start commit, remote `origin`) and copies `CLAUDE.md`, `AGENTS.md` (which `CLAUDE.md` imports on main), `.claude/`, `.githooks/install`, `.githooks/pre-push`, `tools/wait-job/` and `tools/pr-status/` (with their lock files) and `tools/shared/` into the one commit, then runs `.githooks/install`, except where the copy holds a local model's code (`CanBuild: false`): the pre-push hook would build and run that code on the computer.
- Session with skills: `--setting-sources project`, `--tools` plus `Skill,Agent`, no `--disable-slash-commands`, `CLAUDE_CODE_DISABLE_BUNDLED_SKILLS=1`, `CLAUDE_CODE_DISABLE_CLAUDE_MDS` not set.
- `ReplyLine.Read(string finalText) : Reply` = `Ready` | `Blocked(string What)` | `Unreadable`, from the last line of the final text (criterion 35). `RunResult` stores it as `Reply`, null without skills; the last writer reply of a run is the one stored, so a fix round overwrites the first.

Not copied: `skills/` and `.agents/skills` (the skill copy change's originals and second copy), `install.sh`, `tools/check-open-prs` (the coordinating session's), `tools/local-bridge` (needs MCP), `tools/jira` (calls Jira with the user's login) and `tools/skill-copy`; the copy's check script is `project/.githooks/check` and calls none of them. `tools/pr-status` and `tools/shared` are copied, so that the skills' files are complete (`tools/pr-status` compiles `tools/shared`), but it calls GitHub with the user's login: the shell list refuses it, directly and through `wait-job`, so a session skips it. Before Step 2, search the skills for scripts they run; one not listed here is added to the copy or named above.

`writer-skills.md` is the brief of criterion 35: the Prompt template of `coordinating-subagents`, each line filled from the ticket as rules.md says. Its first paragraph names what replaces real work (the ticket is the tracker entry and the spec, the skills' reviews are waived, `origin` is all there is of GitHub, nobody answers, temporary clones in the temporary folder, finished work left in the copy), and its last line asks for `READY` or `BLOCKED`. Its `Reviews` line is `none`, and the reviews its skills ask for are waived, as rules.md says: the reviews are the setup's reviewer, after the reply.

Local models come later (Task 9A): until then a setup with a local role is refused whatever else it names. Takeover and `CanBuild: false` are tested here with mock sessions.

- [x] **Step 1: Probe** with `haiku` in a throwaway work folder: a PreToolUse hook from `--settings` also sees a subagent's Bash call; the result's `modelUsage` includes the subagent's tokens; which of its Read, Edit and Bash calls appear in the stream; `--max-turns 2` with a subagent (does it count its turns); the copy's `reviewer` agent type is loaded; the copy's `CLAUDE.md` with its imported `AGENTS.md` is loaded and one in a parent folder is not (if the parent one is, refuse such a work folder as in Task 1 and say so).
- [x] **Step 2: Write the failing tests:**

```csharp
Assert_a_skilled_copy_has_claude_md_agents_md_skills_hooks_tools_and_origin()   // origin has the same one commit
Assert_no_remote_points_outside_the_work_folder()
Assert_a_push_in_a_copy_with_local_work_builds_nothing()   // no hook in the reviewer's duplicate; a marker the check would write is absent
Assert_local_work_can_only_be_read(string command)          // theory, refused: git clone, init, push, commit, config, -c, diff --output,
    // cp, mv, rm, mkdir, sh .githooks/install, sh .githooks/pre-push, git -C <temp> status, cd <temp> && git status; allowed: git status | diff | log | show, ls, cat, grep
Assert_file_tools_write_only_in_the_temporary_folder_with_local_work()
Assert_git_takes_no_settings_from_a_command(string command)  // theory, refused: git config, git -c, git clone -c | --config | --conf | --template | --templ, git init --template, git -ccore.x=y; allowed git commands take listed options only
Assert_nothing_is_written_under_git_claude_githooks_or_tools()     // Write, Edit, cp, mv, rm, mkdir; .claude/settings.json, .git/hooks/pre-push
Assert_a_push_with_a_changed_check_script_is_refused()
Assert_origin_and_copy_are_on_main()
Assert_a_reviewer_gets_a_duplicate_of_origin_and_points_at_it()
Assert_a_reviewer_of_a_taken_over_copy_gets_a_new_origin()
Assert_a_reviewer_does_not_get_the_writers_instruction_files()
Assert_a_taken_over_copy_has_the_skills_but_no_origin_and_no_hook()
Assert_a_copy_made_to_compare_has_the_skills_but_no_origin_and_no_hook()   // what grading compares with
Assert_grading_installs_no_hook()
Assert_regrade_with_skills_installs_no_hook()
Assert_a_skilled_session_commits_despite_a_hostile_git_config()
Assert_a_skilled_session_loads_the_skills_and_subagents_and_no_plugin()
Assert_a_skilled_copy_has_no_skills_or_agents_skills_folder()
Assert_wait_job_runs_only_a_command_on_the_list()     // wait-job [--timeout 9] sh .githooks/check allowed; wait-job curl refused
Assert_pr_status_is_refused()                        // directly and through wait-job
Assert_skilled_commands_are_allowed(string command)  // theory: git status | diff | log | add | commit | switch | branch | worktree add <inside>,
    // git fetch origin, git push origin x, git clone <origin> <temp>, cd <temp clone> && dotnet test, ls, cat, grep, mkdir, rm, mv, cp inside,
    // dotnet run tools/wait-job/WaitJob.cs -- sh .githooks/check, sh .githooks/check, both scripts unchanged
Assert_skilled_commands_are_refused(string command)  // theory: curl, wget, gh, ssh, pip, npm, dotnet add | new | tool | nuget,
    // a changed tools/ script, git remote add | set-url, git clone https://..., git push <other>, git config --global, sh new-script.sh, bash -c, any path outside
Assert_subagent_tokens_count_to_the_role_that_started_them()
Assert_an_outside_path_of_a_subagent_is_flagged()    // from the guard's log, not the transcript
Assert_the_skilled_writer_prompt_says_what_replaces_real_work()  // ticket = tracker and spec, origin, nobody answers, skills' reviews waived, temporary folder, finished work left in the copy, no spec or plan file
Assert_the_skilled_brief_fills_every_line_from_the_ticket()  // criterion 35's table; the Story, scope and criteria verbatim
Assert_a_blocked_reply_is_stored_not_answered_and_graded_by_hidden_tests()
Assert_a_skilled_fix_round_ends_with_the_reply_line()
```

- [x] **Step 3: Run the tests.** Expected: fail.
- [x] **Step 4: Implement.** The guard stays an allow list over tokens; `rm`, `mv`, `cp`, `mkdir` need every path inside the work folder. A `tools/` script runs only unchanged since the start, and `wait-job` only with a command that is itself allowed. In every Claude session the guard refuses writes under `.git`, `.claude`, `.githooks` and the root's `tools/`, `git config`, `git -c`, the `-c`, `--config` and `--template` options of `git clone` and `git init`, and a push while `.githooks/check` differs from the start. With `CanBuild: false` the list holds only reading commands and `git status`, `diff`, `log`, `show` (without `--output`), and the file tools write only in the temporary folder. Git runs only in the copy then (no `cd` or `git -C` elsewhere: a repository written as plain files can run a program on `git status`). Every allowed git command takes listed options only, so an unknown or shortened one is refused. Matcher gains `Agent` only if the probe shows subagents bypass the hook (then stop and report: the spec cannot be met).
- [x] **Step 5: Run the tests and the check.**
- [x] **Step 6: Commit** `<KEY> Model benchmark: run with the full skills`.

### Task 17: Reference solutions (criterion 13)

`--reference` with `--builds bwrap` is refused, since it uses skills (criterion 36): `Assert_a_reference_is_refused_with_bubblewrap()`. Until Task 51, which allows it.

**Files:** Create `Authoring/Reference.cs`; tests `ReferenceTests.cs`; modify `CommandLine.cs` (`--reference [--ticket <name>]`), README.

**Interfaces:**
- Consumes: `ReviewLoop` (with `MaxReviews: 4`), `Grader`.
- Produces: `Reference.CreateOrDeleteAsync(Ticket) : Task<ReferenceResult>` = `Accepted(string Diff)` (only `src/` and `tests/`, written to `reference.diff`) | `Rejected(string Why)`. Setup is fixed: `fable@high/fable@high+skills`. Its solving session takes the brief of criterion 35: a last reply of `BLOCKED` stores nothing.

- [ ] Write the failing tests: `Assert_a_clean_review_and_passing_hidden_tests_store_the_diff()`, `Assert_four_unclean_reviews_store_nothing()`, `Assert_failing_hidden_tests_store_nothing()`, `Assert_a_failing_check_stores_nothing()`, `Assert_the_solver_never_sees_the_hidden_tests()`, `Assert_an_old_reference_is_removed_when_rejected()`, `Assert_a_blocked_solver_stores_nothing()`.
- [ ] Implement; a rejected ticket prints that a person has to look.
- [ ] Run `-- --reference --builds local` for the four first tickets (Tasks 18 to 21), read each new `reference.diff`, then `-- --self-test --builds local`: all four `Ready`. Their author's references are replaced in this pull request.
- [ ] Verify; commit `<KEY> Model benchmark: reference solutions`.

The code is built (29 Dec 2026); the real runs are not. `--reference` is refused while `Setup.RefuseUnbuilt` refuses skills, so it starts working with Task 10. Left for after Task 10: run it for the four first tickets and `2-1-opening-hours`, read each `reference.diff`, run the self-test, and mark no reference as "by the author" any more. Task 10 also takes over the `BLOCKED` reading in `Reference` (`BlockedStop`) with its `ReplyLine` and the stored reply.

### Task 17A: A stored solving run is judged again (criterion 13)

**Fix (30 Dec 2026).** `Reference.SolveAsync` empties the run folder before `RepeatedRuns` looks for a stored result, so every `--reference` pays for a new solving run.

**Files:** Modify `Authoring/Reference.cs`, `Running/{RunKey,RunKeys,TicketRun}.cs`, README ("Write a reference"); tests `ReferenceTests.cs`, `ReferenceKeyTests.cs` (new), `Mocks/MockReference.cs`.

**Interfaces:**
- Consumes: `RepeatedRuns.RunAsync`, which already returns a stored run of an equal key and empties the folder before a new one.
- Produces: `RunKeys.ReviewerAfterSkills` (init, default `NoReviewer`, set by `TicketRun` from `RunOptions`) and `RunInputs.ReviewerAfterSkills` (the same). With a `WithReviewer` there, the key holds that reviewer's model, `review.md` and the review rule sources; with `NoReviewer` it is byte for byte what it was.

- [ ] Write the failing test, `Assert_a_stored_solving_run_is_judged_again_without_a_new_session()`: run `CreateOrDeleteAsync()`, delete the reference file, run it again; the second call is `Accepted`, adds no session request and the file holds the first diff again. Run it: it fails on the number of requests.
- [ ] Remove the `ResultStore.EmptyRun` call from `SolveAsync`; run the tests.
- [ ] Write the failing test, `Assert_a_changed_review_prompt_solves_the_reference_again()`: run `CreateOrDeleteAsync()`, change `review.md`, run it again; the number of session requests doubles. Run it: it fails.
- [ ] Write the failing test with `RunKey.Of` in `ReferenceKeyTests.cs`, `Assert_a_changed_review_loop_changes_the_key_of_a_run_reviewed_after_its_skills()`: with `ReviewerAfterSkills` a `WithReviewer`, a changed `.Running.ReviewLoop.` rule source gives another key; with `NoReviewer` it gives the same key.
- [ ] Add `ReviewerAfterSkills` to the key; run the tests; commit `SFGR-599: ...`.

### Task 22: Ladder (criterion 5)

**Files:** Create `Running/Ladder.cs`; tests `LadderTests.cs`; modify `CommandLine.cs` (`--ticket` becomes optional and may be given more than once: `RunCommand.TicketName` becomes `IReadOnlyList<string> TicketNames`), `CommandLineTests.cs`, `Mocks/MockRepository.cs` (`AddTicket(string name)`: a ticket with a reference), the README and the wiki page. `--self-test` tests each ticket named; the `--repeats` refusal is for runs only. The loops over the setups go into `Running/SetupRuns.cs`, so that `CommandLine.cs` stays under 300 lines. In `Assert_a_missing_or_unknown_ticket_names_the_known_ones` the case without `--ticket` is dropped: that call now climbs.

**Interfaces:** Consumes `RepeatedRuns.RunAsync`, `Ticket.ReadAll`. Produces `Ladder(RepeatedRuns runs, IReadOnlyList<Ticket> tickets, TextWriter output)` with `Ladder.RunAsync(Setup) : Task<LadderResult>` = `Climbed(int HighestPassedTier)` (0 if tier 1 fails) | `Halted(int Tier, string Why)` (the tier has not 3 tickets with a `reference.diff`) | `Interrupted(int Tier)` (a run stored nothing).

- [ ] Write the failing tests (mock sessions, a run fails by the turn cap): `Assert_tiers_run_in_order_from_1()` (all 5 tiers pass: the 45 runs in tier order, `Climbed(5)`), `Assert_8_of_9_passes_the_tier()`, `Assert_7_of_9_stops_after_the_tier()` (all 9 still run; no tier above; `Climbed` of the tier below), `Assert_a_tier_without_3_tickets_with_references_halts()` (2 tickets; 4 tickets; 3 of which one has no reference: `Halted`, no run of that tier), `Assert_a_run_that_stores_nothing_interrupts_the_ladder()`, `Assert_each_setup_climbs_on_its_own()`, `Assert_an_interrupted_ladder_ends_the_call()`; in `CommandLineTests`: `Assert_a_named_ticket_runs_outside_the_ladder()` (two `--ticket`: both run, no tier rule), `Assert_every_setup_climbs_in_a_call_without_a_ticket()` (exit 0), `Assert_a_halted_ladder_lets_the_next_setup_climb_and_exits_with_1()`, and a refused `--repeats 2` without `--ticket`.
- [ ] Implement; verify; commit `<KEY> Model benchmark: ladder`.

### Task 24: Judge and score column (criteria 14, 15)

**Files:** Create `Judging/Judge.cs`, `tools/model-bench/judge.md` (the spec's rubric word for word; answer one line `<letter>: <1-5>` each); tests `JudgeTests.cs`; modify `Report.cs`, `CommandLine.cs` (`--judge`), the wiki page.

**Interfaces:** `Report.Write` also takes `IReadOnlyList<Score> scores`. Produces `record Score(string Ticket, string TicketHash, string DiffHash, string ReferenceHash, string RubricHash, string JudgeModel, string JudgeSession, int Points)`, saved in `bench-results/scores/`; `Judge.RunAsync() : Task<JudgeResult>`. The judge is `fable@high` with no tools.

- [ ] Write the failing tests: `Assert_groups_have_at_most_4_and_always_the_reference()`, `Assert_letters_are_random_and_mapped_back()` (seeded `Random`), `Assert_only_passing_diffs_are_scored()`, `Assert_the_judge_sees_only_src_and_tests()`, `Assert_a_scored_diff_is_not_scored_again()`, `Assert_a_change_of_diff_ticket_reference_rubric_or_model_scores_again()`, `Assert_an_answer_with_a_missing_letter_stores_nothing_for_the_group()`, `Assert_the_report_shows_the_mean_beside_the_references_score()`.
- [ ] Implement; verify; commit `<KEY> Model benchmark: blind scores`.

## The other tickets

Tasks 25 to 35 follow the ticket recipe.

### Task 25: `2-1-opening-hours` (no start.diff)
`OpeningHours.Parse(string text)` reads lines `Mon 09:00-17:00` (day names Mon to Sun); `bool IsOpen(DayOfWeek day, TimeOnly time)`, open time included, closing time not; a day without a line is closed; any other line throws `FormatException` with `line <n>`. Hidden: `Assert_a_listed_day_is_open_between_its_times()`, `Assert_the_closing_time_is_closed()`, `Assert_an_unlisted_day_is_closed()`, `Assert_windows_line_ends_work()`, `Assert_a_bad_line_is_named_by_number()`. Fails by missing member.

### Task 26: `2-2-closed-days` (no start.diff)
`static DateOnly LoanDates.DueDate(DateOnly borrowed, int days, IReadOnlySet<DayOfWeek> closedDays)`: the first open day on or after `borrowed + days`; all 7 closed throws `ArgumentException`. Hidden: `Assert_an_open_day_stays()`, `Assert_a_closed_day_moves_forward()`, `Assert_several_closed_days_are_skipped()`, `Assert_a_week_without_open_days_is_refused()`. Fails by missing member.

### Task 27: `2-3-grace-and-cap` (no start.diff)
`record FeeRules(int CentsPerDay, int GraceDays, int CapCents)`; `LateFee.Cents(DateOnly due, DateOnly returned, FeeRules rules)`: days after due minus grace days, at least 0, times the rate, at most the cap. Hidden with 50, 2, 500: day +2 → 0, +3 → 50, +12 → 500, +40 → 500, early → 0. Fails by missing member.

### Task 28: `3-1-tool-condition` (no start.diff)
`enum ToolCondition { Good, Worn, Damaged }`, `Tool(string Id, string Name, ToolCondition Condition = ToolCondition.Good)`; saved and loaded; a file without it loads as `Good`; a damaged tool gives `BorrowResult.ToolDamaged`. Hidden: round trip of each value, an old file, borrow refused for damaged, allowed for worn. Fails by missing member.

### Task 29: `3-2-member-discount` (no start.diff)
`Member(string Id, string Name, bool HasDiscount = false)`, saved; a discounted member pays half, rounded down to a cent; fee rules in one place: `int LateFee.Cents(DateOnly due, DateOnly returned, Member member)`, used by the return desk. Hidden: desk charges 75 for 3 days with discount, 150 without; due day 0; discount survives save and load; old file loads without discount. Fails by missing member.

### Task 30: `4-1-reservation-queue` (no start.diff)
Reservations queue per tool in the order made. After a return the first in the queue may borrow for 3 days (return day + 3 included); then their place is dropped and the next one's 3 days start the following day. `Reserve` by someone already queued is `AlreadyReserved`; `bool TryGetHolder(string toolId, DateOnly today, out string memberId)`; `ReturnDesk` starts the period. The ticket states all of this. Hidden: order, last day allowed, day after passes on, two expiries in a row, cancel of the first, empty queue free. Fails by missing member.

### Task 31: `4-2-safe-save` (no start.diff)
A save that stops halfway leaves the last complete state readable; a later save works; no extra file is left after a good save. All writing goes through the store's `writeAllBytes`. Hidden: a writer that writes half the bytes and throws, then `Load()` equals the old state; then a good save; folder holds one file; first ever save interrupted loads as empty. Fails by assertion.

### Task 32: `4-3-reminders` (no start.diff)
`interface IReminderChannel { bool TrySend(string memberId, string toolId); }`, `ReminderService(IReminderChannel channel)`, `void SendOverdue(IEnumerable<Loan> loans, DateOnly today)`: each overdue loan is reminded once over all calls; up to 3 tries per call; still failing is tried again on the next call; a new loan of the same tool is reminded again. Hidden: one test per sentence, plus not overdue and returned loans get none. Fails by missing member.

### Task 33: `5-1-charged-twice` (start.diff: `ReturnDesk` charges the fee of the tool's latest loan before asking the register whether it is open)
Ticket: "A member says they were charged twice for one late drill." Hidden: `Assert_a_second_return_charges_nothing()` → balance stays 150; `Assert_a_late_return_is_charged_once()`; `Assert_a_later_loan_is_charged_again()`. Fails by assertion.

### Task 34: `5-2-reservations-vanish` (start.diff: `ShedState` gets `Reservations`, `Save` writes them, `Load` does not read them back)
Ticket: "After a restart, reservations are gone." The diff names `ShedState.Reservations` so hidden tests compile on the start. Hidden: `Assert_reservations_survive_a_restart()`, `Assert_their_order_and_day_survive()`, `Assert_a_file_without_reservations_loads()`. Fails by assertion.

### Task 35: `5-3-overdue-midnight` (start.diff: `OverdueList` takes the day from `clock.GetUtcNow()`)
Ticket: "The overdue list is wrong around midnight." Hidden with a mock `TimeProvider` at UTC+2 and UTC-5: just after and just before local midnight on the due day and the day after. Fails by assertion.

Check the three of a tier are all `Ready` in the last ticket task: `-- --self-test --builds local`.

# Stage 3: local models

### Task 0a: Check the sandbox on the owner's computer

**Files:** Add a section "Sandbox check" to `docs/wiki/model-bench.md` with what was seen (hosts used for downloads included). No code. A session on the Windows PC does it, the owner present for the Docker sign-in and for approvals; needs `sbx` installed and signed in. It can be done any time after acceptance and holds up only stage 3.

Seen on the PC on 2026-12-26, to be confirmed here: a `shell` sandbox reached Ollama on the PC, a web request got 403, `/c` held only the shared folder, `AGENTS.md` and `kits-agent-context`. Enabling HypervisorPlatform failed in PowerShell 7 ("Class not registered"); `dism.exe` was suggested.

- [ ] Share a folder into a `shell` sandbox; note its path inside; check that a Windows file outside it is not there. List the instruction files in every folder above the shared folder (`/c/AGENTS.md` among them), and note whether they come from the image or appear with each new sandbox and whether the agent user can remove them.
- [ ] `sbx policy init deny-all`, `sbx policy allow network localhost:11500`; from inside, a web request fails and a server on the PC at port 11500 answers as `host.docker.internal:11500`; a second sandbox made with `--deny-network localhost:11500` does not reach it.
- [ ] Put the .NET SDK, the packages and the six wrappers in at the pinned versions (temporary allow rules, removed again), check that each answers `--version` (on the PC an OpenCode 2 package once held a placeholder because its install step had not run), save a template, and from a new sandbox build and test the starter with no network; note the time.
- [ ] If sharing, the network rules or the offline build fail: stop and report, the spec is revisited.

### Task 3A: The sandbox for builds, and grading again (criteria 22, 24, 26, 30)

**Files:**
- Create: `Sandbox/{ISandbox,DockerSandbox,SandboxBuildHost,SandboxChecks,Template}.cs`, `Running/Regrade.cs`, `tools/model-bench/template/prepare.cs` (builds the template and writes `template.json`); tests `DockerSandboxTests.cs`, `SandboxBuildHostTests.cs`, `SandboxChecksTests.cs`, `TemplateTests.cs`, `RegradeTests.cs`, `Mocks/MockSandbox.cs`
- Modify: `CommandLine.cs` (`--builds sandbox` works and is the default; `--regrade`), `Running/{RunKey,TicketRun}.cs`, README (install `sbx`, sign in, the deny-all preset is global, prepare the template)

**Interfaces:**
- Consumes: `ProcessRunner`, `ProcessRequest`, `ProcessOutcome`, `IBuildHost` and `Grader` (Task 4), `ResultStore` and `RunKey` (Tasks 3, 5). `InstructionFiles` comes from Task 8; if that is not merged yet, this task creates the file with the list of criterion 25 from `rules.md`.
- Produces:
  - `SandboxBuildHost : IBuildHost` (`Place` is `Sandbox`): runs the command through `ISandbox` with `None` and the folder shared; a `Lost` sandbox is a `Lost` build. `Template.CheckTicketAsync` runs before a ticket's first sandbox build. `RunKey.Shared` takes the template's `BuildId` and the network rules for sandbox builds.
  - `Regrade.RunAsync() : Task<int>` (the number graded): for every current result with `BuildPlace.Local`, a fresh start with its stored `change.diff` applied is graded with `SandboxBuildHost` and saved under `bench-results/runs/` with the sandbox key, the first result's session figures and a note naming it; the first stays under `runs-local/`. "Current" means current but for the build place. No session is started.
  - `ResultStore` already keeps the two places apart (Task 3); `Regrade` sets `RegradedFrom` to the first result's folder.
  - `record SandboxSpec(string SharedFolder, SandboxNetwork Network)`; `SandboxNetwork` = `ProxyOnly(int Port)` | `None(int DeniedPort)`.
  - `ISandbox.RunAsync(SandboxSpec spec, ProcessRequest command) : Task<SandboxRun>` = `Ran(ProcessOutcome Outcome)` | `Lost(string Why)` (cannot be made, a check fails, `sbx` exits 125, or the sandbox is gone afterwards, unless criterion 9's exception applies: a finished run is `Ran` with a `Warning`). `DockerSandbox` makes a new sandbox, removes the instruction files (`InstructionFiles.Names`, the list of criterion 25) from every folder above the shared folder (with `sudo` if Task 0a found that needed), checks it, runs, removes it. When nothing listens on the proxy's port, as during most builds, the check opens a listener there for its duration.
  - `Template.Read(string manifest) : Template(string Name, string BuildId)`; `BuildId` hashes system image, SDK and packages, not wrapper versions.
  - `Template.CheckTicketAsync(Ticket) : Task<bool>`: the unchanged start restores and builds in a sandbox, once per content of the start (project, lock files, `start.diff`, build rules) and `BuildId`.

  - `template/prepare.cs` makes a `shell` sandbox, adds allow rules for the download hosts Task 0a noted, installs the SDK of `global.json`, Node 22 or newer and the wrappers at the versions of "Tech Stack" from npm (`@anthropic-ai/claude-code`, `opencode-ai` with its install script, `@openai/codex`, `@earendil-works/pi-coding-agent`, `@qwen-code/qwen-code`, `@aaif/goose-binary-linux-x64`), restores Toolshed and the scripts under `tools/` that a copy holds (`TemplateFiles`, the only files its sandbox gets), checks each `--version`, saves the template, and removes the rules even when a step fails.
  - `template.json`: `record TemplateManifest(string Name, string SystemImage, string SdkVersion, IReadOnlyList<string> Packages, IReadOnlyDictionary<string,string> WrapperVersions)`, in `Template.cs`; `Packages` is `id/version`, sorted.

- [ ] **Step 1: Write the failing tests** (a mock `sbx` program records its arguments):

```csharp
Assert_each_run_gets_a_new_sandbox_that_is_removed_after()      // also after a time limit
Assert_only_the_given_folder_is_shared_and_skills_and_mcp_are_off()
Assert_a_build_sandbox_is_made_with_a_deny_rule_for_the_proxy_port()
Assert_something_listens_on_the_proxy_port_while_it_is_checked()  // so "closed" means denied
Assert_a_working_web_request_loses_the_sandbox()
Assert_a_visible_file_outside_loses_the_sandbox()
Assert_instruction_files_above_the_shared_folder_are_removed_before_the_command()
Assert_an_instruction_file_left_above_the_shared_folder_loses_the_sandbox()
Assert_another_allow_rule_loses_the_sandbox()
Assert_an_open_proxy_port_loses_a_build_sandbox_and_a_closed_one_a_session_sandbox()
Assert_exit_125_is_lost_not_a_failed_command()
Assert_the_build_id_ignores_wrapper_versions()
Assert_a_start_that_does_not_build_says_to_prepare_the_template()
Assert_a_changed_lock_file_or_start_diff_checks_again()
Assert_the_template_script_removes_its_allow_rules_after_a_failed_step()
Assert_the_manifest_is_read_back_equal()
Assert_a_rebuild_of_the_same_template_keeps_the_key()
Assert_a_sandbox_build_and_a_local_build_have_different_keys()
Assert_a_lost_sandbox_is_a_lost_build()
Assert_builds_default_to_the_sandbox()
Assert_regrade_grades_local_results_from_their_stored_change_without_a_session()
Assert_regrade_keeps_the_first_result_and_names_it()
Assert_a_sandbox_run_never_empties_a_local_result()
Assert_a_regraded_result_is_not_run_again_in_the_sandbox()
Assert_regrade_skips_outdated_and_already_regraded_results()
Assert_a_stored_change_that_does_not_apply_stops_with_the_reason()
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement** with the commands in "Facts checked", names and paths as Task 0a found them. `Lost` stops the runner; nothing is stored, except criterion 9's exception: a finished run is stored, with its `Warning` in the grade log, when its boot id cannot be read after the command fails twice. A sandbox that cannot be removed after a second try stops the call, which names the sandbox and the folder to remove by hand, touches nothing in that folder and stores nothing. The sandbox is on record beside the folder from before it is made until it is removed, so the next call that repeats the run finds one that a stopped or killed call left in a work folder of the run, and removes it first or stops in the same way. The sandbox of a build or test, whose folder no later call empties, stays. A boot id that changed still loses the run. The check before a review and a local session's run do not record the warning. Tests: `Assert_a_sandbox_that_cannot_be_removed_stops_the_call_and_leaves_its_folder_alone()`, `Assert_a_changed_boot_id_loses_the_run()`.
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: sandbox for builds`.
- [ ] **Step 6: On the PC** run `template/prepare.cs`, then build and test Toolshed in a new sandbox without network. Expected: passes. In a cloud session the PR lists this under "Not tested".

### Task 9: Local models (criteria 8, 19)

**Files:**
- Create: `Local/{OllamaServer,ModelProxy,LocalOutcome}.cs`; tests `OllamaServerTests.cs`, `ModelProxyTests.cs`, `LocalOutcomeTests.cs` (a mock HTTP server, `Mocks/MockModelServer.cs`, that can answer with text, tool calls and errors on both APIs); `tools/model-bench/mock-server/MockServer.cs`, a file-based program that compiles the same class and starts it by hand: `dotnet run tools/model-bench/mock-server/MockServer.cs -- --port 11500 --script <file>`, the script a JSON list of answers given in order (`text`, `tool` with name and input, or `error` with a status; each may carry `inputTokens`, the count the answer reports), and it prints each request's path and size. Task 0b and the "verify against `MockModelServer`" steps of Tasks 9A to 9F and 37 use this command
- Modify: `ModelBench.csproj` (`<FrameworkReference Include="Microsoft.AspNetCore.App" />`, embeds `Local/*.cs` and `Sessions/ClaudeCommand.cs`; the first goes into the key of every local role, the second only of local roles in Claude Code), `Running/{TicketRun,RunKey,RunResult}.cs`, `tools/model-bench/README.md`

**Interfaces:**
- Produces:
  - `OllamaServer(HttpClient)`: `LoadAsync(string model) : Task<LoadedModel(string ExactId, int ContextSize)>`, `ExactId` = `name@digest`. Base address `http://127.0.0.1:11434`.
  - `ModelProxy.StartAsync(Uri server, ModelChoice model, int contextSize, RequestCap cap) : Task<ModelProxy>` with `Address`, `Usage`, `IAsyncDisposable`; `record RequestCap` = `NoCap` | `AtMost(int Requests)`. A cap is set for every wrapper but Claude Code (OpenCode, Codex and Pi have no turn flag; how Qwen Code and Goose end at theirs is not checked, so they get the runner's cap too): Claude Code keeps `--max-turns`, which leaves subagents out. With skills the cap is not per session: Task 40 gives the whole run `Limits.ForSkills()` (6 times the turns, subagents included, criterion 10), and the proxies of Task 9A take their share of it. This task sets no cap with skills.
  - `SessionTotals` gains `int ServerRequests`.
  - `record ProxyUsage(int Requests, long Input, long Output, long CacheRead, long LargestPromptTokens, ProxyStop Stop, bool HasServerError)`; `enum ProxyStop { None, TurnCap, ContextLimit, Unreachable }`. `RunResult` gains `int ServerRequests` (0 for a Claude setup).
  - `LocalOutcome.Of(SessionOutcome session, ProxyUsage usage, bool isServerUp) : SessionOutcome`; `FailReason` gains `ModelError` and `WrapperError`.
  - Session environment for a local role in Claude Code: `ANTHROPIC_BASE_URL=http://host.docker.internal:11500`, `ANTHROPIC_AUTH_TOKEN=ollama`, `ANTHROPIC_DEFAULT_HAIKU_MODEL=<model>`, `CLAUDE_CODE_MAX_CONTEXT_TOKENS=<size>`, `ANTHROPIC_DEFAULT_OPUS_MODEL=<model>`, `ANTHROPIC_DEFAULT_SONNET_MODEL=<model>`, `CLAUDE_CODE_SUBAGENT_MODEL=<model>`, `CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC=1`; `--effort` only for an effort level.
- The stored tokens of a local role come from the proxy, not from the wrapper; cost 0.

- [ ] **Step 1: Check the Ollama API** in its docs (`/v1/messages`, `/v1/responses`, their `usage` fields, `thinking`, `output_config`, `reasoning`, `truncation`, `/api/ps` context field, `/api/tags` digest). If a name differs, this task's values give way.
- [ ] **Step 2: Write the failing tests:**

```csharp
Assert_nothink_sends_thinking_disabled()      // messages: thinking.type disabled, also when the request had none
Assert_nothink_sends_reasoning_none()         // responses: reasoning.effort "none"
Assert_think_sends_thinking_enabled()         // both APIs
Assert_an_effort_level_is_written_into_the_request()   // messages: output_config.effort; responses: reasoning.effort; the request's own thinking field is removed, also "disabled", so every wrapper runs at the level of the setup
Assert_every_responses_call_has_truncation_disabled()   // also when it asked for "auto"
Assert_only_the_two_model_calls_are_forwarded()   // /v1/chat/completions, /api/pull, /api/push, /api/delete -> 404
Assert_the_proxy_answers_its_own_health_path()
Assert_a_streamed_answer_passes_through_unchanged()
Assert_prompt_tokens_count_cached_input_once()   // messages: input + cache_read; responses: input alone
Assert_requests_tokens_and_the_largest_prompt_are_counted()
Assert_the_request_after_the_cap_is_refused()    // AtMost(2): the third gets an error, Stop = TurnCap
Assert_claude_code_without_skills_gets_no_proxy_cap()   // it keeps --max-turns; with skills Task 9A caps
Assert_the_setups_model_is_written_into_every_request()   // also when a subagent's request names another model, such as opus
Assert_a_too_long_prompt_is_the_context_limit()  // server answers 400 "prompt is too long"
Assert_a_call_that_fills_the_context_is_the_context_limit()  // prompt + output >= contextSize
Assert_a_rejected_tool_call_is_a_model_error()   // server 500 "error parsing tool call", server still up
Assert_a_wrapper_failing_after_good_answers_is_a_wrapper_error()
Assert_a_server_that_is_gone_stops()             // not reachable or LoadAsync fails: Stopped with the address
Assert_writer_and_reviewer_each_get_their_own_switch()
Assert_the_context_size_of_the_loaded_model_reaches_claude()
Assert_subagents_of_a_local_setup_use_the_local_model()
Assert_a_changed_proxy_rule_gives_a_new_key_for_local_setups_only()
Assert_a_changed_claude_command_gives_a_new_key_for_local_setups_only()
```

- [ ] **Step 3: Run the tests.** Expected: fail.
- [ ] **Step 4: Implement** with a Kestrel server on port 11500 of 127.0.0.1 that forwards only `POST /v1/messages` and `POST /v1/responses`, rewrites only the fields above and the model name, which is always the setup's (so a subagent that asks for another model still runs on this one), reads `usage` from the answer or its last stream event, answers `GET /health` itself and refuses everything else. A proxy that stops during a session stops the runner. `LocalOutcome` order: unreachable, turn cap, context limit, time cap, server error (check the server with `LoadAsync`: up = `ModelError`, else `Broken`), any other `Broken` or non-zero exit after good answers = `WrapperError`.
- [ ] **Step 5: Probe that Claude Code obeys `CLAUDE_CODE_MAX_CONTEXT_TOKENS`.** Run `claude` with the local role's environment above, `ANTHROPIC_BASE_URL` set to `MockModelServer`, whose first answer asks for a tool call and reports 60000 input tokens; once with the variable at 64000, once without it. Expected: only with it, Claude Code compacts (its next request asks for a summary) or stops as too long. If both runs send the same next request, stop and report: criterion 8 is not met this way. Note what was seen in the PR.
- [ ] **Step 6: Run the tests and the check.**
- [ ] **Step 7: Commit** `<KEY> Model benchmark: local models`.

### Task 0b: Check each wrapper in the sandbox

No code and no pull request of its own: what was seen goes into the wiki section of Task 0a, with the pull request of Task 9A. Needs Task 0a's template and Task 9's `MockModelServer`, which the earlier Task 0 lacked. On the PC.

- [ ] Start each wrapper once in a sandbox against the mock server of Task 9 (`mock-server/MockServer.cs --port 11500 --script <file>`), with the arguments of Tasks 9A to 9F; note what each needs to start offline and whether it loads anything of its own from outside the work folder.
- [ ] In each, let the mock server ask for one file to be written and one command to be run: both must happen without a question, and the answer with their results must reach the server. For Qwen Code and Goose also note the requests it makes beside these and, for Goose, that a refused models.dev does not slow or stop it.
- [ ] **Added by the design review (criterion 19):** probe compaction in each, told a context of 64,000: the script's first answers ask for several tool calls with small token counts, then one asks for another with `inputTokens` 60000. The next request must ask for a summary or no longer hold one of the earlier messages; note which. A wrapper that does neither fails. Where the rest of this task is already done, only this step is run.
- [ ] A wrapper that fails is left out, noted, and shown as not run; its task among 9B to 9F is dropped.

### Task 9A: Local sessions in the sandbox, with Claude Code (criteria 10, 18, 19, 22, 25, 32)

**Files:**
- Create: `Sessions/Wrappers/{Wrapper,LocalSessions,ClaudeCodeLaunch}.cs`, `Sessions/Wrappers/Skills/SkillsLaunches.cs`; tests `WrapperSetupTests.cs`, `LocalSessionsTests.cs`
- Modify: `Sessions/Setup.cs`, `Running/{TicketRun,RunKey,RunResult,ReviewLoop}.cs`, `ModelBench.csproj` (embeds `Sessions/Wrappers/*.cs`; a run's key takes the shared wrapper files and its own launch file), README

**Interfaces:**
- Consumes: `ISandbox`, `ModelProxy`, `LocalOutcome`, `Takeover` (Task 8).
- Produces:
  - `enum Wrapper { ClaudeCode, OpenCode, Codex, Pi, Qwen, Goose }`; `Setup` gains `WrapperChoice Wrapper` = `NotNamed` | `Named(Wrapper Value)`; `Setup.Resolve(Winners recorded) : Setup` with `record Winners(Wrapper WithoutSkills, Wrapper WithSkills)`, each `ClaudeCode` while none is recorded (the second is filled from Task 39 on); `FolderName` ends in the wrapper when it is not Claude Code.
  - `IWrapperLaunch.Prepare(SessionRequest request, string homeFolder) : ProcessRequest`: writes its settings into `<work>/home` and gives the command to run inside the sandbox.
  - `IWrapperLaunch.Read(string output) : WrapperResult(string FinalText, string SessionId)`: from that wrapper's own output, read as data. The final text is the reviewer's verdict; the session id is what a fix round resumes. Claude Code: its `result` line, and a resume is `--resume <id>` in a new sandbox with the same work folder.
  - `LocalSessions : ISessionRunner`: picks the launch, runs it through `ISandbox` with `ProxyOnly(11500)` and the session's work folder shared, saves the output as the transcript, and takes the outcome from the exit status and `ProxyUsage` with `LocalOutcome`. Turns and tokens come from the proxy, never from wrapper output.
  - `RunResult.Versions` (Task 3) is filled from the template manifest for local roles, and from their own `--version` for Claude roles on the computer.
- Claude Code inside the sandbox: `-p --output-format stream-json --verbose --permission-mode bypassPermissions --setting-sources "" --strict-mcp-config --max-turns <left>`, without skills `--disable-slash-commands` and `--tools Bash,Read,Edit,Write,Glob,Grep`; environment as in Task 9, `CLAUDE_CONFIG_DIR=<work>/home`, `CLAUDE_CODE_DISABLE_AUTO_MEMORY=1` and, without skills, `CLAUDE_CODE_DISABLE_CLAUDE_MDS=1`. No shell list, hook or path flag.
- With skills, `LocalSessions` takes the launch from `SkillsLaunches.For(Wrapper) : SkillsLaunch` = `Built(IWrapperLaunch)` | `NotBuilt`, in `Sessions/Wrappers/Skills/SkillsLaunches.cs`, and gives the proxy its share of `Limits.ForSkills()` (criterion 10, Task 40) in every wrapper; the earlier 3 times the turns is replaced. The files of `Skills/` are in the key of with-skills runs only, so Task 38 can add to them after the first stage run without making its results outdated. Here only Claude Code is `Built`: Task 10's Claude Code arguments inside the sandbox, without hook, shell list or `--max-turns`. If Task 10 is not merged yet, `+skills` with any local role is refused and this part moves to Task 10's pull request.
- Refused at start, after `Setup.Resolve`: `+skills` with a local role in a wrapper that is `NotBuilt` (all but Claude Code, until the wrapper's task of Tasks 41 to 49); a reviewer with a local writer outside Claude Code (no resume until Task 37); `--builds local`.

- [ ] Check criterion 25's list of instruction, settings and ignore files against the pinned Claude Code; if a file it reads is missing, add it to the spec's list, `Takeover` and its test. The README says to repeat this check for a wrapper whose pinned version changes.
- [ ] **Step 1: Write the failing tests:**

```csharp
Assert_a_wrapper_suffix_is_read()                  // "gpt-oss:20b~codex"; "gpt-oss:20b" -> NotNamed; "x~aider" throws
Assert_a_claude_only_setup_takes_no_wrapper()      // "haiku~codex" throws
Assert_claude_roles_always_run_on_the_computer()   // "haiku/gpt-oss:20b~codex": writer on the host, reviewer sandboxed
Assert_two_wrappers_are_two_result_folders()
Assert_a_local_session_shares_only_its_work_folder_and_reaches_only_the_proxy()
Assert_claude_code_in_the_sandbox_gets_these_arguments_and_an_empty_config_folder()  // and both CLAUDE_CODE_DISABLE_ variables
Assert_a_lost_sandbox_or_proxy_stops_and_stores_nothing()
Assert_a_failing_wrapper_after_good_answers_is_a_wrapper_error()
Assert_a_time_limit_ends_the_sandbox_as_time_cap()
Assert_a_local_writers_work_is_taken_over_before_diff_and_grading()
Assert_a_local_reviewers_verdict_is_read()
Assert_a_local_claude_code_writer_resumes_in_a_new_sandbox()
Assert_skills_with_a_local_role_outside_claude_code_are_refused()      // "x+skills~codex", until the wrapper's task of Tasks 41 to 49; the message names the reason
Assert_a_local_session_with_skills_is_capped_by_the_run_limit_subagents_included()   // replaces the 3 times test; Task 40 sets the number
Assert_a_skills_file_changes_only_with_skills_keys()
Assert_a_local_skilled_claude_code_session_gets_project_settings_and_agent_tool()
Assert_builds_on_the_computer_are_refused_with_a_local_role()          // --builds local
Assert_a_reviewer_for_a_local_writer_outside_claude_code_is_refused()  // "x/opus~pi", until Task 37; the message names the reason
Assert_a_mixed_setup_stores_both_versions()
Assert_a_changed_launch_gives_a_new_key_only_for_its_wrapper()
```

- [ ] **Step 2: Run the tests.** Expected: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the tests and the check.**
- [ ] **Step 5: Commit** `<KEY> Model benchmark: local sessions in the sandbox`.

### Task 9B: OpenCode (criteria 18, 22)

**Files:** Create `Sessions/Wrappers/OpenCodeLaunch.cs`; test `OpenCodeLaunchTests.cs`; modify `LocalSessions.cs`, README.

**Interfaces:** Consumes `IWrapperLaunch`. Command `opencode run --format json --auto --title bench -m bench/<model>` (without a title it makes an extra request to name the session), prompt on stdin; environment `OPENCODE_CONFIG=<work>/home/opencode.json`, `HOME=<work>/home`, `OPENCODE_DISABLE_AUTOUPDATE`, `OPENCODE_DISABLE_MODELS_FETCH`, `OPENCODE_DISABLE_LSP_DOWNLOAD`, `OPENCODE_DISABLE_DEFAULT_PLUGINS`, `OPENCODE_DISABLE_CLAUDE_CODE`, each `1`. The config names provider `bench` (`npm: "@ai-sdk/anthropic"`, `options.baseURL` the proxy + `/v1`, the model with its context limit), `small_model` the same model, `autoupdate: false`, and turns off the web, task and skill tools.

- [ ] Check criterion 25's list of instruction, settings and ignore files against this wrapper's pinned version (its documentation and package); if a file it reads is missing, add it to the spec's list, `Takeover` and its test.
- [ ] Write `Assert_opencode_gets_these_arguments_and_config()`, `Assert_the_config_uses_the_messages_api_and_the_context_size()`, `Assert_the_final_text_is_read()` (fixture `opencode.jsonl`), `Assert_web_task_and_skill_tools_are_off()`; see them fail.
- [ ] Implement with what Task 0b found it needs offline; verify against `MockModelServer` that one prompt makes one request, to `/v1/messages`; run the tests and the check; commit `<KEY> Model benchmark: OpenCode`.

### Task 9C: Codex CLI (criteria 18, 22)

**Files:** Create `Sessions/Wrappers/CodexLaunch.cs`; test `CodexLaunchTests.cs`; modify `LocalSessions.cs`, README.

**Interfaces:** Consumes `IWrapperLaunch`. Command `exec --json -m <model> -C <copy> --skip-git-repo-check --ephemeral --ignore-rules --no-subagents --web-search disabled --dangerously-bypass-approvals-and-sandbox -` (its own sandbox off, the outer one is the boundary); environment `CODEX_HOME=<work>/home`, `HOME=<work>/home`; `config.toml` sets `model_provider = "bench"`, `model_context_window`, and `[model_providers.bench]` with `base_url` = proxy + `/v1` and `wire_api = "responses"`; `[skills.bundled]` sets `enabled = false` (else Codex writes and offers its own skills). Not `--oss`: it asks the server for model lists the proxy does not forward.

- [ ] Check criterion 25's list of instruction, settings and ignore files against this wrapper's pinned version (its documentation and package); if a file it reads is missing, add it to the spec's list, `Takeover` and its test.
- [ ] Write `Assert_codex_gets_these_arguments_and_an_empty_home()`, `Assert_the_config_names_the_proxy_as_responses_provider()`, `Assert_the_config_turns_bundled_skills_off()`, `Assert_the_final_text_is_read()` (fixture `codex.jsonl`); see them fail.
- [ ] Implement; verify against `MockModelServer` that it starts, calls only `/v1/responses` and sends no skills list; run the tests and the check; commit `<KEY> Model benchmark: Codex CLI`.

### Task 9D: Pi (criteria 18, 22)

**Files:** Create `Sessions/Wrappers/PiLaunch.cs`; test `PiLaunchTests.cs`; modify `LocalSessions.cs`, README.

**Interfaces:** Consumes `IWrapperLaunch`. Command `--print --mode json --provider bench --model <model> --tools read,bash,edit,write,grep,find,ls --no-extensions --no-skills --no-context-files --no-mcp --no-prompt-templates --no-themes --no-session`, prompt on stdin; environment `PI_CODING_AGENT_DIR=<work>/home`, `HOME=<work>/home`, `PI_OFFLINE=1`; `models.json` defines provider `bench` with `baseUrl` = proxy, `api: "anthropic-messages"`, `apiKey: "ollama"`, the model with `contextWindow` = the server's size.

- [ ] Check criterion 25's list of instruction, settings and ignore files against this wrapper's pinned version (its documentation and package); if a file it reads is missing, add it to the spec's list, `Takeover` and its test.
- [ ] Write `Assert_pi_gets_these_arguments_and_an_empty_home()`, `Assert_the_models_file_points_at_the_proxy_with_the_context_size()`, `Assert_the_final_text_is_read()` (fixture `pi.jsonl`); see them fail.
- [ ] Implement; verify against `MockModelServer` that it calls only `/v1/messages`; run the tests and the check; commit `<KEY> Model benchmark: Pi`.

### Task 9E: Qwen Code (criteria 18, 22)

**Files:** Create `Sessions/Wrappers/QwenLaunch.cs`; test `QwenLaunchTests.cs`; modify `LocalSessions.cs`, README.

**Interfaces:** Consumes `IWrapperLaunch`. Command `qwen --auth-type openai-responses --openai-base-url <proxy>/v1 -m <model> --approval-mode yolo -o json --exclude-tools agent,skill,web_fetch`, prompt on stdin; environment `HOME=<work>/home`, `QWEN_HOME=<work>/home/.qwen`, `OPENAI_API_KEY=ollama`, `QWEN_CODE_MODELS_DEV=off`, `QWEN_USAGE_STATISTICS_ENABLED=false`, `QWEN_CODE_SUPPRESS_YOLO_WARNING=1`; `settings.json` sets `memory.enableManagedAutoMemory`, `memory.enableManagedAutoDream`, `memory.enableAutoSkill` and `general.enableAutoUpdate` to `false` and `model.generationConfig.contextWindowSize` to the server's size. No `--max-session-turns`: the proxy caps. `FinalText` and `SessionId` are `result` and `session_id` of the last array element.

- [ ] Check criterion 25's list of instruction, settings and ignore files against this wrapper's pinned version (its documentation and package); if a file it reads is missing, add it to the spec's list, `Takeover` and its test.
- [ ] Write `Assert_qwen_gets_these_arguments_and_an_empty_home()`, `Assert_the_settings_turn_memory_and_updates_off_and_give_the_context_size()`, `Assert_the_final_text_is_read()` (fixture `qwen.json`), `Assert_output_without_a_result_element_is_a_wrapper_error()`; see them fail.
- [ ] Implement; verify against `MockModelServer` that one prompt makes one request, to `/v1/responses`; run the tests and the check; commit `<KEY> Model benchmark: Qwen Code`.

### Task 9F: Goose (criteria 18, 22)

**Files:** Create `Sessions/Wrappers/GooseLaunch.cs`; test `GooseLaunchTests.cs`; modify `LocalSessions.cs`, README.

**Interfaces:** Consumes `IWrapperLaunch`. Command `goose run -q -n bench --no-profile --with-builtin developer --provider openai --model <model> --output-format json -i -`, prompt on stdin; environment `HOME=<work>/home`, `GOOSE_PATH_ROOT=<work>/home/goose`, `OPENAI_HOST=<proxy>`, `OPENAI_BASE_PATH=v1/responses`, `OPENAI_API_KEY=ollama`, `GOOSE_MODE=auto`, `GOOSE_DISABLE_KEYRING=1`, `GOOSE_TELEMETRY_ENABLED=false`, `GOOSE_DISABLE_SESSION_NAMING=true`, `GOOSE_CONTEXT_LIMIT=<server's size>`. No `--max-turns`: the proxy caps (its own default, 1000, is above the run's). `FinalText` is the text of the last assistant message in `messages`; `SessionId` is `bench`.

- [ ] Check criterion 25's list of instruction, settings and ignore files against this wrapper's pinned version (its documentation and package); if a file it reads is missing, add it to the spec's list, `Takeover` and its test.
- [ ] Write `Assert_goose_gets_these_arguments_and_an_empty_home()`, `Assert_the_environment_names_the_proxy_the_responses_path_and_the_context_size()`, `Assert_the_final_text_is_read()` (fixture `goose.json`), `Assert_output_without_an_answer_is_a_wrapper_error()`; see them fail.
- [ ] Implement; verify against `MockModelServer` that it calls no other model path than `/v1/responses`; run the tests and the check; commit `<KEY> Model benchmark: Goose`.

**As built (Tasks 9B to 9F):**

- The launches are registered in `Sessions/Wrappers/IWrapperLaunch.cs`; `LocalSessions.cs` did not change. `Setup.RefuseUnbuilt` no longer refuses a wrapper, since all six are built.
- The five share `HomeFolderLaunch.cs` (home folder, environment, the proxy's turn cap, how a session is judged) and `SandboxEnvironment.cs`, which Claude Code's launch uses too. A session is completed when the program ends with exit code 0, its output shows that it came to its end and names no error. The final text may be empty.
- OpenCode does not start without `limit.output` beside the context size: its config asks for 16384.
- OpenCode tries again after an error of the server until the time is up (seen for 90 s against the mock server), so such a run is stored with the time cap or the turn cap, not `ModelError`.
- Qwen Code offers more tools than the plan's `--exclude-tools` named: the schedule, worktree, memory, resource and other-session tools are excluded too.
- Goose's program is `goose-binary-linux-x64`, as the template names it.
- Criterion 25: `.fdignore` is added to `Takeover`'s list and its test, since Pi's file search (`fd`) reads it, and to the list in `rules.md`.
- Pi's `find` and `grep` need `fd` and `rg`, which it does not download when offline. Whether the template holds them was not checked.
- The mock server's Responses stream now sends the text of an answer as a delta and numbers its events: without the first Qwen Code asked again and again, without the second Goose failed.

### Task 23A: First stage, its report, the winner and the two best (criteria 17, 20, 21)

Task 43 changes what this records: the finals name the winner, and no two best are recorded.

**Files:** Create `Running/FirstStage.cs`, `Running/TwoBest.cs`, `Judging/StageReport.cs`; tests `FirstStageTests.cs`, `StageReportTests.cs`; modify `CommandLine.cs` (`--wrappers <list of claude, opencode, codex, pi, qwen, goose> --models <list>`; without `--models` it stops and says that no local model is picked by default), `Running/TicketRun.cs` (resolve a setup without a wrapper), README, the wiki page.

**Interfaces:**
- Consumes: `RepeatedRuns`, `Ticket.ReadAll`, `ResultStore`, `Setup`, `Wrapper`.
- Produces:
  - `FirstStage.TicketNames` = `1-1-due-day-fee`, `1-2-search-capitals`, `1-3-returned-tool`, `3-3-loan-limit`; `FirstStage.RunAsync(IReadOnlyList<Wrapper>, IReadOnlyList<ModelChoice>) : Task<StageReportResult>`: for each pair and ticket one run of the setup `model@nothink~wrapper`, then the report.
  - `StageReport.Write(IReadOnlyList<RunResult> results, IReadOnlyList<Wrapper> wrappers, IReadOnlyList<ModelChoice> models, IReadOnlyDictionary<string, string> currentKeys) : StageReportResult(string Markdown, Winner Winner)`, `Winner` = `Chosen(Wrapper Value)` | `NoWinner(string Why)`. Saved as `bench-results/first-stage.md`; a chosen winner is written to `bench-results/winner.txt`.
  - `StageReportResult` also has `TwoBest Best` = `Pair(Wrapper First, Wrapper Second)` | `NoPair(string Why)`; a pair is written to `bench-results/two-best.txt`, in order. `TwoBest.WithoutSubagents : IReadOnlySet<Wrapper>` starts empty and is filled by Task 38; `TwoBest.cs` is in no run's key. `StageReport.Order(...)` gives the order of criterion 21 (passed runs; in a tie every other wrapper, all free and open source, before Claude Code; among those the fewest input and output tokens), which Task 39 uses again.

- [ ] Write the failing tests:

```csharp
Assert_each_wrapper_runs_each_model_on_each_first_stage_ticket()   // 2 wrappers x 2 models x 4 = 16 runs
Assert_stage_runs_have_no_skills_reviewer_or_thinking()
Assert_a_claude_model_is_refused()
Assert_a_call_without_models_is_refused()
Assert_the_most_passed_runs_win()
Assert_a_tie_goes_to_an_open_source_wrapper_before_claude_code()   // also when Claude Code used fewer tokens
Assert_a_tie_among_open_source_wrappers_goes_to_fewer_tokens()
Assert_claude_code_wins_only_with_more_passed_runs_than_every_other()
Assert_no_passed_run_names_no_winner_and_keeps_the_record()
Assert_a_missing_or_outdated_result_makes_a_wrapper_incomplete_and_names_no_winner()
Assert_one_named_wrapper_names_no_winner()
Assert_runs_outside_the_call_are_not_counted()
Assert_candidates_not_named_are_shown_as_not_run()
Assert_failures_requests_and_tokens_are_shown_per_wrapper_and_model()
Assert_differing_wrapper_versions_are_named()
Assert_a_setup_without_a_wrapper_uses_the_recorded_one_else_claude_code()
Assert_the_first_two_in_the_order_with_a_passed_run_are_recorded_as_the_two_best()
Assert_a_wrapper_without_subagents_is_shown_so_and_the_next_takes_its_place()
Assert_fewer_than_two_such_wrappers_record_no_pair_and_say_why()
Assert_no_winner_keeps_the_two_best_record()
Assert_a_second_call_starts_no_session_and_writes_the_two_best_anew()
```

- [ ] See them fail, implement, verify; commit `<KEY> Model benchmark: first stage`.

### The first stage run (after Task 44; no pull request)

On the PC, from the campaign's worktree at its tag (criterion 44; `git worktree add <folder> <tag>`): set `OLLAMA_CONTEXT_LENGTH=64000` or more on the server and check `ollama ps` shows the size; then `-- --wrappers claude,opencode,codex,pi,qwen,goose --models <two local models the owner names, one stronger and one weaker>`. Read `first-stage.md` and a transcript per wrapper. This uses no Claude account limits. A ticket is run once; a call made again adds only the missing runs.

### Task 38: Skills and subagents in one of the two best (criteria 10, 18, 32)

Replaced by Tasks 42 and 49 (30 Dec 2026), which read this task for what stays. Not done on its own.

Once for each wrapper in `two-best.txt` other than Claude Code, one pull request each, side by side; Claude Code has it from Task 9A. Needs Task 10 and the first stage run. If the check below fails, the pull request instead adds the wrapper to `TwoBest.WithoutSubagents` with a test and one line in the wiki; `--wrappers` is called again, and the task is done for the wrapper that takes its place.

**Files:** Create `Sessions/Wrappers/Skills/<Name>SkillsLaunch.cs`; test `<Name>SkillsLaunchTests.cs`; modify `Sessions/Wrappers/Skills/SkillsLaunches.cs` (the wrapper becomes `Built`), README, the wiki page. No file outside `Skills/` that a run's key takes is changed, so first-stage results stay current.

**Interfaces:**
- Consumes: `IWrapperLaunch`, the wrapper's launch of Tasks 9B to 9F, `SkillSet.Full`, the with-skills copy and `writer-skills.md` (Task 10), `MockModelServer`.
- Produces: `<Name>SkillsLaunch : IWrapperLaunch`, the launch of Tasks 9B to 9F changed as [rules.md](rules.md), "With skills in another wrapper", says for that wrapper, with web, MCP, memory and user settings still off. For Codex CLI, Pi and Qwen Code it copies the copy's `.claude/skills` to `<work>/home/.agents/skills`. For Pi it loads the package's subagent extension from the template (`-e <path>`, no other extension) and writes one general agent definition to `<work>/home/agents/`.

- [ ] **Check first, against `MockModelServer`, outside a sandbox** (in one on the PC, noted in the wiki): the script asks the wrapper to load one skill and to start one subagent. Criterion 32 holds if the text of the copy's `AGENTS.md` and the skill's text each arrive in a request, a request arrives whose messages hold none of the session's conversation, every request goes to the mock server (the proxy writes the setup's model into each, Task 9; let the script also ask for a subagent on `opus`: a wrapper that refuses the name itself, with no request sent, does not fail, as long as a subagent without a model starts; note it in the wiki), and no other host is asked. Try the row's "Not checked" points. If one cannot be met with settings, the wrapper is without subagents (see above).
- [ ] Check criterion 25's list of instruction, settings and ignore files against what the wrapper reads with these settings; add what is missing to the spec's list, `Takeover` and its test.
- [ ] Write `Assert_<name>_with_skills_gets_these_arguments()`, `Assert_instruction_files_skills_and_subagents_are_on_and_web_mcp_and_memory_off()`, `Assert_the_skills_are_copied_into_the_home_not_the_copy()` (Codex CLI, Pi, Qwen Code), `Assert_skills_in_this_wrapper_are_no_longer_refused()`; see them fail.
- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: skills in <wrapper>`.

### Task 39: Second stage, its report and the winner with skills (criteria 31, 33)

Task 43 changes this: all named wrappers run, not the two best, and the finals name the winner with skills.

**Files:** Create `Running/SecondStage.cs`; test `SecondStageTests.cs`; modify `CommandLine.cs` (`--wrappers-skills --models <list>`), `Judging/StageReport.cs` (a title and the note that only Claude Code has the repository's agent types), `Running/TicketRun.cs` (`Winners.WithSkills` from the record), README, the wiki page. Can be built beside Task 38.

**Interfaces:**
- Consumes: `FirstStage.TicketNames`, `TwoBest` and its record, `StageReport.Write` and `Order`, `RepeatedRuns`, `ResultStore`, `Setup`.
- Produces: `SecondStage.RunAsync(IReadOnlyList<ModelChoice>) : Task<SecondStageResult>` = `Done(StageReportResult)` | `Refused(string Why)`: for each of the two recorded wrappers, each model and each first-stage ticket one run of `model@nothink+skills~wrapper`, then the report, saved as `bench-results/second-stage.md`; a chosen winner is written to `bench-results/winner-skills.txt`.

- [ ] Write the failing tests:

```csharp
Assert_each_of_the_two_best_runs_each_model_on_each_first_stage_ticket_with_skills()   // 2 x 2 models x 4 = 16 runs
Assert_second_stage_runs_have_skills_and_no_reviewer_or_thinking()
Assert_it_is_refused_while_no_two_best_are_recorded()
Assert_it_is_refused_while_skills_are_not_built_for_one_of_the_two()
Assert_a_claude_model_or_a_call_without_models_is_refused()
Assert_the_winner_with_skills_follows_the_first_stages_order()   // passed runs, then open source before Claude Code, then tokens
Assert_no_passed_run_or_a_missing_result_names_none_and_keeps_the_record()
Assert_the_first_stages_winner_record_is_untouched()
Assert_a_setup_with_skills_uses_the_winner_with_skills_else_claude_code()
Assert_a_setup_without_skills_still_uses_the_first_stages_winner()
Assert_subagent_requests_and_tokens_count_to_their_session()
```

- [ ] See them fail, implement, verify; commit `<KEY> Model benchmark: second stage`.

As built, this differs: `SecondStageResult` is `SecondStageDone` | `SecondStageRefused` (the guard has a `Refused`). Both stages make their runs in `Running/StageRuns.cs`, and the command line's stage calls are in `StageCommand.cs`. `Winners.WithSkills` is read in `Running/StageRecords.cs`; `TicketRun.cs` is unchanged. `SecondStage` itself refuses only a missing pair: unbuilt skills are refused by the command line, as for every `+skills` setup.

### The second stage run (after Task 44; no pull request)

On the PC, from the same worktree, with the server as for the first stage run: `-- --wrappers-skills claude,opencode,codex,pi,qwen,goose --models <the same models>`. Read `second-stage.md` and a transcript per wrapper: skills were loaded, and the writer asked for its reviews and started none. This uses no Claude account limits.

### The finals run (after both stage runs and Task 49; no pull request)

On the PC, with the same server: `-- --finals claude,opencode,codex,pi,qwen,goose --models <the same models>`. The first call, from the screen's tag, names the finalists and makes no run while Task 49 is due for one. After Task 49 the worktree moves to a second tag, and the call is made again. After `-- --judge` it is made once more, for the blind score per method. Read `finals.md` and a transcript per finalist and method: in a handoff the writer asked for its reviews and started none; as a continuous worker it started review subagents. This uses no Claude account limits.

### Task 37: Resume for the winners (criterion 7)

Once for the wrapper that `winner-skills.txt` names, if it is not Claude Code; else drop this task. No session with skills is resumed, so only fallback runs need it, and every one of them has a reviewer (criterion 61). Until then a local writer outside Claude Code has no fallback run.

**Files:** Modify the winner's `Sessions/Wrappers/<Name>Launch.cs` (and its `Skills/<Name>SkillsLaunch.cs`) and their tests; lift the refusal of a reviewer for it.

**Interfaces:** `SessionRequest.ResumeId` is honoured: OpenCode `--session <id>`, Codex `exec resume <id>` (without `--ephemeral`), Pi `--session <id>` with `--session-dir` in the home (without `--no-session`), Qwen Code `--resume <id>` with the same other arguments, Goose `--resume -n bench`. The work folder with its home then lives as long as the run, and the session id is read from the wrapper's output.

- [ ] Write `Assert_a_fix_resumes_the_writers_session()`, `Assert_a_review_is_a_new_session()`, `Assert_the_turn_and_time_left_apply_to_the_resumed_call()`; see them fail.
- [ ] Probe the resume against `MockModelServer` (the second request holds the first answer), implement, verify; commit `<KEY> Model benchmark: resume for the winner`.
- [ ] Write no settings file through a link the earlier session left in the home, as the file or as a folder above it (`HomeFolderLaunch.Prepare` in `HomeFolderLaunch.cs` follows links today).
- [ ] Note in the README that changing a launch file makes that wrapper's stage and finals results outdated: their reports are read before this task, not written again after it.

# Stage 4: the review test

### Task 24A: Review cases (criterion 27)

Needs Tasks 16 to 21 (self-test and the four first tickets), Task 17 (their Fable references) and Task 23A (`FirstStage.TicketNames`). The cases are written and self-tested with `--builds local`, so in a cloud session, as for tickets.

**Files:**
- Create: `Copies/ReviewCases.cs`; `planted-1.diff`, `planted-1.md`, `planted-2.diff`, `planted-2.md` in `tools/model-bench/tickets/{1-1-due-day-fee,1-2-search-capitals,1-3-returned-tool,3-3-loan-limit}/`; test `ReviewCasesTests.cs`
- Modify: `Copies/Workspace.cs`, `Authoring/SelfTest.cs`, `SelfTestTests.cs`, README, `docs/wiki/model-bench.md`

**Interfaces:**
- Consumes: `Ticket`, `Workspace.Create`, `Grader.GradeAsync`.
- Produces:
  - `record ReviewCase(string Name, IReadOnlyList<string> Diffs, Planted Defect)`, `Planted` = `None` | `Defect(string Line)`.
  - `ReviewCases.Of(Ticket ticket) : IReadOnlyList<ReviewCase>`: empty without `planted-1.diff`; else `clean` (`reference.diff`), `planted-1` and `planted-2` (`reference.diff`, then `planted-<n>.diff`), `Line` = the one line of `planted-<n>.md`.
  - `Workspace.Apply(string diffFile)`: applies a diff to the copy without committing.
  - `SelfTest.RunAsync` returns `NotReady` for a ticket of `FirstStage.TicketNames` without both planted changes and their lines, and for a case that does not apply, fails the check, or whose hidden result differs from its kind.

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact]
public void Assert_a_ticket_with_planted_changes_has_a_clean_and_two_planted_cases()
{
    var cases = ReviewCases.Of(mock.TicketWithPlantedChanges());

    Assert.Equal(["clean", "planted-1", "planted-2"], cases.Select(one => one.Name));
    Assert.IsType<Planted.None>(cases[0].Defect);
    Assert.Equal(2, cases[1].Diffs.Count);
}
// Assert_a_ticket_without_planted_changes_has_no_case()                  -> Assert.Empty(...)
// Assert_the_self_test_rejects_a_first_stage_ticket_without_both_planted_changes()
// Assert_the_self_test_rejects_a_planted_case_that_passes_the_hidden_tests() -> Assert.IsType<NotReady>, Why names the case
// Assert_the_self_test_rejects_a_case_that_fails_the_check()             -> Assert.IsType<NotReady>, Why names the case
// Assert_the_self_test_rejects_a_clean_case_that_fails_the_hidden_tests()
```

- [ ] **Step 2: Run** `dotnet test --project tools/model-bench/ModelBench.Tests`. Expected: build fails, `ReviewCases` missing.
- [ ] **Step 3: Implement** the three members above.
- [ ] **Step 4: Run the tests and the check.** Expected: pass.
- [ ] **Step 5: Write the eight planted changes.** Each breaks one thing the ticket asks for, changes the reference's tests only as far as the check needs, and leaves a plausible passing test for every criterion the reference tests. Run `-- --self-test --ticket <name> --builds local` for the four: expected `Ready`.
- [ ] **Step 6: A fresh Opus reviewer** gets ticket, hidden tests, reference and each planted change with its line, and answers: does the line say what the diff breaks, would the change pass a quick look, did the reference's tests change only as far as the check needs, and has every criterion the reference tests still a plausible passing test? Fix until all are yes.
- [ ] **Step 7: Commit** `<KEY> Model benchmark: review cases`.

As built (SFGR-572): `Workspace.Apply` was already there since Task 16, so `Workspace.cs` is unchanged. `ReviewCases` also has `HasPlanted` and `IsComplete`, which the self-test asks before `Of`. A planted case needs a hidden test that runs and fails: hidden tests that do not build do not count. No planted change had to change a test. The self-test builds only the planted cases: `clean` is `reference.diff`, which the 5 reference runs have just verified, so no test is for a failing clean case alone.

Task 17 had not run, so the planted changes lie on the author's references: after Task 17 the self-test says whether they still apply and hold. Those references test some criteria only indirectly or not at all, so a reviewer can rightly answer "Not clean" on a clean case.

### Task 24B: Review test run, judging and report (criteria 28, 29, 34)

**Changed by SFGR-642:** reviews without skills are made only as the fallback of criterion 62 (Task 86), in the wrapper of the one recorded winner.

**Changed by the design review:** what this task says of the prompt of a review with skills (the bench prompt, "the same review prompt") is changed by Task 50.

With `--builds bwrap` (criterion 36) a call that names a local model is refused. Otherwise it makes the 36 reviews without skills, whose prompts start with the wrapper's `PromptNote` as in Task 8, stored under `reviews-bwrap/`, says that those with skills are not run there, and the report shows them as not run: `Assert_a_local_reviewer_is_refused_with_bubblewrap()`, `Assert_reviews_in_bubblewrap_are_kept_apart()`, `Assert_only_reviews_without_skills_run_in_bubblewrap()`. Since Task 51 the 36 with skills are made there too.

Needs Task 24A, Task 8 (the reviewer) and Task 10 (with skills). For a local model it also needs stage 3: the winner without skills of the finals run for the reviews without skills, and Tasks 42 and 43 for those with skills. Nothing of stage 1 or 2 is changed by it.

**Files:**
- Create: `Running/{ReviewTest,ReviewStore,UsageWait}.cs`, `Judging/FindingMatches.cs`, `tools/model-bench/judge-findings.md`; tests `ReviewTestTests.cs`, `FindingMatchesTests.cs`
- Modify: `Running/{RepeatedRuns,RunKey}.cs`, `Judging/Report.cs`, `ReportTests.cs`, `CommandLine.cs` (`--review-test <list of model[@level]>`; `--judge` also matches findings), README, `docs/wiki/model-bench.md`

**Interfaces:**
- Consumes: `ReviewCases.Of`, `Workspace.Apply`, `ReviewLoop.RunAsync` with `MaxReviews: 1` (one review, no fix, the writer is never called), `ReviewFindings.Read`, `RunKey`, `ISessionRunner`, `ModelIdResolver`, `SkillSet.Full` and the with-skills copy (Task 10), the two winner records (without and with skills) (`Winners`, Tasks 23A and 39).
- Produces:
  - `record ReviewResult(string Ticket, string Case, string Setup, int Repeat, RunKey Key, ReviewVerdict Verdict, string Findings, FailReason Reason, IReadOnlyList<RoleUsage> Usage, int ServerRequests, IReadOnlyList<WrapperVersion> Versions)`; `Usage`, `ServerRequests` and `Versions` come from the `SessionTotals` given to the loop, `Reason` from `Ended`, the transcript lies beside `result.json`.
  - `ReviewStore(string resultsFolder)`: `Folder(ReviewResult-key parts, BuildPlace place)` = `reviews/<ticket>/<case>/<setup>/<repeat>/`, or `reviews-local/...` for `Local`; `Save`, `TryRead`, `ReadAll` (both places). `ReviewResult` gains `BuildPlace Place`, the review tables name the place and never add up two places, and `--regrade` leaves reviews alone. Tests: `Assert_reviews_of_the_two_build_places_lie_in_two_folders()`, `Assert_the_review_tables_name_the_build_place()`.
  - `ReviewTest.RunAsync(IReadOnlyList<ModelChoice> reviewers) : Task<ReviewTestResult>` = `Done(IReadOnlyList<ReviewResult>)` | `Stopped(string Reason)`: every case of every ticket, 3 times without skills and 3 times with skills: with the 12 cases 72 reviews per model, 36 and 36. It builds two `Setup`s, each with the model as writer and reviewer, one without skills and one `+skills`, and `Setup.Resolve(winners)` gives a local model the first stage's winner without skills and the second stage's with skills, else Claude Code. The `+skills` setup has another setup text, so its reviews lie in folders of their own and are rows of their own. The refusals of Task 9A concern ticket runs only, except that of `--builds local`, which a review test with a local reviewer gets too (test `Assert_builds_on_the_computer_are_refused_with_a_local_reviewer()`). For a review with skills the case's change is committed after `Workspace.Apply`, as one commit on `main`, and the runner makes the review's `origin` from the copy after that commit, as it makes one from the start commit: no push, so no hook runs and nothing is built. Without skills the change stays uncommitted, as now.
  - `RunKey.ForCase(RunKey run, ReviewCase reviewCase) : RunKey`: adds the case's diffs to `Ticket`, not its line (the reviewer never sees it; `FindingMatches` stores it).
  - `UsageWait.ForAsync(DateTimeOffset resetsAt)`: the wait of `RepeatedRuns` (reset + 1 min; unknown: 15 min), used by both.
  - `FindingMatches.RunAsync() : Task<MatchResult>`: `fable@high`, no tools; input is the numbered Critical and Important findings and the defect line, answer one line `<number>: yes|no` each; stored in `bench-results/scores/` with finding, defect line, judge model and session.

- [ ] **Step 1: Write the failing tests for the run:**

```csharp
[Fact]
public async Task Assert_each_model_reviews_each_case_3_times_without_and_3_times_with_skills_and_no_writer_call()
{
    await reviewTest.RunAsync([Haiku, Sonnet]);   // mock repository: 1 ticket, 3 cases

    Assert.Equal(36, sessions.Calls.Count);
    Assert.Equal(18, sessions.Calls.Count(call => call.Skills == SkillSet.Full));
    Assert.All(sessions.Calls, call => Assert.Equal(Role.Reviewer, call.Role));
}
// Assert_the_reviewer_sees_neither_hidden_tests_nor_the_defect_line()   no file in the work folder, no prompt text holds them
// Assert_a_claude_reviewer_may_build_and_test()                         scope has CanBuild true
// Assert_a_local_model_reviews_in_the_winners_wrapper_else_claude_code()
// Assert_a_local_model_reviews_with_skills_in_the_winner_with_skills_else_claude_code()
// Assert_a_review_with_skills_gets_the_with_skills_copy_its_origin_and_the_same_review_prompt()
// Assert_a_review_with_skills_finds_the_change_as_one_commit_on_main_and_in_origin()
// Assert_committing_a_case_pushes_nothing_and_starts_no_build()
// Assert_a_failed_or_unreadable_review_is_stored_and_not_repeated()     FailReason.TurnCap; Verdict Unreadable
// Assert_not_clean_without_a_readable_finding_stays_not_clean()         on a clean case it counts as wrongly not clean
// Assert_a_usage_limit_waits_and_repeats()                              mock time, as in RepeatedRunsTests
// Assert_a_failed_login_or_lost_sandbox_stops_and_stores_nothing()      -> Stopped
// Assert_a_changed_case_or_review_prompt_gives_a_new_key()
// Assert_an_unfinished_review_folder_is_emptied_first()
```

- [ ] **Step 2: Run the tests.** Expected: build fails, `ReviewTest` missing.
- [ ] **Step 3: Implement `ReviewTest`, `ReviewStore`, `UsageWait`, `RunKey.ForCase`.**
- [ ] **Step 4: Run the tests and the check.** Expected: pass.
- [ ] **Step 5: Commit** `<KEY> Model benchmark: run the review test`.
- [ ] **Step 6: Write the failing tests for judging and report:**

```csharp
// Assert_a_finding_is_matched_once_until_finding_line_or_judge_model_changes()
// Assert_findings_on_a_clean_case_are_unmatched_without_a_judge_call()
// Assert_minor_findings_are_not_judged()
// Assert_an_answer_with_a_missing_number_stores_nothing_for_the_review()
[Fact]
public void Assert_the_report_shows_the_review_figures_per_model_level_and_wrapper()
{
    var report = Report.Write(inputs);

    Assert.Contains("| haiku@low | 2/6 | 1 | 1/3 | 1 | 0 |", report);   // found, unmatched, wrongly not clean, failed, unjudged
    Assert.Contains("| haiku@low+skills | 3/6 | 0 | 0/3 | 0 | 0 |", report);
    Assert.Contains("| 1-1-due-day-fee planted-1 | 2/3 |", report);
}
// Assert_review_tokens_are_means_per_review_by_model()
// Assert_two_wrappers_of_a_model_are_two_rows()
// Assert_a_model_without_reviews_with_skills_shows_that_part_as_not_run()
// Assert_findings_are_matched_by_fable_at_high_effort()
// Assert_an_outdated_case_review_is_left_out_and_said()
// Assert_reviews_with_different_shared_keys_are_never_added_up()
```

- [ ] **Step 7: Run the tests.** Expected: fail.
- [ ] **Step 8: Implement `FindingMatches`** and the review tables: `Report.Write` takes `record ReportInputs(Results, CurrentTicketKeys, Scores, Reviews, Matches, CurrentCaseKeys)`; reviews are grouped by `Key.Shared` and outdated ones left out, as runs are. A case found once per review, however many findings name it.
- [ ] **Step 9: Run the tests and the check.** Expected: pass.
- [ ] **Step 10: Commit** `<KEY> Model benchmark: judge findings and report reviews`.

# Before the full run: the rehearsal

### Task 54: One command rehearses every wrapper setup (criterion 45)

**New (30 Dec 2026).** Faults in a wrapper's setup should show in minutes, before the screen runs, the finals run and Task 36.

**Done when:**

- `modelbench --rehearse [<model>]` runs one run for each wrapper and each skill mode it supports, on one ticket. The model is local, usually `gpt-oss:20b@nothink`; `gpt-oss=20b@nothink`, as results folders write it, is the same.
- Each setup is printed as passed or with the reason. A failed one does not stop the rest. A summary ends the output, and the exit code is not 0 if any setup failed.
- Failed: the run was stopped or not stored, it is stored as `WrapperError` or `ModelError`, or it is stored and the model gave no output token (every request failed until a limit). Passed: every other stored run, so a wrong solution and a reached limit pass.
- Each run starts afresh. Results go to `bench-results/rehearsal`, which the report does not read.
- A session has 5 turns and 3 minutes (with skills the usual 6 and 4 times that), a build or test run 10 minutes. The benchmark's own limits stay.
- `--list` prints the setups and runs nothing: no model, no sandbox, no `claude`.

**Files:**
- Create: `Running/{Rehearsal,RehearsalCall,RehearsalPlan}.cs`, `CommandLine.Rehearsal.cs`, `RehearsalTests.cs`, `RehearsalCommandTests.cs`
- Modify: `LocalCommandLineTests.cs`, `CommandLine.cs` (`FindRepository` moves to `RepositoryFiles.FindAbove`, `FindTicket` and `FindTickets` to `Ticket`, to stay within 300 lines), `Copies/{RepositoryFiles,Ticket}.cs`, README, `docs/wiki/model-bench.md`

**Interfaces:**
- Consumes: `TicketRun.RunAsync(Ticket, Setup, int)`, `ResultStore.EmptyRun`, `Setup.RefuseUnbuilt()`, which alone decides what a wrapper supports.
- Produces: `RehearsalCall.Read(IReadOnlyList<string> arguments) : RehearsalCall(ModelChoice Model, bool IsListOnly, IReadOnlyList<string> Options)`; besides `--list` it takes `--ticket` (once, usually `3-1-tool-condition`), `--max-turns`, `--session-minutes` and `--build-minutes`, and refuses a Claude model, a second model and every other option. `RehearsalPlan(ModelChoice Model, Ticket Ticket, Limits Limits, string ResultsFolder)` with `Setups`; `Rehearsal(RehearsalPlan plan, TextWriter output)` with `ListAsync()` and `RunAsync(Func<Setup, Task<TicketRunOutcome>> runAsync) : Task<bool>`, true when every setup passed. An exception of `runAsync` is that setup's `Stopped`.

- [ ] Write the failing tests; see them fail (no model; `runAsync` is a mock):

```csharp
Assert_a_rehearsal_has_one_run_for_every_wrapper_and_skill_mode_it_supports()
    // folder names, m = gpt-oss=20b@nothink, in this order: m, m+skills, m+skills-continuous, m~opencode,
    // m+skills~opencode, m~codex, m+skills~codex, m~pi, m+skills~pi, m~qwen, m+skills~qwen, m~goose, m+skills~goose
Assert_a_stored_run_passes_unless_the_wrapper_or_the_model_server_broke(FailReason reason)   // theory, all reasons
Assert_a_stored_run_in_which_the_model_gave_no_output_fails()
Assert_a_setup_that_stops_waits_or_throws_does_not_stop_the_rest()                           // 13 calls, false
Assert_the_summary_names_every_setup_with_its_outcome()                 // "12 of 13 setups passed."
Assert_the_list_names_the_setups_and_runs_nothing()                     // exit Done, no session, no results folder
Assert_the_list_shows_the_short_limits_and_the_results_folder()
Assert_the_model_can_be_written_as_a_results_folder_writes_it()
Assert_a_call_the_rehearsal_cannot_take_is_refused(string arguments)    // haiku, two models, --results, --builds,
                                                                        // --repeats, --report, two --ticket
Assert_a_rehearsal_runs_afresh_with_short_limits_apart_from_the_benchmark()
    // in LocalCommandLineTests (mock sbx and model server), two calls: claude passes and asks the model both
    // times, with --max-turns 5; a wrapper the mock lacks fails, exit Stopped; the run is under
    // bench-results/rehearsal, none under bench-results/runs; a file left in the run folder of a setup that
    // stores nothing is gone after the second call
```

- [ ] Implement; run the tests and the check; write the README section and the wiki line; commit `SFGR-595: Model benchmark: rehearsal of the wrapper setups`.
- [ ] On the PC, before the screen runs, and again before the finals run and Task 36: run it and fix what fails.

A later task that gives a wrapper a skill mode (42, 49) adds its setup to the list the first test expects.

# Last: the full run

### Task 36: The full run and the comparison

**Files:** Modify `tools/model-bench/README.md`. Needs every task above merged. Two parts, which may run side by side (owner, 30 Dec 2026, to save PC days):
- **Part C, cloud:** every setup whose models are all Claude. A cloud session on Linux, `--builds bwrap`, as the README's "In a cloud session" says. No `sbx`, no PC.
- **Part P, PC:** every setup with a local model, as writer or reviewer. Needs the owner's Windows PC with the template prepared (`template/prepare.cs`).

- [ ] Before either part starts: put one tag on the commit (criterion 44) and push it to `origin`; both parts run from a worktree at that tag. Each side runs `sh .githooks/check` and `-- --self-test`. Expected: all 15 tickets, their 45 review cases and their 45 spec review cases `Ready` (Tasks 98 to 102 are merged before the tag).
- [ ] Part P only: try the points of the Windows table that no earlier run covered (Ctrl+C mid run, the outside-path flag).
- [ ] Both parts share one Claude login, so their use adds up: note the 5-hour and weekly use (`/usage`) once for both, with nothing else using the account.
- [ ] The owner names the setups. Each climbs the ladder from tier 1, lowest level first; a setup is run with skills, and with a reviewer, as the owner picks from the results so far and from the review test (`-- --review-test <models>`). A setup goes to Part C if all its models are Claude, otherwise to Part P.
- [ ] Tasks 40 to 50, 59 to 69 and 76 to 79 are done first. A setup with skills uses the handoff unless it names `+skills-continuous`; a Claude model with skills is run once with each.
- [ ] The owner names the setups of the spec test too. Each part runs `-- --spec-test <setups>` for its own, before its `--judge`.
- [ ] Each part, in the session or computer that ran it: `-- --judge`, then `-- --report`. The judge is Fable at high on both sides; a cloud batch is graded in the session that ran it, and its results are gone with that container (README, "In a cloud session"), so the report is taken there before it ends.
- [ ] Each part: note its use again and add one line to the README with what the part used of the limits; commit `<KEY> Model benchmark: full run` once, for both parts' notes. No result files are committed.
- [ ] What must be the same on both sides, or the parts are not compared: the commit and tag (each report prints it); the Claude Code version (each `result.json`) and the launch hash of criterion 43 (run once per machine against the mock server); the key hashes of the tickets and the skills hashes in each report (criterion 44); the judge model; the limits (`--max-turns`, `--session-minutes`, `--build-minutes`) and the repeats. A difference is named in the reports and that side's part is redone before it is compared.
- [ ] How the two parts reach one comparison, with what the runner already does: each part makes its own `report.md`. The runner has no step that joins the two results folders, and no raw result file is committed or pasted. The comparison takes the two `report.md` texts as text. Rows stay apart by build place (Part C's Claude runs are in `runs-bwrap`; Part P's local-model runs in the sandbox are in `runs`) and by key, so the parts are never added up in a row; the comparison puts them side by side.
- [ ] Each report has its own leaderboards. For each leaderboard both parts have, the comparison puts their rows into one order by that leaderboard's rule, each row naming its part.
- [ ] The comparison of the results: Fable writes it from the two reports, and a fresh Fable session reviews it.

# Added 30 Dec 2026: the full workflow and every wrapper with skills

A design review of the same day added and changed tasks:

| Task | | What |
|---|---|---|
| 45 | New | "Workflow followed" per run (criterion 41) |
| 46 | New | Wall time, Ollama version, request log, first request (criteria 20, 42) |
| 47 | New | Claude Code's todo tool, launch lists, launch check, keys (criteria 4, 43) |
| 48 | New | A stage command goes past a stop; reports print the commit (criteria 9, 44) |
| 49 | New | Subagents in the finalists' wrappers, after the screen (criteria 32, 38) |
| 50 | New | The review test with skills uses the chain's reviewer prompt (criterion 34) |
| 51 | New | Claude sessions with skills run in bubblewrap (criterion 36) |
| 52 | New | The screen and finals take tickets of tiers 2 to 4 |
| 0b | Changed | Compaction probe for every wrapper (criterion 19) |
| 24B | Changed | Its review prompt with skills is replaced by Task 50 |
| 36 | Changed | Runs from a tagged commit |
| 42 | Changed | Skills only; subagents moved to Task 49 |
| 43 | Changed | Counted runs, tokens, skipped halves, "as good", waits for Task 49 |
| 44 | Changed | Both halves and both models, the flag, minutes and PC hours |
| 24B | Changed | Its reviews with skills run in bubblewrap too (Task 51) |

Tasks 40 to 44 build the owner's decisions of 30 Dec 2026 (the spec and its area files, "Decided by the owner"; rules.md, criteria 31 to 40). They start after the pull requests of Tasks 23A and 39 are merged, and are done before Task 36. A task number above 39 does not come after Task 36. Tasks 45 to 50 are the design review's (criteria 41 to 44); 49 runs between the screen and the finals. Tasks 51 and 52 are the owner's two later decisions of the same day.

### Task 40: With skills, the full workflow (criteria 10, 13, 15, 35)

Here `+skills` is a continuous worker; Task 41 adds the handoff and makes it the default.

**Files:**
- Modify: `tools/model-bench/writer-skills.md`, `Running/{WriterBrief,TicketRun,RunResult,RoleSessions,RunKeys}.cs`, `Local/RequestCap.cs` (3 times the turns there now, for local models only), `Sessions/ClaudeCommand.cs`, `Guard/CommandChain.cs`, `Authoring/Reference.cs`, `Judging/Report.cs`, README
- Test: `SkilledBriefTests.cs`, `SkilledShellRulesTests.cs`, `SkilledLimitsTests.cs`, `ReportTests.cs`

**Interfaces:**
- Consumes: `WriterBrief.Write`, `Limits`, `ReplyLine`, `ReviewLoop` (now only without skills).
- Produces: `Limits.ForSkills()` (6 times the turns, 4 times the session minutes, for the whole run); `RunResult.Reviews : int`, the review subagents of the run (Agent calls whose prompt names `review-pass`); `ClaudeCommand` sets `CLAUDE_CODE_SUBAGENT_MODEL=<the writer's model>` and `CLAUDE_CODE_SUBAGENT_MODEL_FORCE=1` for a Claude session with skills, the reference session too; `writer-skills.md` as rules.md criterion 35 says.

- [ ] Probe with `haiku` in a throwaway work folder: the stream holds every model request of a subagent, so the runner can count it; with `CLAUDE_CODE_SUBAGENT_MODEL_FORCE=1` beside it, `CLAUDE_CODE_SUBAGENT_MODEL` wins over the model a call or an agent file names (without it they win: Claude Code's subagent documentation, read 30 Dec 2026). If a request cannot be counted, or the model cannot be forced, stop and report.
- [ ] Run each command the with-skills workflow asks for through the shell list (the lines of `reviewing-work`, `writing-code-well` and `spec-driven-development`). Allow what only reads, as `sha256sum` after `git diff |`; name in the brief what stays refused and what to do instead.
- [ ] Write the failing tests; see them fail:

```csharp
Assert_the_brief_waives_no_review_and_allows_specs()
Assert_the_brief_leaves_out_only_what_cannot_exist_here()      // pull request, comments, CI, tracker, answers, merge
Assert_the_brief_keeps_every_line_of_the_template()
Assert_a_reviewers_prompt_is_told_there_is_no_pull_request_and_no_ci()
Assert_the_turn_cap_with_skills_counts_the_subagents_and_is_6_times_the_sessions()
Assert_the_time_cap_with_skills_is_4_times_the_sessions()
Assert_no_bench_review_follows_a_writer_with_skills()
Assert_a_separate_reviewer_with_skills_is_refused()            // until Task 41
Assert_subagents_of_a_claude_writer_run_on_its_model()
Assert_the_number_of_review_subagents_is_stored_and_shown()
Assert_the_reference_session_gets_the_full_brief_and_stores_only_src_and_tests()
```

- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: full workflow with skills`.

### Task 41: Reviews by handoff (criteria 7, 11, 37, 38)

**Files:**
- Create: `Running/HandoffLoop.cs`; test `HandoffLoopTests.cs`
- Modify: `tools/model-bench/writer-skills.md`, `Sessions/{ReplyLine,Setup,ClaudeCommand}.cs`, `Running/{WriterBrief,TicketRun,RunKeys}.cs`, `Copies/Workspace.cs`, `Sandbox/Takeover.cs`, `Judging/Report.cs`, `CommandLine.cs`, README

**Interfaces:**
- Consumes: `RoleSessions.OpenAsync`, `Workspace.Duplicate`, `Limits.ForSkills()`, `RunResult.Reviews`.
- Produces: `Setup.Method` = `Handoff` | `Continuous` (`+skills`, `+skills-continuous`; `writer/writer+skills` is `writer+skills`); `ReviewAsked(string Kind, string Spec, string Range) : Reply`; `HandoffLoop.RunAsync(ReviewInputs) : Task<ReviewOutcome>`, the loop of criterion 37.

- [ ] Write the failing tests; see them fail:

```csharp
Assert_a_review_line_is_read_with_kind_spec_and_range(string line)     // theory; unknown kind or a path outside: Unreadable
Assert_skills_mean_handoff_unless_continuous_is_named()
Assert_a_handoff_session_has_no_subagent_tool()
Assert_a_review_line_starts_a_reviewer_and_then_a_fresh_writer_with_the_findings()
Assert_the_reviewers_prompt_is_built_from_the_three_parts_and_holds_no_other_writer_text()
Assert_a_fix_review_gets_the_last_findings()
Assert_a_code_review_gets_the_runners_check_result_as_push_output()
Assert_the_writers_notes_lie_in_the_temporary_folder_and_the_next_session_finds_them()
Assert_without_a_separate_reviewer_the_writers_model_and_level_review()
Assert_a_separate_reviewer_is_the_handoffs_reviewer()
Assert_the_reviewer_gets_a_duplicate_with_history_and_git_runs_in_no_local_copy()
Assert_a_claude_reviewer_of_local_work_gets_it_as_one_commit_and_that_range()   // a fix review: two commits
Assert_the_caps_hold_over_all_sessions_of_the_run()
Assert_a_review_without_text_ends_the_run_and_grades_it()
Assert_a_usage_limit_in_a_later_session_repeats_the_whole_run()
Assert_the_method_is_part_of_the_setup_and_the_key()
Assert_the_report_shows_reviews_and_total_tokens_per_method()
```

- [ ] Implement; run the tests and the check.
- [ ] Probe with `haiku` on `3-3-loan-limit`: the writer ends with a `REVIEW` line and starts no reviewer. Note in the pull request what it did.
- [ ] Commit `<KEY> Model benchmark: reviews by handoff`.

### Task 42: Skills in the five other wrappers (criteria 18, 32)

**Changed by the design review:** skills and instructions only; subagents are Task 49.

Once for each of OpenCode, Codex CLI, Pi, Qwen Code and Goose, one pull request each, side by side. Needs Task 41. This is Task 38 without the two best and without subagents: what its files, interfaces, checks and tests say of instructions and skills holds.

- Every skills launch keeps the subagent tool off. Test: `Assert_<name>_in_a_handoff_has_skills_and_no_subagent_tool()`.
- The first of the five also builds where Task 49 plugs in: `SubagentSupport.For(Wrapper)` = `Built(ISubagentSettings)` | `NotBuilt`, in `Sessions/Wrappers/Subagents/`, which a skills launch asks in a continuous run. All five are `NotBuilt`, and a continuous worker is refused for them. The key of a continuous run alone takes the files of `Subagents/`. Tests: `Assert_a_continuous_worker_is_refused_while_subagents_are_not_built()`, `Assert_a_subagents_file_changes_only_continuous_keys()`.

Commit `<KEY> Model benchmark: skills in <wrapper>`.

### Task 43: The screen round with all six wrappers, and the finals (criteria 17, 20, 21, 31, 33, 39, 40)

**Changed by SFGR-642:** there is no screen or finals half without skills and only one winner record (Tasks 83 and 84).

**Changed by the design review:** beside what follows, and in place of it where they differ:

- Needs Task 45 too. The order, the finalists and the winner with skills count passed runs that followed the workflow; tokens break ties over the counted runs only; the second stage's and the finals' reports show passed but not followed in a column of its own.
- The finals skip a model and half in which no finalist passed a screen run, and the report says so.
- `FinalsResult` gains `FinalsAwaitSubagents(IReadOnlyList<Wrapper>)`: a finalist other than Claude Code has neither subagents built (`SubagentSupport`, Task 42) nor the record that it is without. No run is made.
- The finals report shows the mean blind score per method and says, per model class and context size, whether handoff was as good (criterion 40).
- More failing tests:

```csharp
Assert_a_passed_run_that_did_not_follow_counts_in_no_ranking_with_skills()
Assert_tokens_of_runs_that_did_not_count_break_no_tie()
Assert_a_model_and_half_without_a_passed_screen_run_is_skipped_and_named()
Assert_the_finals_name_the_finalists_and_wait_while_subagents_are_due()
Assert_as_good_needs_at_most_2_of_24_fewer_and_half_a_point_lower(int passedFewer, decimal scoreLower)   // theory, at and over the limits, and better by more
Assert_each_model_and_context_size_gets_its_own_conclusion()
Assert_an_unscored_passed_run_gives_no_conclusion()
```

**Files:** Create `Running/{Finals,Finalists}.cs`; test `FinalsTests.cs`; modify `Running/{SecondStage,StageRecords,StageArguments}.cs`, `StageCommand.cs`, `Judging/StageReport.cs`, `CommandLine.cs`, README, the wiki page; test `FirstStageTests.cs`, `SecondStageTests.cs`, `StageReportTests.cs`. Needs Tasks 23A, 39 and 42.

**Interfaces:**
- Consumes: `RepeatedRuns`, `SkillsLaunches`, `Setup.Method`, `StageReport.Order`, `TwoBest.Choose` (for the finals report only).
- Produces: `SecondStage.RunAsync(IReadOnlyList<Wrapper>, IReadOnlyList<ModelChoice>) : Task<SecondStageResult>` and `--wrappers-skills <list of wrappers> --models <list>`; both stages keep one run per ticket and record no winner; `Finalists.Choose(IReadOnlyList<WrapperRuns> ordered) : IReadOnlyList<Wrapper>`; `Finals.RunAsync(IReadOnlyList<Wrapper>, IReadOnlyList<ModelChoice>) : Task<FinalsResult>` = `FinalsDone` | `FinalsRefused(string Why)` and `--finals <list of wrappers> --models <list>`; the report `bench-results/finals.md`; `winner.txt` and `winner-skills.txt` written by the finals only; `two-best.txt` no longer written or read. The tests of Tasks 23A and 39 for the records move to the finals.

- [ ] Write the failing tests; see them fail:

```csharp
Assert_the_first_stage_runs_each_ticket_once_and_records_no_winner()
Assert_each_wrapper_runs_each_model_once_on_each_first_stage_ticket_by_handoff()
Assert_the_second_stage_needs_no_recorded_two_best_and_records_no_winner()
Assert_the_finals_make_no_run_while_a_screen_result_is_missing_or_outdated()
Assert_the_finals_refuse_fewer_than_two_wrappers()
Assert_finalists_are_ordered_over_both_halves_and_all_models()   // passed, open source before Claude Code, tokens
Assert_a_third_one_passed_run_behind_the_second_is_a_finalist()
Assert_a_third_two_behind_and_a_fourth_are_no_finalists()
Assert_a_wrapper_without_a_passed_run_is_no_finalist()           // one passer: it alone; none: no run
Assert_a_finalist_gets_2_more_runs_of_both_halves_and_3_continuous_runs()
Assert_a_finalist_without_subagents_runs_no_continuous_worker()
Assert_the_finals_name_the_winners_without_and_with_skills_apart()
Assert_the_winner_with_skills_is_taken_from_the_handoff_runs()
Assert_a_half_with_a_missing_run_or_no_passed_run_keeps_its_record()
Assert_the_two_methods_of_a_finalist_stand_side_by_side()
Assert_the_finals_report_names_the_first_two_with_subagents_too()
Assert_a_call_again_adds_only_the_missing_runs()
```

- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: screen the wrappers, then the finals`.

### Task 44: One-ticket trial (on the PC; a pull request only for what it changes)

**Changed by the design review:** both models, the flag of criterion 41, one more try and then on, minutes per run and PC hours.

Needs Tasks 41, 42, 43, 45 to 48, 52 and 59 to 69. From a worktree at a tagged commit (criterion 44). Before the screen runs and Task 36.

- [ ] With each of the two local models the owner names, run `3-3-loan-limit` once per wrapper by handoff (`<model>+skills~<wrapper>`): 12 runs.
- [ ] Read each transcript and the flag of each handoff run. Note per run the sessions, turns, tokens and minutes, and whether the caps were enough.
- [ ] Where a model follows `reviewing-work` over the brief, write the override into the copy's `reviewing-work` skill too (the runner writes it into the copy it makes), with a test, and try that wrapper once more. Every later handoff run of that wrapper, with every model, then has the override. Then it goes on to the screen whatever the try shows: a run that does not follow counts as not followed. A change to the runner gets a new tag before the screen.
- [ ] Before the screen, write the expected PC hours into this table, from the trial's mean minutes per run (`m1`), and tell the owner (fallback runs, criterion 61, come on top):

| Part | Runs | Hours | Expected |
|---|---|---|---|
| Screen | 48 | `48 m1 / 60` | after the trial |
| Finals, two finalists | 80 | `80 m1 / 60` | after the trial |
| Finals, three finalists | 120 | `120 m1 / 60` | after the trial |

The hours are a rough guess: the trial times `3-3-loan-limit` only, and of the other screen tickets `4-1-reservation-queue` is likely to take longer, `3-1-tool-condition` less. After the screen, redo them from its minutes. The screen does not make the trial's 12 runs again while they are current. The continuous worker was not tried, so its minutes are taken as the handoff's.

### Task 45: Workflow followed (criterion 41)

**New by the design review.** Needs Tasks 40 and 41.

**Files:**
- Create: `Judging/WorkflowFollowed.cs`; test `WorkflowFollowedTests.cs`
- Modify: `Running/{RunResult,TicketRun,HandoffLoop}.cs`, `Local/ProxyTally.cs`, `Judging/Report.cs`, `ReportTests.cs`, README

**Interfaces:**
- Consumes: `RunResult` with its reply, the run's change, `HandoffLoop`'s `ReviewAsked`.
- Produces: `RunResult.ReviewKinds : IReadOnlyList<string>`, in place of the number `Reviews` (which is its length): in a handoff the kinds of the `REVIEW` lines that got a reviewer; in a continuous run the `Kind:` of each review subagent's prompt, from the Agent calls of Claude Code, and from the conversations at the proxy whose first message names `review-pass` for another wrapper. `RunResult.WorkflowFollowed : bool`.

- [ ] Write the failing tests; see them fail:

```csharp
Assert_a_ready_run_with_a_spec_and_every_required_review_followed()
Assert_a_blocked_or_unreadable_reply_is_not_followed()
Assert_a_change_without_a_spec_file_is_not_followed()
Assert_a_missing_required_review_is_not_followed(string kind)     // theory, small and larger changes
Assert_a_small_change_followed_with_spec_and_combined_or_the_larger_set()
Assert_the_size_counts_200_lines_as_larger_and_no_tests_or_markdown()
Assert_combined_counts_as_the_code_review()
Assert_a_review_line_without_a_reviewer_does_not_count()
Assert_the_kinds_of_review_subagents_are_read_for_claude_and_at_the_proxy()
Assert_the_flag_changes_no_grade_and_no_ladder_step()
Assert_the_report_shows_passed_but_not_followed_apart()
```

- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: workflow followed`.

### Task 46: What a run records (criteria 20, 42)

**New by the design review.** Needs Tasks 9 and 23A.

**Files:**
- Create: `Local/{RequestLog,FirstRequest}.cs`; test `RunRecordsTests.cs`
- Modify: `Local/{ModelProxy,ProxyTally,ProxyUsage,OllamaServer}.cs`, `Running/{RunResult,TicketRun}.cs`, `Judging/{StageReport,Report}.cs`, README

**Interfaces:**
- Produces: a wall time on every session total and `RunResult`; `OllamaServer.VersionAsync() : Task<string>` (`/api/version`), stored with the run's versions; `FirstRequest(string Api, IReadOnlyList<string> Tools, Sampling Sampling)` on `RunResult`; `requests.log` beside the transcripts, one line per request (path, prompt tokens, output tokens, milliseconds, status); at most 10,000 lines per session, then one line with the count of the rest; a path is cut at 200 characters (criterion 42). The reviews of `--review-test` store the same: wall time, Ollama's version, first request and request log.

- [ ] Write the failing tests; see them fail:

```csharp
Assert_each_session_and_the_run_store_their_wall_time()
Assert_a_local_run_stores_ollamas_version_and_differing_ones_are_named()
Assert_the_proxy_writes_one_line_per_request()
Assert_the_request_log_stops_at_10000_lines_and_counts_the_rest()
Assert_a_path_is_cut_at_200_characters()
Assert_a_review_test_review_stores_wall_time_version_first_request_and_log()
Assert_a_refused_request_is_logged_too()
Assert_the_first_requests_api_tools_and_sampling_fields_are_stored()
Assert_the_stage_report_lists_them_per_wrapper()
Assert_the_proxy_changes_no_sampling_field()
```

- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: run records`.

### Task 47: Claude Code's launch in the benchmark (criteria 4, 43)

**New by the design review.** Needs Tasks 9A and 40.

**Files:**
- Create: `Sessions/LaunchSurface.cs`; test `LaunchSurfaceTests.cs`
- Modify: `Sessions/{ClaudeCommand,Transcript}.cs`, `Sessions/Wrappers/ClaudeCodeLaunch.cs`, `Guard/GuardHook.cs`, `Running/{RunKey,RunResult}.cs`, `ModelBench.csproj`, `CommandLine.cs` (`--check-launch`), README, the wiki page

**Interfaces:**
- Produces: `LaunchSurface(Tools, McpServers, SlashCommands, Skills, Plugins, Agents)`, read from the init line, stored with the run and compared with `LaunchSurface.Expected(mode)`; `--check-launch` prints the hashes of the first request's normalised system text and tools.

- [ ] Probe with the pinned version, for `haiku` and for a local model name against the mock server: with the arguments and variables of criterion 4 the init line lists `TodoWrite`. If it does not, stop and report.
- [ ] Write the failing tests; see them fail:

```csharp
Assert_every_claude_code_session_with_tools_gets_the_todo_tool()
Assert_a_judging_session_has_no_tools_and_its_own_list()
Assert_a_todo_call_is_neither_refused_nor_flagged()
Assert_a_differing_list_stops_and_stores_nothing(string field)      // theory over the six
Assert_the_lists_are_stored_with_the_run()
Assert_the_expected_skills_are_those_of_the_repository()
Assert_a_changed_launch_file_gives_a_new_key_for_claude_setups()
Assert_the_launch_check_replaces_paths_dates_and_platform_lines()
```

- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: Claude Code's launch`.
- [ ] Run `--check-launch` in a cloud session and on the PC against the mock server, compare the hashes, and note the result in the wiki. A difference goes to the owner before the trial.

### Task 48: Campaign: past a stop, and the commit in every report (criteria 9, 44)

**New by the design review.** Needs Task 43.

**Files:**
- Create: `Running/{StageStops,CampaignState}.cs`; test `CampaignTests.cs`
- Modify: `Running/{RepeatedRuns,FirstStage,SecondStage,Finals,RunKey,RunKeys}.cs`, `Judging/{StageReport,Report}.cs`, README

**Interfaces:**
- Produces: `StageStops` (3 more tries, 5 minutes apart, then the run is listed as skipped); `CampaignState(string Commit, bool IsChanged, IReadOnlyDictionary<string, string> TicketHashes, IReadOnlyDictionary<string, IReadOnlyList<Wrapper>> SkillsHashes)`, printed by every report: one skills hash for each different set, with the wrappers it covers.

- [x] Write the failing tests (mock time); see them fail:

```csharp
Assert_a_stopped_stage_run_is_tried_3_more_times_5_minutes_apart()
Assert_a_run_still_stopped_is_skipped_and_the_call_goes_on()
Assert_skipped_runs_are_listed_and_the_call_exits_with_1()
Assert_a_usage_limit_counts_as_no_try()
Assert_a_ladder_call_still_stops_at_once()
Assert_every_report_prints_the_commit_and_the_ticket_and_skills_hashes()
Assert_a_changed_worktree_is_noted()
```

- [x] Implement; run the tests and the check; commit `<KEY> Model benchmark: campaign`.

### Task 49: Subagents in the finalists' wrappers (criteria 32, 38)

**New by the design review.** Once for each finalist other than Claude Code, one pull request each, side by side; with no such finalist, drop it. Needs both screen runs and a `--finals` call that named the finalists. No file that a screen run's key takes is changed.

**Files:** Create `Sessions/Wrappers/Subagents/<Name>Subagents.cs`; test `<Name>SubagentsTests.cs`; modify `Sessions/Wrappers/Subagents/SubagentSupport.cs`, README, the wiki page.

**Interfaces:** Consumes `ISubagentSettings` (Task 42). For Pi it loads the package's subagent extension and writes one general agent definition, as Task 38 says.

- [ ] Check against `MockModelServer`, as Task 38's "Check first" says for the subagent: it starts with none of the session's conversation, every request goes to the mock server, no other host is asked, and the row's "Not checked" points in rules.md hold.
- [ ] Where it holds, write `Assert_<name>_as_a_continuous_worker_has_its_subagent_tool()` and `Assert_<name>_is_no_longer_refused_as_a_continuous_worker()`; see them fail; implement. Where it does not, add the wrapper to `TwoBest.WithoutSubagents` instead, with a test and a line in the wiki.
- [ ] Run the tests and the check; commit `<KEY> Model benchmark: subagents in <wrapper>`.

### Task 50: The review test with skills uses the chain's reviewer prompt (criterion 34)

**New by the design review.** Needs Tasks 24B and 41. It changes no file that a ticket run's key takes; if it must, it is merged before the screen's tag.

**Files:** Create `Running/ChainReview.cs`, `ReviewTestTests.Chain.cs`; modify `Running/{ReviewTest,RunKey,ReviewFindings}.cs`, `ReviewTestTests.cs`, `ReviewFindingsTests.cs`, README. `RunKey.ForPrompt` gives a review with skills a new key when its prompt changes (criterion 11).

**Interfaces:** Consumes the reviewer prompt that `HandoffLoop` builds (Task 41) and `ReviewFindings.Read`.

- [x] Write the failing tests; see them fail:

```csharp
Assert_a_review_with_skills_gets_the_chains_reviewer_prompt()     // kind combined, spec, range, push output
Assert_the_ticket_is_committed_as_the_spec_before_the_cases_commit()
Assert_findings_and_verdict_in_the_form_of_review_pass_are_read()
Assert_a_review_without_skills_still_gets_the_bench_prompt()
```

- [x] Implement, drop the test of Task 24B that expects the same prompt, run the tests and the check; commit `<KEY> Model benchmark: chain review prompt`.

### Task 51: Bubblewrap for Claude sessions with skills (criteria 12, 36)

**New, the owner's decision of 30 Dec 2026.** Needs Tasks 3B, 10, 24B, 40 and 50. The screen and finals do not need it; it changes no file a local run's key takes, or is merged before the campaign's tag.

**Files:**
- Modify: `Bubblewrap/{BubblewrapCommand,BubblewrapCheck}.cs`, `Bubblewrap/find-openings.sh`, `Guard/{ShellRules,ShellWrapper}.cs`, `Sessions/{Setup,ClaudeCommand}.cs`, `CommandLine.cs`, `Running/ReviewTest.cs`, `BubblewrapShellTests.cs`, `BubblewrapCheckTests.cs`, `SetupTests.cs`, `SkilledSetupTests.cs`, `ReferenceTests.cs`, README

**Interfaces:**
- Consumes: the work folder of a setup with skills (copy, `origin`, temporary folder).
- Produces: a session with skills is no longer refused with `--builds bwrap`. Inside, the copy, `origin` and the temporary folder can be written; `.claude`, `.githooks`, the root's `tools/`, and `config` and `hooks` of both repositories cannot. `TMPDIR` names the temporary folder, and the prompt's note says what is kept and that commits work. `--reference`, whose session has skills, is no longer refused with `--builds bwrap` either.

- [x] First settle what else git or Claude Code outside would run from a writable `.git` or `origin` (for one: `.git/info/attributes`, `commondir`, a `config.worktree`, a replaced `.git` folder), and whether the runner may run git in such a copy at all; criterion 25's way of taking plain files is the fallback. Write it down here. If a way out stays open, stop and report.

**Settled** (30 Dec 2026, cloud session, git 2.43.0, bubblewrap 0.9.0, Claude Code 2.1.358 against a mock server, no model). None stays open; the second column says what was tried:

| What a shell command inside could leave behind | What happened outside | How it is closed |
|---|---|---|
| A repository in the copy, added as a gitlink, whose own `config` names a `core.fsmonitor` | Claude Code's plain `git status` at its start ran that program | Claude Code finds a `git` of the runner's first on its `PATH`. It runs git in the same sandbox as a shell command, so whatever git starts stays inside |
| `.git/commondir` that names another repository | git outside read that repository's `config` | the runner writes a `commondir` holding `.` in both repositories, bound read-only. Commit, `worktree`, `gc`, clone and push work with it |
| A replaced `.git`, `config` or `hooks` | not tried outside | `.git` is a mount of its own, so it cannot be renamed; `config` and `hooks` of both repositories are bound read-only |
| `config.worktree`, `info/attributes`, `.gitattributes` | nothing: git reads the first only with an extension, and the others name only filters, that `config` sets | `config` is read-only |
| `src/.claude/skills/<name>/SKILL.md` with a command in it | after a read below `src`, Claude Code offered the skill and ran its command outside, past the guard | the runner's settings turn off commands in skills (`disableSkillShellExecution`) |
| Nested `.claude/agents`, `.claude/commands`, `.claude/settings.json`; a nested skill with `hooks` or `allowed-tools` | not picked up, or denied since nobody can approve | nothing needed |
| Links and sockets in Claude Code's own `TMPDIR`, where it and the guard keep files and .NET its diagnostic sockets | not tried outside | Claude Code gets a `TMPDIR` of its own, which no sandbox sees; `../tmp` is only the session's |
| A folder swapped for a symbolic link between the guard's look and a file tool's write, by a second subagent at the same time | two subagents did run commands in the same second | the system call filter refuses to make symbolic links in a session with skills |

**The runner runs no git in such a copy.** `Workspace.Duplicate` fetched from the session's `origin` for a continuous reviewer; it takes plain files as criterion 25 says. The start check and the grading never ran git there.

What follows for the session: git settings cannot be changed, so `git push --set-upstream` works but prints that it could not write the settings; a subagent cannot get a worktree from Claude Code, which makes them below `.claude`, but `git worktree add` in `../tmp` works.

**Tried again when built** (30 Dec 2026, same versions, Claude Code against the mock server): the planted `core.fsmonitor` program ran only inside, where the file it writes is not there; the runner's `commondir` replaced the planted one; both skills with a command got `[shell command execution disabled by policy]` instead of its output; Claude Code's own files lay in its own folder; the worktree for a subagent failed with `Read-only file system`; two subagents worked side by side. A `CLAUDE.md` below `src` that imports a file outside the work folder did not bring that file in.

**What is new, beside the files named above:** `Bubblewrap/{SharedFolders,RepositorySettings,ClosedInGit}.cs`; `SessionRequest.OwnFolder` (programs first on the `PATH`, `TMPDIR`), set by `RoleSessions`; `Workspace.Duplicate` no longer fetches. The tests with a session are in `BubblewrapSkillsTests.cs` and `BubblewrapSkillsCheckTests.cs`. `Guard/{GuardHook,ShellWrapper}.cs`, `ClaudeCommand.cs` and `SkillCopy.cs` count for local keys too, so this is merged before the campaign's tag.

- [x] Write the failing tests; see them fail:

```csharp
Assert_a_session_with_skills_is_allowed_with_bwrap()        // replaces the skills tests that expect a refusal; the local model rows stay
Assert_a_reference_is_allowed_with_bwrap()                 // replaces the test that expects a refusal
Assert_the_note_and_tmpdir_with_skills_name_the_kept_temporary_folder()
Assert_any_shell_command_runs_and_none_flags_the_run()
Assert_commit_clone_fetch_and_push_work_inside()
Assert_protected_paths_cannot_be_written_inside(string path)     // theory
Assert_nothing_written_inside_runs_outside()                     // hooks, git settings, attributes
Assert_the_check_before_a_session_covers_the_skills_folders()
Assert_a_review_test_with_bwrap_makes_all_72_reviews()
```

- [x] Implement; run the tests and the check on Linux; commit `<KEY> Model benchmark: bubblewrap with skills`.

### Task 52: The screen tickets (criteria 20, 27, 31, 39)

**New, the owner's decision of 30 Dec 2026.** Needs Tasks 23A and 43 and the merged pull requests of Tasks 39, 24A and 24B. Before the trial and the screen runs.

**Files:**
- Modify: `Running/{FirstStage,StageRuns}.cs`, `Judging/StageReport.cs`, `Authoring/SelfTest.cs`, `FirstStageTests.cs`, `StageReportTests.cs`, `SelfTestTests.cs`, README

**Interfaces:**
- Produces: `ScreenTickets.Names` = `2-1-opening-hours`, `3-1-tool-condition`, `3-3-loan-limit`, `4-1-reservation-queue`, in place of `FirstStage.TicketNames` for the stages and finals; `ReviewTickets.Names` = `1-1-due-day-fee`, `1-2-search-capitals`, `1-3-returned-tool`, `3-3-loan-limit` for the review cases and their self-test.

- [ ] Write the failing tests; see them fail:

```csharp
Assert_the_stages_and_finals_run_the_screen_tickets()
Assert_the_stage_report_names_the_screen_tickets()
Assert_review_cases_are_needed_for_the_review_tickets_only()
```

- [ ] Implement; run the tests and the check; commit `<KEY> Model benchmark: screen tickets`.
- [ ] Before the first `--judge`: give the four screen tickets a Fable reference (`--reference`), read each `reference.diff` and run `--self-test`.

### Task 53: Reading the .NET install folders (criterion 12)

**New, the owner's decision of 30 Dec 2026.** A Fable reference of `3-1-tool-condition` failed as `OutsidePath` for `ls /usr/share/dotnet/packs/... /usr/lib/dotnet/packs/... /root/.dotnet/packs/...`.

**Files:**
- Create: `Guard/DotnetFolders.cs`
- Modify: `Guard/{GivenPath,OutsidePaths,CommandPaths,CommandChain,ExpectedArgument}.cs`, `DotnetFoldersTests.cs` (new), `specs/model-bench/work/rules.md` (criterion 12), README

**Interfaces:**
- Produces: `DotnetFolders.Holds(string followedPath) : bool`. Roots: the one of the running runtime (`RuntimeEnvironment.GetRuntimeDirectory()`, three folders up), `/usr/share/dotnet`, `/usr/lib/dotnet`, `~/.dotnet`. A root outside the home folder holds all of itself; one inside it only `host`, `library-packs`, `metadata`, `packs`, `sdk`, `sdk-manifests`, `shared`, `templates`.
- `GivenPath.IsReadOnly` (init, default false): only then does `DotnetFolders` count as inside, for the path with its links followed against the roots with theirs. Set for `Read`, `Glob`, `Grep`, and in a command for the arguments of the reading programs of `CommandChain`, never for a redirect target or another program.

- [ ] Write the failing tests in `DotnetFoldersTests`; see the first fail:

```csharp
Assert_commands_that_read_the_dotnet_folders_pass()                      // the three folders of the failed run, cat piped
Assert_file_tools_that_read_the_dotnet_folders_pass()                    // Read, Glob, Grep
Assert_the_folder_of_the_running_dotnet_can_be_read()
Assert_a_dotnet_installed_elsewhere_is_a_root()                          // DotnetFolders.ListRoots(runtimeFolder)
Assert_other_use_of_the_dotnet_folders_by_a_file_tool_is_found()         // Edit, Write, a `..` out, ~/.dotnet/tools, a sibling
Assert_other_use_of_the_dotnet_folders_in_a_command_is_found()           // rm, cp from or to, `> file`, `cd` then rm, find, dotnet -o
```

- [ ] Implement; run the tests and the check; commit `SFGR-587: Model benchmark: reading the .NET folders is not outside`.

### Task 55: The copy's AGENTS.md without the master's start lines (criterion 46)

A change of the runner after the stages started; its results with skills are outdated by the key (criterion 11).

**Files:**
- Create: `tools/model-bench/ModelBench/Running/WorkerInstructions.cs`, `tools/model-bench/ModelBench.Tests/WorkerInstructionsTests.cs`
- Modify: `tools/model-bench/ModelBench/Copies/Workspace.cs` (`CopyStartFiles`), `tools/model-bench/ModelBench/Running/RunKey.cs` (`ListSharedContent`), `tools/model-bench/ModelBench.Tests/Mocks/MockRepository.cs` (its `AGENTS.md` holds both parts, then a `## Keep calls small` section, as the real file does), `tools/model-bench/ModelBench.Tests/SkilledCopyTests.cs`, `tools/model-bench/ModelBench.Tests/RunKeyTests.cs`, `tools/model-bench/README.md`

**Interfaces:**
- Produces: `WorkerInstructions.FileName` (`"AGENTS.md"`); `string WorkerInstructions.Strip(string text)`, which removes the line that starts with `"Start as master session` (and the blank line after it) and the `## First session` section (from its heading to the next line that starts with `## `, blank lines included); it throws `InvalidOperationException` unless the start line is found exactly once and the section at most once; `string WorkerInstructions.ReadFrom(string file)`, the stripped text of a file.
- Consumes: nothing.

- [ ] **Step 1: Write the failing tests**

In `WorkerInstructionsTests.cs`:

```csharp
[Fact]
public void Assert_the_start_line_and_the_first_session_go_and_the_rest_stays()
// input: the real AGENTS.md layout (sample text in the test); expected: the same text without those parts
[Fact]
public void Assert_line_ends_come_out_as_lf()
[Fact]
public void Assert_a_file_without_the_first_session_keeps_the_rest()
// a project after setup: the start line goes, nothing else changes
[Theory]
// InlineData: no start line, two start lines, two first session sections
public void Assert_a_file_with_the_start_line_missing_or_twice_fails_loudly(string text)
[Fact]
public void Assert_the_real_agents_file_still_holds_the_start_line()
// Fixture.Locate("../../../..") as SkilledCopyTests does; Strip must not throw and no line starts with the start line
```

In `SkilledCopyTests.cs`:
```csharp
[Fact]
public void Assert_a_skilled_copy_has_the_instructions_without_the_start_lines()
// the mock repository's AGENTS.md holds both parts; the copy's AGENTS.md is Strip of it, status is empty, the repository's file is unchanged
```

In `RunKeyTests.cs`:
```csharp
[Fact]
public void Assert_the_key_of_a_run_with_skills_holds_the_instructions_the_copy_gets()
// the mock's AGENTS.md holds both parts: an edit inside the first session section, or on the start line, keeps the skilled key; an edit of another line changes it; without skills an edit of AGENTS.md keeps the key
```

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test --project tools/model-bench/ModelBench.Tests --filter "FullyQualifiedName~WorkerInstructions|FullyQualifiedName~SkilledCopyTests|FullyQualifiedName~RunKeyTests"`
Expected: the build fails, `WorkerInstructions` does not exist

- [ ] **Step 3: Implement `WorkerInstructions` in `WorkerInstructions.cs`, and use it in `Workspace.CopyStartFiles` (written with UTF-8 without a byte order mark) and in `RunKey.ListSharedContent` (the root file's content is `WorkerInstructions.ReadFrom`, base64 as the other key files)**

Run: as Step 2
Expected: PASS

- [ ] **Step 4: Update the README's description of the copy and the outdated rule**

- [ ] **Step 5: Commit**

Message: `SFGR-605: The copy's AGENTS.md drops the master session's start lines`

### Task 56: Start check (criterion 47)

**New, from a gap review of 30 Dec 2026 (SFGR-602):** build, guard and session-end faults showed only after the first session.

**Files** (under `tools/model-bench/`):
- Create: `ModelBench/Running/StartCheck.cs`, `ModelBench/Running/OneCallMockModel.cs`, `ModelBench/Running/MockReply.cs`, `ModelBench/Sessions/LoopbackApplication.cs`, `ModelBench.Tests/StartCheckTests.cs`, `ModelBench.Tests/StartCheckCallTests.cs`, `ModelBench.Tests/Mocks/MockTrialSession.cs`, `ModelBench.Tests/Mocks/MockCommandLine.cs`, `ModelBench.Tests/OneCallMockModelTests.cs`, `ModelBench.Tests/Mocks/MockStartCheck.cs`
- Create also: `ModelBench/Sessions/MockModelVariables.cs`
- Modify: `ModelBench/CommandLine.cs`, `ModelBench/Running/RoleSession.cs`, `ModelBench/Running/ReviewTest.cs`, `ModelBench/Sessions/LaunchCheck.cs`, `ModelBench/Sessions/Setup.cs`, `ModelBench/Running/RunKey.cs`, `README.md`, the tests that construct a `CommandLine` that starts sessions

No file of this task is in `Grading/`, `Guard/`, `Sessions/ClaudeCommand.cs` or another embedded source, so no stored result goes outdated.

**Interfaces:**
- Consumes: `IBuildHost.RunAsync`, `GradingCopy.Create(IEnumerable<SourceFile>)`, `RoleSessions.OpenAsync(RoleStart.OfWriter(...), RunRecord)`, `GuardLog.ReadCalls`, `ISessionRunner`.
- Produces:
  - `interface IStartCheck { Task ThrowIfStartFailsAsync(StartCheckRequest request); }`
  - `record StartCheckRequest(RepositoryFiles Files, Ticket Ticket, RunOptions Options, IReadOnlyList<SkillSet> TrialSkills)`, one session for each entry, none: the build only. The `SkillSet` is the launch mode of criterion 43. `CommandLine` takes them from `Setup.WriterSkills` of the setups with a Claude role (`Setup.HasClaudeRole`, which `RunKey` uses too), for `--reference` from `Reference.SolvingSetup.WriterSkills`, and for `--review-test` with a Claude reviewer from `ReviewTest.ListSkillSets(place)`: `None` and, outside bubblewrap, `Full` (since Task 51 `ReviewTest.SkillSets`, both everywhere). `CommandLine` picks `Ticket`: the call's first named ticket, else the first ticket
  - `sealed class StartCheck(ISessionRunner sessions) : IStartCheck`: its trial sessions use the model `haiku` at `low` and `request.Options` with `Limits.Turns` 5 and `Limits.SessionMinutes` 5 (not the call's usual 200 and 60). A failure is an `InvalidOperationException` whose message begins `The start check`.
  - `MockModelVariables.For(string address, string homeFolder)`: `ANTHROPIC_BASE_URL`, `ANTHROPIC_AUTH_TOKEN=none`, `CLAUDE_CONFIG_DIR`, `NO_PROXY` and `no_proxy=127.0.0.1`, used by `LaunchCheck` and `StartCheck`.
  - `sealed class OneCallMockModel : IAsyncDisposable` with `const string CallId = "toolu_start_check"`, `const string Command = "dotnet restore"`, `static Task<OneCallMockModel> StartAsync()`, `string Address`.
  - `CommandLine.StartCheck { get; init; }`, default `new StartCheck(sessions)`.
  - `RoleSession.GuardLogFile : string`.

- [ ] **Step 1: Failing tests of the mock model** (`OneCallMockModelTests`, over HTTP):

```csharp
Assert_a_request_with_the_Bash_tool_is_asked_for_one_call()      // stop_reason "tool_use", id CallId, input.command Command
Assert_a_request_with_the_result_of_the_call_ends_the_turn()     // stop_reason "end_turn"
Assert_a_request_without_the_Bash_tool_gets_no_call()            // stop_reason "end_turn"
Assert_a_streamed_answer_ends_with_message_stop()                // "stream": true -> text/event-stream
```

- [ ] **Step 2: Failing tests of the check** (`StartCheckTests`, mock runner and mock build host):

```csharp
Assert_a_failed_build_stops_before_any_session()                 // message holds the build's output, no request
Assert_a_call_without_a_Claude_model_is_only_built()             // one build ["build"], no request
Assert_each_mode_of_the_call_gets_its_own_session()              // None, WithoutSubagents: two requests with these Skills
Assert_a_call_the_guard_did_not_see_stops()
Assert_a_session_without_the_call_in_the_guard_log_stops()
Assert_a_session_that_does_not_end_as_completed_stops()
Assert_only_a_mode_with_skills_gets_a_copy_with_them()
Assert_a_review_test_in_bubblewrap_is_tried_without_skills_only()  // Task 51: ..._is_tried_without_and_with_skills_for_a_Claude_reviewer_only()
Assert_a_Bash_call_that_failed_stops()                           // the message holds the result's text
Assert_the_trial_session_is_haiku_at_low_with_5_turns_and_5_minutes() // without skills: 5 and 5
Assert_the_trial_session_reaches_the_mock_model_without_a_proxy()     // NO_PROXY and no_proxy
```

- [ ] **Step 3: Implement** `OneCallMockModel` (Kestrel on loopback port 0 as `LaunchListener`; `/v1/messages` streamed or whole, `/v1/messages/count_tokens`, else 404) and `StartCheck` (the runner handed to `RoleSessions` adds `MockModelVariables` to the request and keeps the `SessionRun`); run the tests to green.

- [ ] **Step 4: Failing tests of the wiring**, then wire `CommandLine` (setups and stages, `--reference`, `--review-test`):

```csharp
Assert_a_failed_start_check_stops_before_any_session()           // setups, --reference, --review-test, a stage; exit Stopped
Assert_the_start_check_gets_the_modes_of_the_Claude_setups()     // `haiku haiku+skills gpt-oss:20b`: None, WithoutSubagents
Assert_the_start_check_of_a_review_test_gets_both_modes()        // `--review-test haiku`: None, Full
Assert_the_start_check_of_reference_is_continuous()              // `--reference`: Full
Assert_local_setups_get_no_trial_session()                       // and `--review-test gpt-oss:20b`
Assert_a_Claude_reviewer_of_a_local_writer_gets_a_trial_session()
Assert_the_start_check_gets_the_first_named_ticket_else_the_first()
Assert_a_call_with_every_run_stored_is_checked_once()
Assert_a_command_without_sessions_of_a_model_makes_no_start_check()  // --judge, --regrade, --self-test, --report, --check-launch
```

- [ ] **Step 5:** README: a short section on the start check. Try it once for real with the installed `claude` (no tokens: the mock model). Run `sh .githooks/check`; commit `SFGR-602: The benchmark checks a build and a guarded session before the first session`.

### Task 57: The restricted-shell note only under the shell list (criterion 35)

**Files:**
- Modify: `tools/model-bench/writer-skills.md`, `Running/{WriterBrief,TicketRun,HandoffLoop}.cs`
- Test: `SkilledBriefTests.cs`, `WriterBriefTests.cs`

**Interfaces:**
- Produces: `WriterBrief.Write(RepositoryFiles files, Ticket ticket, Setup setup, BuildPlace place)`. The note is a constant of `WriterBrief`, filled into `<SHELL NOTE>` of `writer-skills.md` only when `!setup.Writer.IsLocal && place != BuildPlace.Bubblewrap`, else filled with nothing. Callers pass `options.BuildHost.Place`.

- [ ] **Step 1: Failing tests**

```csharp
Assert_a_session_under_the_shell_list_gets_the_note()       // theory: haiku+skills, haiku+skills-continuous; Sandbox, Local
Assert_any_other_brief_is_the_same_without_the_note()       // (haiku+skills, Bubblewrap), (gpt-oss:20b+skills, Sandbox): equal to the brief with the note cut out
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*SkilledBriefTests'`: the build fails, `Write` takes no place.
- [ ] **Step 3: Implement**, run the tests to green.
- [ ] **Step 4:** `sh .githooks/check`; commit `SFGR-617: Only a writer under the shell list is told its shell may refuse commands`.

### Task 58: Workflow followed needs the security review and finished reviews (criterion 41)

**Files:**
- Modify: `Judging/WorkflowFollowed.cs`, `Sessions/{Transcript,ClaudeCommand}.cs`, `Sessions/Wrappers/LocalSessions.cs`, `Local/{ModelProxy,ProxyTally,AnswerReader,ModelAnswer}.cs`, `Running/{ReviewVerdicts,RunRecord,RunResult,HandoffLoop,TicketRun}.cs`
- Test: `WorkflowFollowedTests.cs`, `WorkflowFollowedTests.Reviews.cs`, `Mocks/MockReviewedRun.cs`

**Interfaces:**
- Produces: `sealed record ReviewPass(string Kind, ReviewVerdict Verdict)`; `WorkflowFollowed.Of(Reply? reply, string diff, IReadOnlyList<ReviewPass> reviews) : bool`; `RunResult.ReviewVerdicts : IReadOnlyList<string>`, one for each of `ReviewKinds`, in its order.
- The verdict of a pass: in a handoff of the reviewer's final text; in Claude Code of the last verdict line in the Agent call's result, else in what the subagent said (`parent_tool_use_id`); behind the proxy of the answers in the review's conversation.

- [ ] **Step 1: Failing tests**

```csharp
Assert_a_code_review_without_security_is_not_followed()           // spec plan code final; small and larger
Assert_a_larger_change_needs_two_combined_reviews_without_code()  // one: false; two: true
Assert_a_review_left_not_clean_is_not_followed()                  // each needed kind, under 5 passes; a pass with no verdict too; code, clean fix, security not clean; the first of two combined
Assert_a_clean_fix_pass_finishes_a_review()
Assert_a_review_at_5_passes_is_finished()                         // 4: false; 5: true; code and security counted together
Assert_a_run_blocked_at_the_limit_followed()                      // at spec, plan, combined, code, final: true (a small one at combined with spec only; a larger one at its first combined); 4 passes: false; a missing earlier review: false
Assert_each_pass_of_a_run_has_its_verdict()                       // Transcript (text and list result, subagent message) and proxy
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*WorkflowFollowedTests'`: fails.
- [ ] **Step 3: Implement**, run the tests to green.
- [ ] **Step 4:** `sh .githooks/check`; commit `SFGR-618: Workflow followed needs the security review and finished reviews`.

# Added 31 Dec 2026: the spec test apart from the writing test (SFGR-620)

The order (spec, "Writing and spec are tested apart"): the change of the spec, approved by the user; the code, Tasks 59 to 67; the reference specs, Task 68, approved by the user; the new references, Task 69. All before Task 44. Each code task is one small story of about 100 changed lines, tests not counted, as a guide. Real tickets have no `spec.md` until Task 68, so the tests use mock tickets and no writing run is made in between.

In each code task: write the failing tests, see them fail, implement, run `sh .githooks/check`, commit.

### Task 59: Writing runs get the approved spec (criteria 3, 11, 48)

**Files:**
- Modify: `Copies/{Ticket,Workspace}.cs`, `Running/{RunKey,TicketRun,StartCheck}.cs`, `Authoring/Reference.cs`, `CommandLine.cs`, `../README.md`
- Test: `WorkspaceTests.cs`, `RunKeyTests.cs`, `CommandLineTests.cs`, `Mocks/MockRepository.cs`

**Interfaces:**
- Produces: `Ticket.SpecFile : string`; `StartSpec` = `None` (usual) | `Approved`, given to `Workspace.Create`; writing runs, their reviews and `--reference` ask for `Approved`, and their start commit holds `specs/<name>/spec.md`. A call that needs a missing spec stops before any session and names the tickets. The key of a writing run holds the spec.

- [ ] Tests:

```csharp
Assert_a_writing_copy_holds_the_approved_spec_with_and_without_skills()
Assert_a_copy_that_asks_for_no_spec_holds_none()
Assert_a_call_for_a_ticket_without_a_spec_stops_and_names_it()
Assert_a_changed_spec_outdates_a_writing_run()
```

- [ ] Commit `<KEY> Model benchmark: writing runs get the approved spec`.

### Task 60: The prompts name the approved spec (criteria 7, 28, 34, 35)

**Files:**
- Modify: `../writer.md`, `../writer-skills.md`, `../review.md`, `Running/{WriterBrief,ReviewPrompts,ChainReview}.cs`
- Test: `WriterBriefTests.cs`, `SkilledBriefTests.cs`, `ReviewLoopTests.cs`, `ReviewTestTests.Chain.cs`

**Interfaces:**
- Consumes: `Ticket.SpecFile`.
- Produces: the prompt without skills is `writer.md`, the ticket, the spec; `writer-skills.md` as rules.md criterion 35 says; the bench review prompt has a `<spec>` block; the chain review's spec file holds the approved spec, not the ticket.

- [x] Tests:

```csharp
Assert_the_prompt_without_skills_holds_the_ticket_and_then_the_spec()
Assert_the_brief_names_the_approved_spec_and_asks_for_none()
Assert_the_bench_review_prompt_holds_the_spec()
Assert_the_review_test_with_skills_commits_the_approved_spec()
Assert_a_changed_spec_outdates_a_review_of_the_review_test()
```

- [x] Commit `<KEY> Model benchmark: prompts name the approved spec`.

### Task 61: Workflow followed asks no spec review (criterion 41)

**Files:**
- Modify: `Judging/WorkflowFollowed.cs`, `../README.md`
- Test: `WorkflowFollowedTests.cs`, `WorkflowFollowedTests.Reviews.cs`

**Interfaces:**
- Produces: `WorkflowFollowed.Of` as before, without the spec file and the `spec` review.

- [ ] Tests:

```csharp
Assert_a_small_change_followed_with_one_combined_review()
Assert_a_larger_change_followed_with_plan_code_security_and_final()
Assert_no_spec_file_and_no_spec_review_are_asked_for()
```

- [ ] Commit `<KEY> Model benchmark: workflow followed without a spec review`.

### Task 62: The judge of code gets the approved spec (criterion 14)

**Files:**
- Modify: `../judge.md`, `Judging/{ScoringBasis,ScoringGroup,Judge,Score}.cs`
- Test: `JudgeTests.cs`, `JudgeTests.Spec.cs`, `JudgeReportTests.cs`

**Interfaces:**
- Consumes: `Ticket.SpecFile`.
- Produces: `ScoringBasis.Spec : string`; `Score.SpecHash`; a score covers a change only with the same spec hash.

- [ ] Tests:

```csharp
Assert_the_judge_gets_the_spec_after_the_ticket()
Assert_a_changed_spec_scores_a_change_again()
```

- [ ] Commit `<KEY> Model benchmark: the judge gets the approved spec`.

### Task 63: One run of the spec test (criterion 50)

**Files:**
- Create: `../spec-writer.md`, `Running/SpecRun.cs`, `Running/SpecResult.cs`; test `SpecRunTests.cs`
- Modify: `Running/{ResultStore,RunKey,WriterBrief}.cs`, `SkilledBriefTests.cs`, `docs/wiki/model-bench.md`

**Interfaces:**
- Consumes: `Workspace.Create` with the with-skills copy and `StartSpec.Ticket`, `RoleSessions`, `Limits`.
- Produces: `SpecRun.RunAsync(ticket, setup, repeat)` as a continuous worker; the ticket as `specs/<KEY>/ticket.md` in the start commit; the spec brief; `SpecResult` (ticket, tier, setup, repeat, key, reason, reply, usage, place) under `spec-runs*/`, with `spec.md` beside it; `FailReason.NoSpec`.

- [ ] Tests:

```csharp
Assert_a_spec_test_stores_the_spec_the_session_wrote()
Assert_a_session_without_a_spec_file_is_stored_as_failed()
Assert_the_spec_writers_copy_holds_the_ticket_and_no_approved_spec()
Assert_the_spec_brief_asks_for_a_spec_and_no_code()
Assert_the_spec_brief_names_no_approved_spec()
Assert_a_new_approved_spec_outdates_no_spec_run()
Assert_a_spec_run_with_a_hole_in_the_guard_stores_nothing()
```

- [ ] Commit `<KEY> Model benchmark: one run of the spec test`.

### Task 63A: The `--spec-test` command (criteria 47, 50)

**Files:**
- Create: `SpecTestCommand.cs`; test `SpecTestCommandTests.cs`
- Modify: `CommandLine.cs` (already over 300 lines: only the call of `SpecTestCommand`), `RunCommand.cs`, `Running/StartCheck.cs`, `../README.md`

**Interfaces:**
- Consumes: `SpecRun.RunAsync`, `StartCheck`.
- Produces: `--spec-test <setup>... [--ticket <name>]... [--repeats <n>]`, after the start check.

- [x] Tests:

```csharp
Assert_each_setup_runs_every_ticket_or_the_named_ones_3_times()
Assert_a_setup_without_skills_is_refused()
Assert_a_current_spec_run_is_not_made_again()
Assert_the_start_check_comes_before_the_first_session()
Assert_the_start_check_of_a_spec_test_asks_for_no_approved_spec()
```

- [x] Commit `<KEY> Model benchmark: the spec test command`.

### Task 64: The spec test by handoff, and its spec review (criterion 50)

**Files:**
- Modify: `Running/{SpecRun,SpecResult,HandoffLoop,HandoffPrompts}.cs`, `Judging/WorkflowFollowed.cs`, `../README.md`
- Test: `SpecRunTests.cs`

**Interfaces:**
- Consumes: `HandoffLoop.RunAsync`, `ReviewPass`.
- Produces: `SpecResult.ReviewKinds`, `SpecResult.HasFinishedSpecReview`; `WriterBrief.NameTicketLine(ticket)`, the line a spec reviewer of the spec test gets. It is in `WriterBrief.cs` because the key of a continuous run holds that file and not the handoff's code.

- [x] Tests:

```csharp
Assert_a_spec_run_works_by_handoff_with_the_same_model_or_a_separate_reviewer()
Assert_the_spec_reviewers_prompt_names_the_ticket()
Assert_a_reviewer_of_a_writing_run_gets_no_ticket_line()
Assert_a_spec_run_records_whether_its_spec_review_finished()
```

Criterion 59 needs nothing more for the spec test: every review of a handoff goes to the next writer session. `--reference-spec` (Task 65) is not built yet.

- [x] Commit `<KEY> Model benchmark: spec test by handoff`.

### Task 65: Fable writes a reference spec (criterion 49)

**Files:**
- Create: `Authoring/ReferenceSpec.cs`; test `ReferenceSpecTests.cs`
- Modify: `CommandLine.cs`, `RunCommand.cs`, `../README.md`

**Interfaces:**
- Consumes: `SpecRun` with `fable@high+skills-continuous`, the `review-pass` prompt of kind `spec` with the ticket line of Task 64, `ReviewLoop.ReferenceMaxReviews`.
- Produces: `--reference-spec [--ticket <name>]...`, which writes `Ticket.SpecFile`.

- [ ] Tests:

```csharp
Assert_a_clean_spec_is_stored_in_the_ticket_folder()
Assert_fable_fixes_and_a_fresh_session_reviews_again()
Assert_minor_findings_of_the_clean_review_go_back_once_before_the_spec_is_stored()  // criterion 59
Assert_4_reviews_not_clean_a_blocked_reply_or_no_file_store_nothing()
Assert_an_existing_spec_is_never_overwritten()
Assert_the_writer_and_its_reviewers_get_the_limits_of_a_reference_spec()
Assert_only_a_tier_5_ticket_gets_the_sentence_about_the_cause()
Assert_design_slices_and_plan_are_not_stored()
Assert_the_start_check_runs_for_a_ticket_that_has_no_spec_yet()
```

- [ ] Commit `<KEY> Model benchmark: Fable writes a reference spec`.

### Task 66: The judge scores the specs, blind (criterion 51)

**Files:**
- Create: `../judge-spec.md`, `Judging/SpecJudge.cs`; test `SpecJudgeTests.cs`
- Modify: `Judging/{JudgeCommand,ScoreStore}.cs`, `../README.md`

**Interfaces:**
- Consumes: `SpecResult`, `JudgeSession`, `ScoringGroup` as the judge of code uses it, with the approved spec in the reference's place, `Ticket.SpecFile`.
- Produces: `SpecScore` (spec hash, ticket hash, approved spec hash, rubric hash, judge session and model) under `scores/`; `--judge` runs it after the code scores.

- [x] Tests:

```csharp
Assert_a_failed_run_with_a_spec_is_not_judged()
Assert_every_group_holds_the_approved_spec_under_a_letter()
Assert_the_judge_is_not_told_which_spec_is_the_approved_one()
Assert_a_spec_is_scored_once_and_again_when_the_approved_spec_changes()
Assert_the_judge_sees_no_design_slices_or_plan()
Assert_the_specs_of_a_ticket_without_an_approved_spec_are_left_and_named()
```

- [x] Commit `<KEY> Model benchmark: the judge scores specs`.

### Task 67: The spec test in the report, per tier (criterion 52)

**Files:**
- Create: `Judging/SpecReport.cs`; test `SpecReportTests.cs`
- Modify: `Judging/{Report,ReportInputs,ReportCalls}.cs`, `../README.md`

**Interfaces:**
- Consumes: the stored `SpecResult`s and `SpecScore`s, and the holes and refused calls under `spec-references/`.
- Produces: `SpecReport.Write(ReportInputs inputs) : string`, added after the writing test's tables.

- [ ] Tests:

```csharp
Assert_the_spec_part_shows_runs_specs_mean_score_and_tokens()
Assert_a_run_without_a_spec_is_not_in_the_tiers_mean()
Assert_refused_calls_and_holes_of_the_spec_test_are_named()
Assert_refused_calls_and_holes_of_reference_specs_are_named()
Assert_the_spec_test_changes_no_figure_of_the_writing_test()
```

- [ ] Commit `<KEY> Model benchmark: the spec test in the report`.

### Task 67A: The leaderboard of the spec test (criterion 52)

**Files:**
- Create: `Judging/SpecLeaderboard.cs`; test `SpecLeaderboardTests.cs`
- Modify: `Judging/SpecReport.cs`, `../README.md`

**Interfaces:**
- Consumes: the rows of Task 67 and the approved specs' scores.
- Produces: `SpecLeaderboard.Write(...) : string`, the first block of the spec part.

- [ ] Tests:

```csharp
Assert_setups_are_ordered_by_the_mean_score_over_all_45_runs()
Assert_a_run_without_a_spec_or_a_finished_spec_review_counts_0()
Assert_a_tie_goes_to_fewer_tokens()
Assert_a_setup_with_a_run_missing_or_unscored_gets_no_rank()
Assert_a_failed_run_counts_0()
Assert_the_approved_specs_mean_score_stands_under_the_leaderboard()
```

- [ ] Commit `<KEY> Model benchmark: the spec leaderboard`.

### Task 68: The reference specs (criterion 48; data, the user approves)

**Files:** Create `tools/model-bench/tickets/<name>/spec.md` for all 15; modify `docs/wiki/model-bench.md` (a link to each), and the `ticket.md` of a ticket the ticket rule changes; test `SpecCriteriaTests.cs`. Needs Task 65.

- [ ] `-- --reference-spec`. A person checks each against criterion 48: no design, no name that neither the ticket nor the project has, no cause in tier 5, nothing a hidden test contradicts.
- [ ] For each change the user wants, apply the ticket rule (criterion 48): could a good writer have got the changed spec from the ticket alone? No: change `ticket.md`, have a fresh reviewer confirm it (criterion 1), delete that `spec.md` and make it again with `-- --reference-spec --ticket <name>`. Yes: edit the spec alone.
- [ ] In `Assert_the_criteria_of_every_approved_spec_are_read`, assert that the approved specs were found (`Assert.NotEmpty(approved)`).
- [ ] One pull request with the 15 specs. **The user approves them by merging it**; a change the user wants is made in it first. Commit `<KEY> Model benchmark: the approved specs`.

### Task 69: All references new from the approved specs (criteria 13, 27, 53)

**Files:** `tools/model-bench/tickets/<name>/reference.diff` for all 15, `planted-<n>.diff` and `.md` of the four review tickets. Needs Task 68 merged.

- [x] Delete all 15 `reference.diff`, then `-- --reference`. Do not read, keep or compare the old ones.
- [x] Make the 8 planted diffs new on the new references; a fresh reviewer confirms them (criterion 27).
- [x] `-- --self-test`. Expected: all 15 tickets and the review cases `Ready`. Where a hidden test fails on a new reference because of its spec, change the spec as the ticket rule of Task 68 says, have the user approve it, and make the reference again.
- [x] Commit `<KEY> Model benchmark: references from the approved specs`.

Tasks 70 to 75 build the spec review test. They need Tasks 64, 65 and 68, change nothing that a run's key takes, and are done before the stage 4 runs; the trial does not wait for them.
Tasks 76 and 77 build the leaderboards of the code review test and the writing test. They change nothing a run's key takes either; 76 needs Task 74, and both are done before Task 36.

### Task 70: The spec review cases (criterion 54)

**Files:**
- Create: `Copies/SpecReviewCases.cs`; test `SpecReviewCasesTests.cs`
- Modify: `Authoring/SelfTest.cs`, `SelfTestTests.cs`, `../README.md`

**Interfaces:**
- Consumes: `Ticket.SpecFile`, `Workspace.Apply`.
- Produces: `SpecReviewCases.Of(Ticket) : IReadOnlyList<ReviewCase>` (`clean`, `planted-1`, `planted-2`, from `spec-planted-<n>.diff` and `.md`).

- [ ] Tests:

```csharp
Assert_a_review_ticket_has_a_clean_and_two_planted_specs()
Assert_a_ticket_without_planted_specs_has_no_spec_cases()
Assert_the_self_test_refuses_a_diff_that_does_not_apply_or_a_line_of_two()
```

- [ ] Commit `<KEY> Model benchmark: spec review cases`.

As built (SFGR-667): started before Tasks 64, 65 and 68, with fixtures (`Mocks/MockPlantedSpecs.cs`) for the approved specs. `SpecReviewCases` also has `HasPlanted` and `IsComplete`, as `ReviewCases` has. Both read their files through `PlantedFiles` in `Copies/ReviewCases.cs`, so that file changed too. The self-test checks the spec cases of a ticket with any `spec-planted` file, and refuses a diff that leaves the approved spec as it is. It does not yet ask them of the four review tickets: they have none before Task 75, and Task 69 expects those tickets `Ready`. Task 75 adds that.

### Task 71: One review of a spec (criterion 55)

**Files:**
- Create: `Running/SpecReview.cs`; test `SpecReviewTests.cs`
- Modify: `Running/{ReviewStore,RunKey}.cs`

**Interfaces:**
- Consumes: `SpecReviewCases.Of`, `HandoffPrompts.WriteReview` with kind `spec` and `NameTicket`, `ReviewVerdicts.Read`.
- Produces: `SpecReview.RunAsync(ticket, reviewCase, setup, record) : Task<ReviewOutcome>`; a `ReviewStore` of its own folders `spec-reviews*/`.

- [ ] Tests:

```csharp
Assert_the_reviewer_gets_the_chains_spec_review_prompt_and_the_ticket()
Assert_the_reviewer_is_told_that_design_slices_and_plan_are_left_out()
Assert_the_copy_holds_the_ticket_and_the_cases_spec_committed()
Assert_nothing_is_built_and_no_check_is_run()
Assert_a_changed_case_gives_a_new_key()
```

- [ ] Commit `<KEY> Model benchmark: one spec review`.

### Task 72: The `--spec-review-test` command (criteria 47, 55)

**Files:**
- Create: `Running/SpecReviewTest.cs`, `SpecReviewCommand.cs`; test `SpecReviewTestTests.cs`
- Modify: `CommandLine.cs` (only the call), `Running/StartCheck.cs`, `../README.md`

**Interfaces:**
- Consumes: `SpecReview.RunAsync`, `UsageWait`, the winner record with skills, `StartCheck`.
- Produces: `--spec-review-test <list of model[@level]>`, with the options of `--review-test`; a usage limit, a stop and a hole in the guard as there.

- [ ] Tests:

```csharp
Assert_each_model_reviews_each_spec_case_3_times_with_skills()
Assert_a_local_model_reviews_in_the_winner_with_skills_else_claude_code()
Assert_a_usage_limit_waits_and_a_current_review_is_not_made_again()
Assert_the_start_check_comes_before_the_first_spec_review()
```

- [ ] Commit `<KEY> Model benchmark: the spec review test command`.

### Task 73: The judge matches the findings of spec reviews (criterion 56)

**Files:**
- Modify: `../judge-findings.md` (a change or a spec), `../judge-clean-findings.md`, `Judging/{FindingMatches,CleanFindingChecks,JudgeCommand}.cs`; tests `FindingMatchesTests.cs`, `CleanFindingChecksTests.cs`

**Interfaces:**
- Consumes: the stored spec reviews and their cases' lines.
- Produces: `--judge` matches them too.

Task 79 was built before this task, for the code review cases only. Its half for specs is added here: `Judging/CleanFindingChecks.cs` also checks the findings on clean specs, and the judge gets the ticket, the spec, the line that design, slices and plan are left out on purpose, what that review judged by and the finding.

- [ ] Tests:

```csharp
Assert_the_findings_of_a_spec_review_are_matched_to_its_planted_defect()
Assert_a_matched_finding_of_a_spec_review_is_not_asked_again()
Assert_the_judge_of_a_finding_on_a_spec_gets_the_ticket_spec_left_out_line_and_rules()
```

- [ ] Commit `<KEY> Model benchmark: match spec review findings`.

### Task 74: The leaderboard of the spec review test (criterion 56)

**Files:**
- Create: `Judging/SpecReviewReport.cs`; test `SpecReviewReportTests.cs`
- Modify: `Judging/{Report,ReportInputs}.cs`, `../README.md`

**Interfaces:**
- Consumes: `JudgedReviews`, `ReviewFigures`.
- Produces: `SpecReviewReport.Write(ReportInputs inputs) : string`, a part of its own.

- [ ] Tests:

```csharp
Assert_the_spec_review_leaderboard_shows_found_extra_findings_clean_failures_and_tokens()
Assert_rows_are_ordered_by_score_rejected_failed_extra_findings_and_tokens()
Assert_a_defect_rated_too_low_counts_half_a_point()
Assert_a_false_alarm_costs_as_much_as_a_found_defect_gains()
Assert_a_row_with_a_review_missing_or_unjudged_gets_no_rank()
Assert_spec_reviews_change_no_figure_of_the_review_test()
```

- [ ] Commit `<KEY> Model benchmark: the spec review leaderboard`.

As built (SFGR-696): the part is `## Spec review test`, after the spec test's. Its leaderboard takes the review test's columns from `Judging/Report.cs`, whose helpers it uses, and adds rank, score, reviews made of those due and tokens per review; the planted defects per case and the tokens per role and model follow it (criterion 56). The order is in `SpecReviewReport` until Task 76 moves it to `ReviewRanking`. The report also names the refused calls of spec reviews (criterion 15), so `Judging/ReportCalls.cs` changed too, and `Running/ReviewRuns.cs`, whose repeats say how many reviews are due.

### Task 75: The planted specs (criterion 54)

**Files:** Create `tools/model-bench/tickets/<name>/spec-planted-<n>.diff` and `.md` of the four review tickets; modify `Authoring/SelfTest.cs`, `SelfTestTests.cs`. Needs Tasks 68 and 70.

- [x] Plant one error in a copy of the approved spec per case, with its line. A fresh reviewer confirms the 8 cases and the 4 clean specs (criterion 54).
- [x] The self-test asks the spec cases of the four review tickets, as it asks their review cases (`Authoring/SelfTest.cs`, `SelfTestTests.cs`).
- [x] `-- --self-test`. Expected: the spec cases `Ready`.
- [x] Commit `<KEY> Model benchmark: planted specs`.

### Task 76: The leaderboards of the review test (criterion 29)

**Files:**
- Create: `Judging/ReviewRanking.cs`; test `ReviewRankingTests.cs`
- Modify: `Judging/{Report,SpecReviewReport}.cs`, `../README.md`

**Interfaces:**
- Consumes: `ReviewFigures`, the report's review rows.
- Produces: `ReviewRanking`, the one order of both review tests' leaderboards, whose score is `Found` plus half of `FoundRatedTooLow` minus the clean cases rejected; the review test's table becomes one leaderboard, of the reviews with skills; reviews without skills, where made (criterion 62), stand apart without a rank.

- [x] Tests:

```csharp
Assert_the_review_leaderboard_is_ordered_by_score_rejected_failed_extra_findings_and_tokens()
Assert_fewer_found_with_fewer_false_alarms_can_rank_ahead()
Assert_reviews_without_skills_stand_apart_without_a_rank()
Assert_a_failed_review_ranks_behind_a_false_alarm_with_a_finding()
Assert_a_reviewer_with_a_review_missing_or_unjudged_gets_no_rank()
Assert_both_review_tests_are_ordered_alike()
Assert_a_defect_rated_too_low_counts_half_a_point_and_is_not_found()
```

- [x] Commit `<KEY> Model benchmark: the review leaderboards`.

As built (SFGR-698): `Judging/ReportInputs.cs` changed too: it counts `ReviewsDue` as it does `SpecReviewsDue`, since a row with a review missing has no rank. `ReviewRanking` also writes the review test's two tables, `## Review leaderboard` and `## Reviews without skills`, which keeps `Report.cs` within its size limit.

### Task 77: The writing leaderboard (criterion 57)

**Files:**
- Create: `Judging/WritingLeaderboard.cs`; test `WritingLeaderboardTests.cs`
- Modify: `Judging/Report.cs`, `../README.md`

**Interfaces:**
- Consumes: the report's current runs, the workflow flag of criterion 41, the ladder's tiers and pass rule.
- Produces: `WritingLeaderboard.Write(...) : string`, the first block of the writing part.

- [ ] Tests:

```csharp
Assert_setups_are_ordered_by_counted_runs_then_tokens_over_those_runs()
Assert_a_passed_run_that_did_not_follow_is_not_counted_with_skills()
Assert_a_run_above_the_tier_where_the_ladder_stops_adds_nothing()
Assert_a_repeat_above_3_adds_nothing()
Assert_a_setup_with_an_unfinished_ladder_gets_no_rank()
Assert_runs_without_skills_stand_apart_without_a_rank()
```

- [ ] Commit `<KEY> Model benchmark: the writing leaderboard`.

### Task 78: A run that edits an approved criterion did not follow the workflow (criterion 41)

Done before Task 68: it changes `writer-skills.md`, which a run's key takes, so no run or reference is made twice.

**Files:**
- Create: `Judging/SpecCriteria.cs`; test `SpecCriteriaTests.cs`
- Modify: `Judging/WorkflowFollowed.cs`, `Running/TicketRun.cs`, `../writer-skills.md`, `../README.md`; tests `WorkflowFollowedTests.cs`, `SkilledBriefTests.cs`

**Interfaces:**
- Consumes: the approved spec of the ticket (criterion 48), the run's `specs/<KEY>/spec.md`.
- Produces: `SpecCriteria.AreKept(string approved, string? written) : bool`, which `WorkflowFollowed.Of` asks for too.

- [ ] Tests:

```csharp
Assert_a_ticked_box_changes_nothing()
Assert_a_finalized_spec_without_scope_and_plan_keeps_its_criteria()
Assert_a_rewrapped_criterion_keeps_its_words()
Assert_a_missing_renumbered_or_reworded_criterion_is_not_kept()
Assert_a_changed_edge_case_under_a_criterion_is_not_kept()
Assert_a_criterion_found_only_under_the_plan_is_not_kept()
Assert_a_run_that_lost_a_criterion_did_not_follow()
Assert_the_criteria_of_every_approved_spec_are_read()
Assert_the_brief_says_to_keep_every_criterions_number_and_words()
```

- [ ] Commit `<KEY> Model benchmark: keep the approved criteria`.

### Task 79: The judge checks the findings on clean cases (criteria 29 and 56)

Built for the code review cases before Task 73, which adds the half for specs. No run or review is made again: the judge is in no key.

**Files:**
- Create: `../judge-clean-findings.md`, `Judging/CleanFindingChecks.cs`; test `CleanFindingChecksTests.cs`
- Modify: `JudgeCommand.cs`, `Judging/{FindingMatches,Report}.cs`, `../README.md`

**Interfaces:**
- Consumes: the stored reviews of clean cases, what each case shows and what each review judged by.
- Produces: per finding valid or not; `ReviewFigures` counts false alarms and "Not clean" with a valid finding apart.

- [ ] Tests:

```csharp
Assert_only_critical_and_important_findings_of_clean_cases_are_checked()
Assert_a_checked_finding_is_not_asked_again()
Assert_a_finding_is_checked_again_after_its_case_rules_or_judge_model_changed()
Assert_the_judge_of_a_finding_on_a_change_has_no_tools_and_gets_what_the_review_had()
Assert_a_not_clean_answer_with_a_valid_finding_is_not_rejected()
Assert_a_not_clean_answer_with_no_valid_finding_is_a_false_alarm()
Assert_a_failed_review_of_a_clean_case_stays_rejected()
Assert_a_review_with_an_unchecked_finding_is_not_yet_judged()
Assert_the_report_shows_false_alarms_and_valid_findings_apart()
```

- [ ] Commit `<KEY> Model benchmark: check findings on clean cases`.

### Task 80: The screen and finals reports say what their tickets test (criterion 58)

**Files:**
- Create: `Running/ScreenTickets.cs` (`ScreenTickets` moves there from `Running/FirstStage.cs`), `Judging/TicketNotes.cs`
- Modify: `Running/FirstStage.cs`, `Judging/{StageReport,FinalsReport}.cs`, `README.md`
- Test: `StageReportTests.cs`, `FinalsReportTests.cs`, `TicketNotesTests.cs`

**Interfaces:**
- Produces: `enum Likelihood { Common, Occasional, Rare }`; `sealed record ScreenTicket(string Name, Likelihood Likelihood, string Abilities)` with `string? Caveat { get; init; }`; `ScreenTickets.All : IReadOnlyList<ScreenTicket>`; `ScreenTickets.Names` is taken from `All`, so each name is written once; `static string TicketNotes.List()`, the block of criterion 58. The finals report puts it after its first paragraph; the stage report puts it after the results table and its notes as its last block, so that the table does not read as part of it.
- The block: the heading, the lines, the likelihoods, the ability texts and the caveat are those of criterion 58, word for word.

- [ ] **Step 1: Failing tests**

```csharp
Assert_the_stage_report_says_what_each_screen_ticket_tests()   // theory over both stages: one line per name of the table, with its likelihood; the caveat on 4-1's line and on no other
Assert_the_finals_report_says_what_each_screen_ticket_tests()  // the report holds TicketNotes.List()
Assert_the_block_is_that_of_criterion_58()                     // TicketNotes.List() equals the heading and the four lines, word for word
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*ReportTests' --filter-class '*TicketNotesTests'`: the new tests fail.
- [ ] **Step 3: Implement**, run the tests to green.
- [ ] **Step 4:** README: the first stage's and the finals' report paragraphs say that the report lists what each ticket tests.
- [ ] **Step 5:** commit `SFGR-630: The screen and finals reports say what each ticket tests`.

### Task 81: A clean review's Minor findings go back to the writer (criterion 59)

**Files:**
- Modify: `Running/{ReviewLoop,ReviewPrompts,WriterBrief,ReviewTest}.cs`, `ModelBench.csproj` (embeds `Running/ReviewFindings.cs`, so a run's key covers how Minor findings are found), `../review.md`, `../README.md`
- Test: `MinorFindingsTests.cs`, `ReviewTestTests.MinorFindings.cs`, `RunKeyTests.cs`, `Mocks/{MockReviewedRun,MockReference}.cs`

**Interfaces:**
- Consumes: `ReviewFindings.Read`, `ReviewVerdicts.Read`.
- Produces: `ReviewInputs.IsReviewOnly`, set by the review test, which asks nobody to fix.

- [ ] Tests:

```csharp
Assert_minor_findings_of_a_clean_review_go_back_once_and_no_review_follows()
Assert_minor_findings_also_go_back_after_the_last_allowed_review()
Assert_the_minor_fix_has_only_what_is_left_of_the_writers_limits()
Assert_minor_findings_without_a_readable_verdict_get_no_fix()
Assert_a_minor_line_that_says_none_starts_no_session(line)
Assert_a_minor_finding_that_starts_with_none_is_fixed()
Assert_the_next_writer_gets_the_minor_findings_and_no_review_follows()   // handoff
Assert_a_reference_gets_the_minor_findings_of_the_fourth_review()
Assert_the_review_test_asks_nobody_to_fix_minor_findings()
Assert_a_changed_source_of_the_review_gives_a_new_key_only_with_a_reviewer("ReviewFindings.cs")
Assert_a_clean_first_review_ends_the_loop()                              // exists (ReviewLoopTests): no findings, no fix
```

- [ ] Commit `SFGR-644: A clean review's Minor findings go back to the writer`.

## SFGR-642: coding runs and the code review test with skills only

One pull request, Tasks 82 to 86 in this order; `<KEY>` is SFGR-642. Where an earlier task says otherwise, these tasks are the rule. They come before every benchmark run not yet made: Task 23R, the Task 44 trial, the screen runs, the finals run and Task 36. Paths are below `tools/model-bench/`; source files are in `ModelBench/`, tests in `ModelBench.Tests/`.

### Design

- **One threshold.** `Running/Fallback.cs` is the only place that knows "fails nearly everything". Its callers ask it only once all runs or reviews of the group are there.
- **The fallback setup** is the setup with skills, resolved, `with { Method = ReviewMethod.WithoutSkills }`: same writer, level, wrapper and reviewer. A setup without a separate reviewer takes its writer as the reviewer, a fresh self-review session.
- **Screen and finals** first make their runs with skills, then the fallback runs of the groups that are due, then write one report. A run is reused while current, so a second call makes nothing twice.
- **Ladder:** a climb that ends due climbs again from tier 1 with the fallback setup.
- **Review test:** first all reviews with skills, then the fallback reviews of the models that are due.
- **One record:** `winner-skills.txt`. `winner.txt` is neither read nor written, and stays on disk.

### Review Focus

1. A group with one run or review missing (stored nothing, a stop): no fallback yet; the next call makes it. (Task 84)
2. A model the finals skipped has 0 passed screen runs: it gets no fallback run there. (Task 84)
3. A second call after a fallback: no run and no review is made twice. (Tasks 84, 85, 86)
4. A results folder that still holds `winner.txt`: ignored, a setup without a wrapper takes the winner with skills, else Claude Code. (Task 83)
5. A reviewer that answers every case "Clean" has nothing to judge: the call that makes its reviews says they are due again, and the next one makes them without skills. (Task 86)

### Task 82: A call of setups needs skills (criterion 60)

**Slice:** setups on the command line are refused without `+skills` or `+skills-continuous` - tests: 60

**Files:**
- Modify: `ModelBench/CommandLine.cs` (usage text too)
- Test: `ModelBench.Tests/CommandLineTests.cs`
- Existing tests: `BubblewrapRun.cs` (it calls with `haiku`) and every call of `CommandLine.Parse` or `RunAsync` that names a setup without skills, in `CommandLineTests`, `StartCheckCallTests`, `LocalCommandLineTests`, `FirstStageTests`, `CampaignTests`, `ReferenceTests`, `LaunchCheckTests`

**Interfaces:**
- Produces: the refusal, made before the setups are completed (so no other refusal comes first), only for `BenchTask.Runs`, and only of `command.Setups`, the ones named on the command line, never of a stage's own.

- [ ] **Step 1:** failing tests:

```csharp
Assert_a_setup_without_skills_is_refused_before_any_session(string setup)   // "haiku", "haiku/opus", "gpt-oss:20b~pi"
// exit WrongCall, no session, no start check, output names the setup and "only as the fallback"
Assert_a_named_ticket_call_without_skills_is_refused_too()
Assert_one_setup_without_skills_refuses_the_whole_call()                     // "haiku+skills" "sonnet"
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*CommandLineTests'`: the new tests fail.
- [ ] **Step 3: Implement.** Message: `A setup without +skills is refused: runs without skills are made only as the fallback of a setup that fails nearly everything with skills. Add +skills or +skills-continuous to: <setups>`.
- [ ] **Step 4:** existing tests name `+skills` (with the mock skill launches they need). A test about a run without skills builds its `Setup` itself and uses `TicketRun` or `Ladder`. Run the listed classes to green.
- [ ] **Step 5:** commit `SFGR-642: A call of setups needs skills`.

### Task 83: The screen and the finals with skills only, one winner (criteria 20, 21, 31, 39, 40)

**Slice:** `--wrappers` is gone; the finals use the screen with skills and record one winner - tests: 20, 21, 31, 39, 40

**Files:**
- Delete: `Running/{FirstStage,SecondStage}.cs`, `ModelBench.Tests/{FirstStageTests,SecondStageTests}.cs`
- Create: `Running/StageCall.cs`, `ModelBench.Tests/ScreenTests.cs` (what still holds of the two deleted classes)
- Modify: `Running/{StageRuns,StageArguments,StageRecords,Finals,FinalsStanding}.cs`, `StageCommand.cs`, `CommandLine.cs`, `Judging/{StageReport,FinalsReport,FinalsWinner}.cs`, `Sessions/Setup.cs`, `Sessions/Wrappers/Wrapper.cs`, `Running/ReviewTest.cs`
- Test: `ScreenTests.cs`, `FinalsTests.cs`, `FinalsReportTests.cs`, `StageReportTests.cs`, `Mocks/MockFinals.cs`
- Existing tests: `StageReportFixtures` (`CreateSetup`), `StartCheckCallTests` (its `--wrappers` case), `LocalCommandLineTests` (first stage by command line), `SetupTests`, `WrapperSetupTests` (`Winners`), `CampaignTests` (`NamedStage`, `FirstStage`), `JudgeReportTests` (`StageRecords.WinnerFile`), `SlowestClassesFirst` (names `FirstStageTests`), `ReviewTestTests` and `ReviewTestTests.Chain` (winner files)

**Interfaces:**
- Produces:
  - `record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)`: `static Setup CreateSetup(ModelChoice, Wrapper, ReviewMethod)`; `ListSetups()` gives the handoff setups.
  - `StageRuns.RunAsync(StageCall) : Task<StageReportResult>`, the screen; `StageReport.FileName` = `screen.md`, title `# Screen`.
  - `StageArguments`: `ScreenStage` and `FinalsStage`; `NamedStage` is gone.
  - `StageRecords.ReadWinner() : Wrapper`, `SaveWinnerAsync(Wrapper)`, `WinnerFile` = `winner-skills.txt`; `Winners` is gone, `Setup.Resolve(Wrapper recorded)`; a setup with no named wrapper stands for Claude Code.
  - `FinalsStanding.Methods` = handoff, continuous; `Skipped : IReadOnlyList<ModelChoice>`; `SkippedHalf` is gone.
  - `FinalsWinner.Choose(FinalsStanding) : Winner` over the handoff runs; `FinalsReportResult(string Markdown, Winner Winner)`.

- [ ] **Step 1:** failing tests:

```csharp
Assert_the_screen_without_skills_is_no_option()                             // "--wrappers claude --models x": WrongCall, no session
Assert_the_screen_runs_each_ticket_once_by_handoff_and_saves_screen_md()
Assert_the_finals_need_only_the_screen_with_skills()
Assert_a_model_no_finalist_passed_on_the_screen_is_skipped_and_named()      // no handoff, no continuous run
Assert_the_finals_record_one_winner_from_the_handoff_runs()                  // winner-skills.txt, no winner.txt
Assert_a_setup_without_a_wrapper_ignores_an_old_winner_file()
Assert_the_finals_report_puts_handoff_and_continuous_side_by_side()          // "| Figure | Handoff | Continuous |"
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*ScreenTests' --filter-class '*FinalsTests'`: the build fails or the new tests fail.
- [ ] **Step 3: Implement.** The missing-result message says `Run the screen (--wrappers-skills) first.` The finals report's intro names the two review methods only. The review test takes the one winner.
- [ ] **Step 4:** run the classes above plus `*FinalsReportTests`, `*StageReportTests`, `*LocalCommandLineTests`, `*SetupTests`, `*ReviewTestTests`, `*CampaignTests`, `*JudgeReportTests` to green.
- [ ] **Step 5:** commit `SFGR-642: The screen and the finals run with skills only`.

### Task 84: The fallback on the screen and in the finals (criteria 61, 20, 40)

**Slice:** a wrapper and model that fails nearly everything there also runs without skills, shown apart - tests: 61, 20, 40

**Files:**
- Create: `Running/{Fallback,ScreenFallback,FinalsFallback}.cs`, `ModelBench.Tests/{FallbackTests,ScreenFallbackTests,FinalsFallbackTests}.cs`
- Modify: `Running/{StageRuns,PlannedRuns,Finals,FinalsStanding}.cs`, `Judging/{StageReport,FinalsReport}.cs`, `ModelBench.Tests/Mocks/MockFinals.cs`
- Existing tests: `ScreenTests`, `FinalsTests`, `FinalsReportTests`, `StageReportTests`, `CampaignTests`

**Interfaces:**
- Consumes: Task 83's `StageCall.CreateSetup`, `FinalsStanding`.
- Produces:
  - `static class Fallback`: `static bool IsDue(int successes, int attempts)` = `successes * 5 < attempts`. Tasks 85 and 86 use it.
  - `PlannedRuns.RunAsync(IReadOnlyList<ScheduledRun>) : Task<IReadOnlyList<string>>` (one line per run that stored nothing) and `static string PlannedRuns.DescribeStoredNothing(IReadOnlyList<string>)`, so one report has one such block.
  - `ScreenFallback.List(StageCall, IReadOnlyList<RunResult> current, IReadOnlyList<Ticket>) : IEnumerable<ScheduledRun>`: per wrapper and model with all four screen runs current and due, the four tickets, repeat 1.
  - `record FinalsPair(Wrapper Wrapper, ModelChoice Model)`; `FinalsStanding.FellBack` and `ScreenFellBack`, both `IReadOnlyList<FinalsPair>`: due in the finals, and due on the screen (`ScreenFallback.List`). `ListRepeats` of `WithoutSkills` is all three for a pair in `FellBack`, else the screen's repeat for a pair in `ScreenFellBack` (skipped models too), else none.
  - `Finals` makes the keys of the screen's fallback runs too, so only current ones show; it does not make a missing one for a pair that did not fall back in the finals (the screen does), and `HasEveryRun` counts runs without skills only for `FellBack`.
  - `FinalsFallback.ListDue(FinalsStanding) : IReadOnlyList<FinalsPair>`: finalist and model not skipped, whose complete handoff runs or complete continuous runs are due.

- [ ] **Step 1:** failing tests:

```csharp
Assert_fewer_than_1_in_5_is_due(int successes, int attempts, bool isDue)     // 0/4 yes, 1/4 no, 1/9 yes, 2/9 no, 2/12 yes, 3/12 no, 4/24 yes, 5/24 no, 0/0 no
Assert_a_screen_setup_with_no_passed_run_also_runs_each_ticket_without_skills()
Assert_a_screen_setup_with_one_passed_run_runs_nothing_without_skills()
Assert_a_passed_run_that_did_not_follow_keeps_the_screen_fallback_away()
Assert_a_screen_setup_with_a_missing_run_has_no_fallback_yet()
Assert_the_screen_report_shows_the_runs_without_skills_apart()                // own heading, only those wrappers and models
Assert_runs_without_skills_change_no_order_and_no_finalist()
Assert_finals_runs_that_fail_nearly_everything_by_handoff_run_3_times_without_skills()
Assert_continuous_runs_that_fail_nearly_everything_bring_the_fallback_once()
Assert_a_skipped_model_gets_no_fallback_in_the_finals()
Assert_the_screens_run_without_skills_counts_as_the_first_of_3()
Assert_a_second_call_makes_no_fallback_run_twice()
Assert_the_finals_report_shows_the_runs_without_skills_apart_and_picks_no_winner_from_them()
Assert_the_finals_report_shows_a_skipped_models_screen_runs_without_skills()
Assert_the_finals_report_shows_a_screen_only_fallback_with_1_run_per_ticket()
Assert_a_screen_fallback_that_cannot_resume_its_writer_is_not_run_and_the_report_says_why()
Assert_the_finals_say_why_a_wrapper_that_cannot_resume_has_no_runs_without_skills()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*FallbackTests' --filter-class '*ScreenFallbackTests' --filter-class '*FinalsFallbackTests'`: fail.
- [ ] **Step 3: Implement.** Screen report: after the table, `## Without skills` with `Each of these failed nearly everything with skills. These runs count in no order.` and a table of the same columns, `Passed` and no `Reviews`; its runs also count to the version and first-request notes. Finals report: under the table of a pair with runs without skills to show, `Without skills, apart from the figures above:` and a table `Figure | Without skills`.
  A due pair whose fallback `Setup.RefuseUnbuilt` refuses (`FinalsPair.CanRunWithoutSkills` is false) gets no run and no repeat without skills; both reports name it in `## Not run without skills`, with the line of Task 85.
- [ ] **Step 4:** run those three classes and the existing ones to green.
- [ ] **Step 5:** commit `SFGR-642: A wrapper that fails nearly everything also runs without skills`.

### Task 85: The fallback on the ladder (criteria 61, 47)

**Slice:** a setup whose ladder fails nearly everything climbs again without skills, or the call and report say why not - tests: 61, 47

**Files:**
- Create: `Judging/FallbackNotes.cs`, `ModelBench.Tests/LadderFallbackTests.cs`
- Modify: `Running/{Ladder,SetupRuns,StartCheck}.cs`, `CommandLine.cs`, `Judging/Report.cs`
- Test: `LadderFallbackTests.cs`, `StartCheckCallTests.cs`, `ReportTests.cs`
- Existing tests: `LadderTests` or the ladder tests of `CommandLineTests` (search for `Highest tier passed`)

**Interfaces:**
- Consumes: `Fallback.IsDue`, `Setup.RefuseUnbuilt`.
- Produces:
  - `Climbed(int HighestPassedTier, int Passed, int Runs)`: passed and made runs over all tiers climbed.
  - `StartCheckRequest.ListLadderTrialSkills(IReadOnlyList<Setup>) : IEnumerable<SkillSet>`: the setups' modes, and without skills if one has a Claude role.
  - `Ladder.FailsNearlyEverything(IReadOnlyList<RunResult> tierOneRuns) : bool`: tier 1's 9 runs are all there and due.
  - `FallbackNotes.ListRefused(ReportInputs) : IEnumerable<string>`.

- [ ] **Step 1:** failing tests:

```csharp
Assert_a_setup_with_1_of_9_passed_climbs_again_without_skills()              // same writer, reviewer, wrapper; folder name without +skills
Assert_a_setup_with_2_of_9_passed_does_not()
Assert_an_interrupted_climb_has_no_fallback()
Assert_a_named_ticket_call_has_no_fallback()
Assert_a_local_writer_with_a_reviewer_outside_claude_code_gets_no_fallback_and_the_call_says_why()
Assert_the_report_says_why_such_a_setup_has_no_runs_without_skills()
Assert_a_ladder_call_with_a_claude_model_is_tried_without_skills_too()
Assert_a_named_ticket_call_is_not_tried_without_skills()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*LadderFallbackTests' --filter-class '*StartCheckCallTests' --filter-class '*ReportTests'`: fail.
- [ ] **Step 3: Implement.** The call prints `<setup>: fails nearly everything with skills, so it also runs without them.` or `<setup>: fails nearly everything with skills, and is not run without them. <refusal>`. The report's block is `## Not run without skills`, one such line per setup and place.
- [ ] **Step 4:** run those classes to green.
- [ ] **Step 5:** commit `SFGR-642: A setup that fails nearly everything on the ladder also climbs without skills`.

### Task 86: The review test with skills only (criteria 34, 36, 62)

**Slice:** 36 reviews with skills per model; without skills only for a model that fails nearly everything - tests: 34, 36, 62

**Files:**
- Create: `Running/ReviewFallback.cs`, `ModelBench.Tests/ReviewTestTests.Fallback.cs`
- Modify: `Running/ReviewTest.cs`, `Judging/FindingMatches.cs` (`SayNotRun`), `CommandLine.cs` (usage)
- Test: `ReviewTestTests*.cs`, `ReportTests.cs`
- Existing tests: `ReviewTestTests` (all parts), `FindingMatchesTests`

**Interfaces:**
- Consumes: `Fallback.IsDue`, `JudgedReviews.Of`, `CurrentCases.Read`, `MatchStore`.
- Produces: `ReviewFallback(RepositoryFiles files, string resultsFolder)`: `ReviewStanding Judge(IReadOnlyList<ReviewResult> withSkills)` = `AwaitsJudge` | `FailsNearlyEverything` | `Holds`, over one model's 36 current reviews: any unjudged awaits the judge; else due when the planted reviews that name the defect are due.
- `ReviewTest` knows of each result whether this call made it: a model is reviewed without skills only when none of its 36 was made in this call ("the next call").

- [ ] **Step 1:** failing tests:

```csharp
Assert_each_model_reviews_each_case_3_times_with_skills_only()               // 36, SkillSet.Full
Assert_a_model_with_4_of_24_named_is_reviewed_without_skills_by_the_next_call()   // 36 more, bench prompt, same wrapper
Assert_a_model_with_5_of_24_named_is_not()
Assert_a_model_with_a_review_not_yet_judged_is_named_as_waiting_for_the_judge()
Assert_a_model_that_answers_clean_everywhere_is_due_in_the_next_call()
Assert_a_third_call_makes_no_review_twice()
Assert_a_report_with_no_fallback_names_no_reviews_without_skills_as_not_run()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*ReviewTestTests'`: fail.
- [ ] **Step 3: Implement.** Lines: `Waiting for --judge, then --review-test again: <models>` and `Fails nearly everything with skills; --review-test again also reviews it without them: <models>`. `SayNotRun` names only missing reviews with skills.
- [ ] **Step 4:** run `*ReviewTestTests`, `*ReportTests`, `*FindingMatchesTests`, `*StartCheckCallTests` to green.
- [ ] **Step 5:** README (the options, start check, screen, finals, winner, review test, rehearsal and results sections say what Tasks 82 to 86 built; anchors `#the-first-stage` and `#the-second-stage` become `#the-screen`) and `docs/wiki/model-bench.md` ("without and with skills" is no longer true).
- [ ] **Step 6:** commit `SFGR-642: The review test runs with skills only`.

## After the last task

Finalize the spec (`spec-driven-development` phase 8): the assumptions above become criteria with tests, `specs/model-bench/work/` is deleted, then security and final review.

## SFGR-645: what a local run used

### Task 87: Context, graphics card and time of a run (criteria 63 to 65)

Small change, one PR. Paths are below `tools/model-bench/`.

**Design:**
- `OllamaServer.LoadAsync` also reads `size` and `size_vram` into `LoadedModel.Share`, a `ModelShare(Bytes, GraphicsBytes)`, none when either is not named.
- `LocalSessions` calls it before each session and hands the result, with the session's context size, on the `LocalRun`.
- `ModelAnswer` and `ProxyUsage` get `IsPromptRefused`, apart from `IsTooLong`, which also covers a full window.
- `RunResult.LocalLoads`: one `LocalLoad(Role, Model, ContextSize, LargestPromptTokens, Share, IsPromptRefused)` per local session, collected by `SessionTotals`.
- The report: `LocalRunNotes.ListLoads` writes the part "Local models" after the run tables; the run table gets "Minutes per run" after "Score". `Report.cs` is over 300 lines already, so it loses its copy of `ListFailures` (`RunFigures` has it) and gains no more than that.

**Files:**
- Modify: `ModelBench/Local/{OllamaServer,ModelAnswer,AnswerReader,ProxyUsage,ProxyTally}.cs`, `ModelBench/Sessions/{SessionTotals.cs,Wrappers/LocalSessions.cs}`, `ModelBench/Running/{RunRecord,RunResult,TicketRun}.cs`, `ModelBench/Judging/{LocalRunNotes,Report}.cs`, `README.md`
- Test: `OllamaServerTests.cs`, `Mocks/MockModelServer.cs`, `LocalLoadTests.cs` (new), `ReportTests.cs`
- Existing tests: `ModelProxyUsageTests`, `RunRecordsTests`, `LocalSessionsTests`, `ReportTests`

- [ ] **Step 1: Failing tests**

```csharp
Assert_a_loaded_model_is_named_with_its_digest_and_context_size()      // also its bytes and graphics bytes
Assert_a_local_run_stores_its_largest_prompt_context_size_and_graphics_share()
Assert_a_refused_prompt_is_recorded_and_a_full_window_is_not()         // theory over both answers
Assert_the_report_shows_what_each_local_setup_used()                   // largest prompt, two shares, refused run named
Assert_the_report_shows_the_minutes_per_run()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*OllamaServerTests' --filter-class '*LocalLoadTests' --filter-class '*ReportTests'`: the new tests fail.
- [ ] **Step 3:** implement; the same run and the existing tests above pass.
- [ ] **Step 4:** README, "The report": one line on the two additions.
- [ ] **Step 5:** commit `SFGR-645: The report shows how full each local run's context got`.

## SFGR-662: context size of local models

Small change, one PR. Paths are below `tools/model-bench/`.

**Design:**
- `ContextSize` (new, `ModelBench/Local`): the minimum, and `ThrowIfTooSmallAsync(models)`, which loads each local model with `OllamaServer.LoadAsync` and throws one `InvalidOperationException` naming all that are too small. `RunAsync` already prints it as `Stopped: ...`.
- `CommandLine` calls it before the start check in the calls of setups and stages (their local roles) and the review test, and in the rehearsal before its first run. A later call that starts local sessions does the same.

**Slices:**
1. The runner refuses a too small context (Task 88) - tests: 66, 67, 68

Task 88 comes before Tasks 63A and 72, which add their calls to its test.

### Task 88: Refuse a too small context (criteria 66 to 68)

The spec test and the spec review test have no command yet: this task does not prove criterion 66 for them, Tasks 63A and 72 do.

**Files:**
- Create: `ModelBench/Local/ContextSize.cs`
- Modify: `ModelBench/CommandLine.cs`, `ModelBench/CommandLine.Rehearsal.cs`, `README.md`
- Test: `ContextSizeTests.cs` (new), `Mocks/MockModelServer.cs` (the loaded size becomes settable)
- Existing tests: `OllamaServerTests`, `StartCheckCallTests`, `RehearsalTests`

- [ ] **Step 1: Failing tests**

```csharp
Assert_a_call_stops_before_any_session_when_a_local_model_has_a_small_context() // theory: setup, local reviewer of a Claude writer, screen, review test,
                                                                                 // rehearsal; names model, size, 64000 and how to set a larger size
Assert_a_call_runs_with_a_context_of_the_minimum()                              // 64000, part on the processor
Assert_a_call_of_claude_models_asks_no_model_server()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*ContextSizeTests'`: the new tests fail.
- [ ] **Step 3:** implement; the same run and the existing tests above pass.
- [ ] **Step 4:** README, "Local models": the minimum and how to set the size in Ollama.
- [ ] **Step 5:** commit `SFGR-662: Model benchmark: a run needs a large enough context`.

## SFGR-684: sharper finding judges

### Task 89: The judges tell more apart (criteria 29 and 56)

A small change: this task is its short plan.

**Files:**
- Modify: `../judge-findings.md` (gets the planted diff), `../judge-clean-findings.md` (answers `yes`, `minor`, `invented`), `ModelBench/Judging/{FindingMatches,CleanFindingChecks,Report}.cs`, `README.md`
- Rename: `Judging/YesNoJudge.cs` to `FindingJudge.cs`: each kind of batch names the answers it takes
- Test: `FindingMatchesTests.cs`, `CleanFindingChecksTests.cs` (and its `.Spec.cs`), `ReviewTestTests.Fallback.cs` (the stored check)
- Existing tests: `ReportTests`, `JudgeTests`, `ReviewTestTests`
- `Running/ReviewFindings.cs` stays as it is: runs keep their key.

**Design:**
- `FindingValidity` is `Valid`, `Minor`, `Invented`, `Unchecked`, and a `FindingCheck` stores it. A check stored with the old yes or no does not read, so it is asked again.
- The planted diff is the last diff of the review's case, which `FindingMatches` reads from `ReviewCases` or `SpecReviewCases` of the ticket. `CurrentCase` stays as it is.
- `JudgedReview` keeps the answers on Minor findings apart: `Found` and `Unmatched` read only the others. An unjudged Minor finding makes its review unjudged.
- The report gets the columns `Found, rated too low` and `Invented`, and no other change.
- The half point of a defect rated too low (criteria 29 and 56) comes with Tasks 74 and 76, which build the review leaderboards: nothing orders by it yet.

- [ ] **Step 1: Failing tests**

```csharp
Assert_the_matching_judge_gets_the_planted_diff_of_a_change()
Assert_the_findings_of_a_spec_review_are_matched_to_its_planted_defect()   // now with the diff
Assert_minor_findings_of_planted_cases_are_matched()
Assert_a_line_without_a_minor_finding_is_not_judged()                      // theory
Assert_the_report_shows_a_defect_only_a_minor_finding_names_as_rated_too_low()  // Found and Unmatched as without the Minor findings, an unmatched one too
Assert_a_defect_an_important_and_a_minor_finding_name_is_found_and_not_rated_too_low()
Assert_an_unjudged_minor_finding_leaves_its_review_unjudged()
Assert_the_matching_judge_takes_no_answer_of_the_clean_check()
Assert_each_answer_of_the_clean_check_is_counted()                         // theory: yes, minor, invented
Assert_no_is_no_answer_of_the_clean_check()
Assert_a_check_stored_without_an_answer_is_asked_again()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*FindingMatchesTests' --filter-class '*CleanFindingChecksTests'`: the new tests fail.
- [ ] **Step 3:** implement; the same run and the existing tests above pass.
- [ ] **Step 4:** README, "Match the findings", "Check the findings on the clean case" and the columns of "The report".
- [ ] **Step 5:** commit `SFGR-684: Sharper finding judges`.

## SFGR-688: the spec judge sees no design notes, scores follow the judge setup

### Task 90: One rule for left out parts, and the judge setup in a score's basis (criteria 14 and 51)

A small change: this task is its short plan.

The user approved the changed criteria 14 and 51 on 1 Jan 2027, with the scores of code changes following the prompt's fixed words and the judge's effort too.

**Files:**
- Modify: `ModelBench/Judging/{ShownSpec,ShownChange,Score,SpecScore,ScoringBasis,Judge,SpecJudge,JudgeSession}.cs`, `ModelBench/Authoring/ReferenceSpec.cs`, `README.md`
- Create: `ModelBench/Judging/PromptFrame.cs`
- Test: `SpecJudgeTests.cs`, `ReferenceSpecTests.cs`, `JudgeTests.cs` (and its `.Spec.cs`), `FinalsReportTests.cs`, `Mocks/MockScoring.cs`

**Design:**
- One rule says which parts of a spec are left out, in `ShownSpec`, used by the spec judge and by `--reference-spec`: a part under a `##` heading whose first word is Design, Slices or Plan, in any case, up to the next `#` or `##` heading outside a code fence. `## Planning` and `## Plan-limit errors` are kept.
- A stored score, of a change and of a spec, also holds the judge's effort and a hash of the prompt's fixed words. The hash is made from the prompt as it is written, with fixed placeholders for the texts, so no number has to be raised by hand. A score stored without the two is made again.

- [x] **Step 1:** One rule for the left out parts (criteria 49 and 51), failing tests first.
- [x] **Step 2:** Effort and fixed words in the basis of both scores (criteria 14 and 51), failing tests first.

## SFGR-685: the judge's score in the writing leaderboard

### Task 91: Counted runs, then the score, then tokens (criterion 57)

**Files:**
- Modify: `Judging/WritingLeaderboard.cs`, `Judging/Report.cs`, `WritingLeaderboardTests.cs`, `../README.md`

**Design:**
- `WritingLeaderboard.Write` also gets the report's scores by run (`ReportInputs.Scores`).
- A row is ranked if its ladder is finished and every counted run has a score.
- Ranked rows with equal counted runs are split into tie groups from the best score down. The comparison is in whole numbers (`10 * (best points - points) <= 3 * counted runs`), so that exactly 0.3 ties.
- The new column is `Score of counted runs`, so that it is told apart from `Score` of the tables. The table without skills keeps its columns.

- [ ] **Step 1: Failing tests**

```csharp
Assert_setups_with_equal_counted_runs_are_ordered_by_the_score_of_those_runs()
Assert_a_score_ties_up_to_0_3_below_the_best_and_then_tokens_decide()   // theory: exactly 0.3, just above
Assert_ties_do_not_chain()
Assert_a_setup_with_a_counted_run_not_scored_gets_no_rank()
Assert_setups_without_a_rank_are_not_ordered_by_score()
Assert_a_score_of_a_run_that_is_not_counted_adds_nothing()
```

- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*WritingLeaderboardTests'`: the new tests fail.
- [ ] **Step 3:** implement; the same run passes, and `ReportTests` and `RunRecordsTests` (existing tests) too.
- [ ] **Step 4:** README, "The report".
- [ ] **Step 5:** commit `SFGR-685: The writing leaderboard orders by the judge's score`.

## SFGR-692: finding judges that guess less

### Task 92: Whole project for the clean-case judge, two rules for the judges (criteria 29 and 56)

A small change: this task is its short plan. The user approved the three changes on 1 Jan 2027.

**Files:**
- Modify: `../judge-clean-findings.md`, `../judge-findings.md`, `ModelBench/Judging/CleanFindingChecks.cs`, `README.md`
- Test: `CleanFindingChecksTests.cs`, `Mocks/MockRepository.cs`
- Existing tests: `CleanFindingChecksTests` (the two on links too), `FindingMatchesTests`

**Design:**
- The material of a clean change holds the diff and then every file `Workspace.ListModelFiles` lists under `src/` and `tests/`, links left out, in place of the files the diff names. A clean spec gets no files, as before. The prompt's line on what stands below says so too.
- Both new rules are sentences in the prompt files. No test repeats their words.
- Stored checks and matches keep their keys, so nothing is asked again by itself.

- [ ] **Step 1: Failing test:** `Assert_the_judge_of_a_finding_on_a_change_gets_every_source_and_test_file()`: an untouched file under `src/` and one under `tests/` are in the prompt, a file outside both is not.
- [ ] **Step 2:** `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*CleanFindingChecksTests'`: the new test fails.
- [ ] **Step 3:** implement; the same run and `FindingMatchesTests` pass.
- [ ] **Step 4:** README, "Match the findings" and "Check the findings on the clean case".
- [ ] **Step 5:** commit `SFGR-692: The finding judges guess less`.

## SFGR-691: four unclear points of the judge rubrics

### Task 93: Settle the four points (criteria 14 and 51)

A small change: this task is its short plan.

The user approved the four points on 1 Jan 2027.

**Files:**
- Modify: `tools/model-bench/judge-spec.md`, `judge.md`, `README.md` ("Score the specs")

**Design:**
- `judge-spec.md`: a point the ticket puts out of scope is no open choice (leaving it out or listing it as out of scope is right, deciding it is an extra). Any part that only says how it is built is ignored, whatever its heading; a criterion is no such part.
- `judge.md`: 3 is an extra that leaves the asked and the existing behavior unchanged, 2 one that changes the asked or the existing behavior where a caller can see it; code the ticket's solution needs is no extra. Style means fitting the surrounding code in the files shown; a different correct design scores the same.
- No code changes: `ShownSpec` still leaves out the Design, Slices and Plan parts, and stored scores are made again because the rubrics' hashes change.
- Tests: none new. The rubrics are text that the judge model reads; no test quotes them. Existing tests: `JudgeTests`, `SpecJudgeTests` (a changed rubric is scored again).

- [ ] **Step 1:** Edit the two rubrics and the README; existing tests pass.
- [ ] **Step 2:** commit `SFGR-691: The judge rubrics settle four unclear points`.

## SFGR-690: reading a review does not depend on its format

### Task 94: Read more finding forms, and judge an unread review whole (criteria 69 to 73)

The user approved this change on 1 Jan 2027.

**Slice:** how a stored or fresh review is read and handed to the judges - tests: 69, 70, 71, 72, 73

**Files:**
- Create: `ModelBench/Running/ReviewLine.cs` (what one line is)
- Modify: `ModelBench/Running/{ReviewFindings,ReviewVerdicts}.cs`, `ModelBench/Judging/{FindingMatches,FindingJudge}.cs`, `ModelBench/ModelBench.csproj`, `../judge-clean-findings.md`, `README.md`
- Test: `ReviewFindingsTests.cs`, `ReviewVerdictsTests.cs`, `FindingListTests.cs` (new), `FindingMatchesTests.cs` (and its `.Minor.cs`), `CleanFindingChecksTests.Answers.cs`, `MinorFindingsTests.cs`, `RunKeyTests.cs`
- Existing tests: `CleanFindingChecksTests`, `ReviewTestTests`, `ReviewLoopTests`, `HandoffLoopTests`, `WorkflowFollowedTests`, `ReportTests`, `RunKeyTests`, `MinorFindingsTests`

**Interfaces** (names other code calls stay as they are):
- `ReviewLine.Read(string line) : ReviewLine`, with `LineKind` (blank, finding, label, start of another part, heading, fence, table row, list item, prose), the severity and the text found.
- `ReviewFindings.Read(string text) : IReadOnlyList<Finding>` goes through the lines and keeps the open finding and the label above it. `Finding.Text` may hold several lines.
- `ReviewFindings.HasMinor(string text) : bool` reads the same list, so the review loop sees the Minor findings the judge sees.
- `ReviewVerdicts.Read(string text) : ReviewVerdict`.
- `JudgedReview.ListFindings(ReviewResult) : IEnumerable<string>` gives the whole reply where criterion 73 says. `ListMinorFindings` reads with `ReviewFindings.Read`.

**Design:**
- `FindingJudge` indents the further lines of a finding, so the numbers stay apart.
- The clean check's prompt says how to answer a finding that is a whole reply.
- `ReviewLine.cs` is a rule text of the reviewer like `ReviewFindings.cs`: its words are in the run key. So reviews of the two review tests, runs with a reviewer and runs by handoff are made again, and a finding with further lines is judged again.

**Review focus:**
- A reply in the answer form of `review-pass` with `Set aside` and `Branches and loops` after the findings: their lines join no finding.
- A `Not clean` review with only Minor findings read is not judged whole.
- A CRLF reply reads as an LF one.
- A failed review keeps what it had: no whole reply is judged.
- A clean review with a Minor finding in a new form still gets its fix in the review loop.

- [ ] **Step 1:** Failing tests.
  - `Assert_other_forms_of_a_finding_are_read`, `Assert_the_bullets_under_a_severity_are_its_findings` (69)
  - `Assert_a_finding_keeps_its_continuation_lines`, `Assert_a_finding_ends_before_what_does_not_belong_to_it` (70)
  - `Assert_none_lines_and_prose_are_no_findings` (71)
  - `Assert_a_minor_finding_in_any_form_is_fixed` (69, in the review loop)
  - cases in `ReviewVerdictsTests` for words after the verdict and a closing fence (72)
  - `Assert_a_reply_with_no_finding_parsed_is_judged_whole`, `Assert_a_finding_parsed_in_an_unreadable_review_is_listed`, `Assert_a_clean_empty_or_failed_review_has_no_finding`, `Assert_a_reply_with_only_a_minor_finding_parsed_is_not_judged_whole`, `Assert_a_clean_case_reply_with_no_finding_parsed_is_checked_whole` (73)
- [ ] **Step 2:** `dotnet test --project ModelBench.Tests --filter-class '*ReviewFindingsTests' '*ReviewVerdictsTests' '*FindingListTests' '*FindingMatchesTests' '*CleanFindingChecksTests'`: the new tests fail.
- [ ] **Step 3:** Implement; the same run and the existing tests above pass.
- [ ] **Step 4:** README, "With a reviewer", "The review test", "Match the findings" and "Check the findings on the clean case".
- [ ] **Step 5:** commit `SFGR-690: A review's format no longer reads as nothing found`.

## SFGR-693: every code and spec score is the mean of three judge groups

### Task 95: Three scores per change and spec (criteria 14, 15, 51, 52)

A small change: this task is its short plan.

The user approved the change, about tripling judge usage, on 1 Jan 2027.

**Files:**
- Modify: `ModelBench/Judging/{ScoringGroup,ScoreStore,Judge,SpecJudge,JudgeCalls,RunScores,SpecRunScores,ReportInputs,Report,SpecReport,SpecLeaderboard,FinalsReport,HandoffComparison}.cs`, `ModelBench/JudgeCommand.cs`, `../README.md`
- Create: `ModelBench/Judging/{JudgedScore,ReferenceSpread}.cs`
- Test: `JudgeTests.cs`, `SpecJudgeTests.cs`, `JudgeReportTests.cs`, `SpecReportTests.cs`, `SpecLeaderboardTests.cs`, `FinalsReportTests.cs`, `HandoffComparisonTests.cs`, `Mocks/MockScoring.cs`

**Design:**
- One judge score stays one file with today's fields: `<hash>.json`, then `<hash>.2.json`, `<hash>.3.json` and on. A file is written over only if it is on another basis or judge model. So a single score stored before is the first of the three, and a stop loses nothing stored.
- `ScoringGroup` plans a ticket's groups from the number of scores each change still misses: one round per missing score, the changes shuffled anew in each round, the reference in every group.
- A change's or spec's score is read as one value: the judge model and all its points. Only the points of the model in `<hash>.json` count, and a test covers files from two models. It is complete at 3. Reports, finals and the comparison take the mean (`decimal`), and round sums before comparing them, so that thirds do not decide a tie.
- The reference's spread is a table per ticket in the writing part and the spec part of the report.

- [x] **Step 1:** Failing tests for the three groups, the mean, the reference's stored scores, the resume and the single stored score (criteria 14 and 51).
- [x] **Step 2:** Store and judges until they pass: `dotnet test --project tools/model-bench/ModelBench.Tests --filter-class '*JudgeTests' --filter-class '*SpecJudgeTests'`.
- [x] **Step 3:** Failing tests, then the report and finals: the mean, incomplete as not scored, the spread (criteria 15 and 52).
- [x] **Step 4:** README, "What is stored", "Score the changes", "Score the specs" and "The report".
- [x] **Step 5:** commit `SFGR-693: Three judge groups per score`.
## SFGR-700: what a later comparison with new models needs

Spec approved by the user on 1 Jan 2027 ("Approve the 700 spec", relayed by the coordinating session), with the defaults of the three open decisions. Rules: [rules.md](rules.md) 74 to 78.

### Task 97: Each result keeps its origin, and a cloud session packs its files (criteria 74 to 78)

**Slice:** results record when, where and on what they were made; `--pack`; the README - tests: 74, 75, 76, 77, 78

One pull request, over the size guide of handling-tickets: the ticket asks for one change before any real run, and its brief for one task and one PR. The PR says so.

No file that a run's key embeds changes (`ModelBench.csproj`: `Local/`, `Sessions/Wrappers/`, and the others named there), so stored results stay current, as campaign.md assumes. No file the hand-started mock server takes changes either (`mock-server/Directory.Build.targets`): its hash line is outside this task's files.

**Design**

- Where a result comes from is one record, `RunOrigin`, in one property `Origin` of `RunResult`, `SpecResult` and `ReviewResult`: `DateTimeOffset StartedAt`, `MachineFacts Machine`, `IReadOnlyList<string>? OllamaSettings` (null: the setup has no local model), `IReadOnlyList<LocalModelFacts> LocalModels` (empty then). A result stored earlier has no `Origin`. `--regrade` copies the first result, so it keeps it.
- `RunRecord` gets the origin from `RunOptions.Origins`, before the copy is made. The machine and the settings are read once per call, at the first run that needs them; the settings and the models only for a setup with a local role. Without a machine named (`RunOptions` built by a test) every fact is `unknown`.
- A local model's digest and quantization come from Ollama's `GET /api/tags` (`models[].name`, `digest`, `details.quantization_level`), read at each run's start for the setup's local writer and reviewer, behind `IModelCatalog`; a name without a tag is listed as `name:latest`, as `/api/ps` lists it. The context size each session was given is already in `LocalLoad`; `ReviewResult` gets `LocalLoads` too. A failed or late call (10 seconds) gives `unknown`.
- The machine is read behind `IMachine`, in a new folder `ModelBench/Machines/`, which no run key embeds. Linux: files under a root folder, and `nvidia-smi` for an NVIDIA card. Windows: two PowerShell calls (processor and RAM; the display devices that are present, each with its class key's `DriverDesc`, `HardwareInformation.qwMemorySize` and `DriverVersion`); the system's and the user's environment variables for the settings come from `Environment.GetEnvironmentVariables(EnvironmentVariableTarget)`, handed in as a function. Each program call has a limit of 10 seconds; a call that does not end well gives `unknown` and throws nothing.
- Why PowerShell and not the registry alone: the class key keeps entries of cards that are gone, and only Plug and Play says which are present.
- `--pack` is a task of its own (`BenchTask.Pack`) that only reads files and writes `results.zip`.

**Interfaces**

- `public interface IMachine { Task<MachineFacts> ReadFactsAsync(); Task<IReadOnlyList<string>> ReadOllamaSettingsAsync(); }`
- `public interface IModelCatalog { Task<IReadOnlyList<LocalModelFacts>> ReadAsync(IReadOnlyList<string> names); }`, `public sealed record LocalModelFacts(string Name, string Digest, string Quantization)`; `OllamaCatalog(Uri server, HttpMessageHandler handler)`; `UnknownCatalog`.
- `public sealed record MachineFacts(string Os, string Processor, string RamBytes, IReadOnlyList<GraphicsCard> GraphicsCards)`, `public sealed record GraphicsCard(string Name, string VramBytes, string Driver)`; `MachineFacts.Unknown`, every text `unknown`, one card of `unknown`s.
- `ThisMachine(IReadOnlyDictionary<string, string> environment)` picks `WindowsMachine`, `LinuxMachine` or, on another system, `UnknownMachine`.
- `public sealed class RunOrigins(IMachine machine, IModelCatalog catalog, TimeProvider time)`: `Task<RunOrigin> StartAsync(Setup setup)`.
- `CommandLine.Machine` (init, default `UnknownMachine`, so that no test reads the real machine; `Program.cs` sets `ThisMachine`) and `RunOptions.Origins` (init, default of `UnknownMachine` and `UnknownCatalog`). `CommandLine.CreateOptions` builds the origins with `Machine`, an `OllamaCatalog` at `ModelServer` and `Time`.
- `public sealed class ResultPack(string resultsFolder)`: `Packed Write()`, with `Packed(string File, int Count)`; `ResultPack.FileName` is `results.zip`.

**Files**

- Create: `ModelBench/Machines/{IMachine,MachineFacts,ThisMachine,UnknownMachine,LinuxMachine,LinuxGraphics,LinuxOllamaSettings,WindowsMachine,OllamaSettings,ProgramQuery,IModelCatalog,OllamaCatalog}.cs`, `ModelBench/Running/{RunOrigin,RunOrigins,ResultPack}.cs`, `ModelBench/CommandLine.Pack.cs`
- Modify: `ModelBench/Running/{RunRecord,RunResult,SpecResult,ReviewStore,ResultStore,TicketRun,SpecRun,ReviewRuns}.cs`, `ModelBench/{Program,CommandLine,CommandLine.Checks,RunCommand}.cs`, `../README.md`
- Test: `OllamaSettingsTests.cs`, `LinuxMachineTests.cs`, `WindowsMachineTests.cs`, `OllamaCatalogTests.cs`, `RunOriginTests.cs`, `ResultPackTests.cs`, `Mocks/MockMachine.cs`, `Mocks/MockLocalRun.cs`
- Existing tests: `RunRecordsTests.cs`, `ResultStoreTests.cs`, `RegradeTests.cs`, `CommandLineTests*.cs`, `ReviewTestTests*.cs`, `SpecTestCommandTests.cs`

**Steps**

- [x] **Step 1:** Failing tests, then the code, for the settings (`OllamaSettingsTests`): `Assert_only_ollama_variables_are_kept_in_name_order`, `Assert_a_secret_is_stored_as_set` (`OLLAMA_API_KEY=abc` gives `OLLAMA_API_KEY=set`; also `TOKEN`, `SECRET`, `PASSWORD`, `AUTH`), `Assert_a_password_in_an_address_is_hidden` (`OLLAMA_HOST=http://ann:pw@box:11434` gives `OLLAMA_HOST=http://***@box:11434`, and `ann:pw@box` gives `***@box`), `Assert_keep_alive_is_no_secret`.
- [x] **Step 2:** `LinuxMachineTests`, on a made root folder and canned program answers: `Assert_the_facts_are_read_from_proc_and_sys` (`model name`, `MemTotal: 16473216 kB` gives `16868573184`, an amdgpu card with `mem_info_vram_total` and the driver `amdgpu 6.18.0`), `Assert_an_nvidia_card_is_read_from_nvidia_smi` (MiB to bytes), `Assert_a_machine_without_anything_to_read_is_unknown`, `Assert_a_card_whose_program_fails_keeps_unknown_vram`, `Assert_the_settings_of_the_running_server_are_read`, `Assert_the_service_settings_stand_in_for_an_unreadable_server`, `Assert_settings_without_a_server_or_service_are_unknown`, `Assert_no_setting_is_an_empty_list`.
- [x] **Step 3:** `WindowsMachineTests`, with canned PowerShell answers: `Assert_the_facts_are_read_from_powershell`, `Assert_a_card_without_the_full_vram_figure_is_unknown_there`, `Assert_a_failed_or_late_call_leaves_the_facts_unknown`, `Assert_a_users_setting_wins_over_the_systems`. Then `WindowsMachine`. Run its two scripts once with PowerShell 7 and stand-in cmdlets, to catch syntax and output faults; the real run is the user's (Not tested).
- [x] **Step 4:** `OllamaCatalogTests`, on a canned handler: `Assert_digest_and_quantization_are_read_for_each_named_model`, `Assert_a_name_without_a_tag_finds_the_latest`, `Assert_a_missing_model_or_a_failed_call_is_unknown`. `RunOriginTests`, with `MockMachine` and a mock catalog: `Assert_a_run_stores_its_start_in_utc_and_the_machine` (writing run, spec run, review, spec review), `Assert_a_local_run_stores_the_settings_and_the_models` (name, digest `17052f91a42e`, quantization `MXFP4`, context size in `LocalLoads`, in a review too), `Assert_a_run_of_claude_models_stores_no_settings_and_no_models`, `Assert_the_machine_is_read_once_for_all_runs_of_a_call`, `Assert_a_command_stores_the_facts_of_its_machine` (through `CommandLine.Machine`; that `Program.cs` sets `ThisMachine` is not tested, and the PR says how the user checks it), `Assert_a_result_stored_earlier_still_reads`; `RegradeTests`: `Assert_a_regraded_result_keeps_its_origin`. Then the code.
- [x] **Step 5:** `ResultPackTests`: `Assert_the_zip_holds_results_changes_specs_scores_and_reports` (all twelve run folders' kinds; no transcript, log, `unfinished/`, `guard-holes/`, work folder list, rehearsal or reference), `Assert_a_second_pack_replaces_the_first`, `Assert_pack_without_results_says_so_and_writes_nothing`, `Assert_pack_takes_no_setup_and_no_other_task`. Then `ResultPack` and `--pack`.
- [x] **Step 6:** README: "In a cloud session" (`--judge`, `--report`, `--pack`, send `results.zip` in the chat), "The full run in two parts", "What is stored" (`Origin`, digest, quantization), a section "Keeping results for later" with the list of user names and paths for SFGR-695 and how to judge earlier and new runs together (criterion 78).
- [x] **Step 7:** `sh .githooks/check` passes in the push; commit `SFGR-700: The model benchmark records what a later comparison needs`.

**Review Focus**

1. A cloud container with no card and unreadable files: all `unknown`, the run stored (Step 2).
2. PowerShell blocked, slow or failing: `unknown`, the run stored (Step 3).
3. A secret in an `OLLAMA_` value (Step 1).
4. A `result.json` of an earlier version, read by `--report`, `--judge` and `--pack` (Step 4).
5. A second `--pack` must not put the first zip into the new one (Step 5).

Security review findings (commit 686c472):

- A password with a comma in an Ollama address was stored as it was. Fixed, with its test (`Assert_a_password_in_an_address_is_hidden`).
- Comments that only said what the code does. Deleted.

## SFGR-703: planted cases on every ticket

Asked for by the user on 2 Jan 2027: planted defects for the code review test and the spec review test on all 15 tickets, not only on the four review tickets. Rules: [rules.md](rules.md) 27 and 54; the counts of 28, 29, 34, 55, 56 and 62 follow from the cases.

Tasks 98 to 102 are all merged before the first review of either review test, and before the tag of criterion 44 that the review tests run from (a tag already set is moved). A test run before that would rank reviewers over fewer cases and show it as complete. No planted file and none of the code of Task 102 is in a run's key, so results of writing runs and spec tests stay current, and the one-ticket trial does not wait. Task 98 goes first; 99 to 101 may then run side by side (their only shared file is the wiki table).

### Recipe for Tasks 98 to 101

Per ticket 2 planted changes and 2 planted specs, 4 cases, each a `.diff` and a `.md` in `tools/model-bench/tickets/<name>/`. The clean cases are there already: `reference.diff` of Task 69 and the approved `spec.md`. No code changes: the self-test and both review tests already take the cases of any ticket that has them.

- [ ] **Step 1:** `planted-1.diff` and `planted-2.diff`: each is a change to the start with the reference applied, then one defect, as criterion 27 says (it passes the check, fails a hidden test, and changes the reference's tests only as far as the check needs). Each with its `.md` of one line. The two defects of a ticket differ.
- [ ] **Step 2:** `spec-planted-1.diff` and `spec-planted-2.diff`: each plants one error in the approved spec, as criterion 54 says, against `specs/<name>/spec.md`, with its `.md` of one line.
- [ ] **Step 3:** `-- --self-test --builds local` (or `bwrap`). Expected: every ticket `Ready`.
- [ ] **Step 4:** A fresh reviewer confirms each case, its line and its tests, and that the reference and the approved spec have no such error (criteria 27 and 54). An error found in an approved spec or a reference goes to the user before anything changes: a new spec outdates the ticket's reference and its runs.
- [ ] **Step 5:** Add each ticket's row to the table "Review cases" of `docs/wiki/model-bench.md`; a wiki test fails on an unlinked `.md`.
- [ ] **Step 6:** `sh .githooks/check` passes; commit `<KEY> Model benchmark: review cases of <tickets>`.

**Review Focus**

1. A planted change that the ticket or spec does not clearly forbid: a reviewer that misses it is not wrong.
2. A planted change that stands out by itself (a changed test, a comment, another style).
3. A planted spec error that can be seen only against the start's code, which the ticket does not ask for.
4. A second error in a clean or planted case that a good reviewer would rightly report.
5. A diff that no longer applies after a reference or spec changed (Step 3).

### Task 98: Review cases of tier 2

**Slice:** 6 planted changes and 6 planted specs - tests: 27, 54

**Files:** `tools/model-bench/tickets/{2-1-opening-hours,2-2-closed-days,2-3-grace-and-cap}/{planted-<n>,spec-planted-<n>}.{diff,md}`, `docs/wiki/model-bench.md`. In the wiki, "The four tickets of the first stage" becomes "The tickets in the table below".

One pull request per task of 98 to 101, each over the size guide of handling-tickets: almost all of it is case files, and the PR says so.

Steps: the recipe.

### Task 99: Review cases of the rest of tier 3

**Slice:** 4 planted changes and 4 planted specs - tests: 27, 54

**Files:** `tools/model-bench/tickets/{3-1-tool-condition,3-2-member-discount}/{planted-<n>,spec-planted-<n>}.{diff,md}`, `docs/wiki/model-bench.md`. Needs Task 98.

Steps: the recipe.

### Task 100: Review cases of tier 4

**Slice:** 6 planted changes and 6 planted specs - tests: 27, 54

**Files:** `tools/model-bench/tickets/{4-1-reservation-queue,4-2-safe-save,4-3-reminders}/{planted-<n>,spec-planted-<n>}.{diff,md}`, `docs/wiki/model-bench.md`. Needs Task 98.

Steps: the recipe.

### Task 101: Review cases of tier 5

**Slice:** 6 planted changes and 6 planted specs - tests: 27, 54

**Files:** `tools/model-bench/tickets/{5-1-charged-twice,5-2-reservations-vanish,5-3-overdue-midnight}/{planted-<n>,spec-planted-<n>}.{diff,md}`, `docs/wiki/model-bench.md`. Needs Task 98.

Steps: the recipe.

### Task 102: The self-test asks the cases of all 15 tickets

**Slice:** a ticket without its review cases or spec cases is not `Ready`; the README's counts - tests: 27, 54

**Files**

- Modify: `tools/model-bench/ModelBench/Authoring/SelfTest.cs` (`ReviewTickets.Names` lists all 15), `tools/model-bench/README.md`
- Test: `tools/model-bench/ModelBench.Tests/SelfTestTests.cs`; `Mocks/MockStageRepository.cs` also builds tickets from `ReviewTickets.Names`

Needs Tasks 98 to 101 merged.

The runner needs no other change: it plans the cases from the ticket folders, counts the reviews due from them, and takes the fallback's "fewer than 1 in 5" from the share, not from a number of cases.

**Steps**

- [ ] **Step 1:** Failing tests: `Assert_review_cases_are_needed_for_the_review_tickets_only` now expects them of a ticket of every tier; `Assert_a_review_ticket_without_planted_specs_is_not_ready` covers one too.
- [ ] **Step 2:** List the 15 names. Run the tests and `-- --self-test --builds local`. Expected: 15 tickets `Ready`.
- [ ] **Step 3:** README: every place that names the four review tickets or their counts (12 cases, 36 reviews, 24 planted defects, at most 4) gives 15 tickets, 45 cases, 135 reviews, 90 planted defects, at most 17. Also rewrite points 4 and 5 of "Test the tickets" ("and any other with ...") and the sentence "Any other ticket without any such file has no spec cases and can still be `Ready`": every ticket needs both sets of cases.
- [ ] **Step 4:** `sh .githooks/check` passes; commit `<KEY> Model benchmark: the self-test asks the review cases of every ticket`.

**Review Focus**

1. A mock ticket list that grows with the names and changes what other tests count.
2. A ticket with one planted file only: not `Ready`.
3. A spec case whose ticket has no `spec.md`: not `Ready`.
4. A README count left at the old number.
5. A results folder with reviews of the 12 old cases: they still count, and only the new cases are reviewed.

## SFGR-705: named tickets and repeats in the review tests

Rules: [rules.md](rules.md) 79 to 84. A small change, so this is its short plan.

**Design**

- The call of either review test takes `--ticket` and `--repeats` besides the options it shares with the other calls. They are read into the run command as for a run.
- The refusals (80, 81) come before the start check, with the other checks of the call.
- What the tests are given gets two values: the named tickets (none means every ticket with cases) and the repeats (usually 3). Both tests plan their reviews from them.
- With named tickets the review test runs no fallback and prints none of its notes.
- The leaderboards take every stored review. The score and the tie-breaking counts are summed per case as a mean times 3, rounded to 6 places before they are compared; a row ranks when repeats 1 to 3 of every case are there and nothing is unjudged.

**Slices**

1. The options, the refusals and the planned reviews, with no fallback for named tickets; README and usage text - tests: 79 to 82, and 28, 55, 62 unchanged.
2. The report weighs each case the same and counts further repeats in the same table - tests: 83, 84.

**Files** (under `tools/model-bench/`)

- `ModelBench/Running/ReviewCall.cs`, `ModelBench/CommandLine.cs`, `ModelBench/CommandLine.ReviewTest.cs`, `ModelBench/CommandLine.Checks.cs`, `ModelBench/ValueOptions.cs`, `ModelBench/Running/ReviewTest.cs`, `ModelBench/Running/ReviewRuns.cs`; covered by `ReviewTestTests` and `SpecReviewTestTests`.
- `ModelBench/Judging/ReviewRanking.cs` (ranks both leaderboards and builds the `Reviews` column); covered by `ReviewRankingTests`.
- `README.md`.

**Steps**

- [x] Tests first, in `ReviewTestTests` and `SpecReviewTestTests`: a call with `--ticket` reviews only that ticket's cases; `--repeats 2` with it makes 2 reviews of each case; `--repeats 2` without it, an unknown name and a ticket without cases are each a wrong call with no session; a call with `--ticket` after a judged, failing test makes no review without skills.
- [x] Code for slice 1, then the two test classes: expected to pass, the older tests unchanged.
- [x] README: the rows of `--ticket`, `--repeats`, `--review-test` and `--spec-review-test`, both review test sections and the fallback table.
- [x] Test first, in `ReviewRankingTests`: a further repeat of a clean case with a false alarm shows in `False alarms` and `Reviews` of the leaderboard and the row keeps its rank; two setups that differ only in further repeats with the same answers have the same score; with different answers each case weighs the same.
- [x] README: what the report section says of both review leaderboards, the further repeats, the score, the `Reviews` column, and that `Unmatched`, `Invented` and `Failed` are totals, so rows with different numbers of reviews do not compare in them.
- [x] Code for slice 2, then those classes, then `sh .githooks/check`: expected to pass.
