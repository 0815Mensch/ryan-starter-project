# Model benchmark: what a new plan needs to know (2026-12-25)

## Decisions by the user
- Question to answer: which model, effort level and way of working can be trusted with which kind of ticket.
- Quality matters, never time. For Claude the measure is tokens (stay within usage limits), plus one weighted figure (cost at API prices). No before/after limit readings per run: they are account-wide and include parallel sessions. At most one calibration batch with nothing else running.
- Always start at the lowest level; move up only on failure. A setup stops after the first tier it fails.
- 3 tickets per tier, 3 repeats. User proposed 10 tiers, accepted 5.
- Everything invented, public, in the starter project; example Jira-style tickets as files, not in Jira. Training on them is accepted.
- Comparison per ticket: an Opus solution reviewed by fresh Opus until good; blind quality judging.
- Setups: one model, self-review, writer plus reviewer; with and without skills. Local models too.
- A chain is picked as a combination, not from the overall best: the writer must be strong at writing and the reviewer strong at reviewing, and they should be good at different things. Two strong writers that review badly make a bad chain.
- Reviewing is benchmarked on its own (review test: fixed changes, clean and with planted defects), since self-review gain says little about a strong writer.
- Every step reviewed by an Opus reviewer, re-reviewed after fixes. Short answers and short artifact.
- The earlier one-off benchmark and its results: deleted on the user's order.
- 2026-12-26: superpowers is not part of the with-skills setup; the repository's own skills replace it.
- 2026-12-26, relayed by the master: the spec update is fine for now and is redone later with Fable; Fable writes the benchmark comparison and reviews it.
- 2026-12-27, relayed by the master: no local model is picked before it is benchmarked. Spec and plan were rewritten in stages; the spec offers a small first run after stage 1 as a choice, not decided.
- Relayed by the master: nothing is benchmarked until merged; ticket key in commit and PR titles, no tracker links in the starter.
- My assumptions, not the user's: a tier passes at 8 of 9; runner in C# (starter rule); tickets independent on one base project.

## Probe runs and observed behaviour
Claude Code 2.1.356, two Haiku probes with the normal login:
- `--setting-sources ""` + `--strict-mcp-config` + all `CLAUDE*`/`ANTHROPIC*` variables removed: login works; no user settings, memory or installed plugins.
- With skills, `--setting-sources project` loads the copy's skills; `doctor` and `plugin-authoring` still appear although bundled skills were disabled.
- The account email is always in the context. Built-in plugins stay.
- `rate_limit_event` carries 5-hour and weekly utilization.

From the old benchmark:
- `modelUsage` of a resumed session is a running total: count each session once. A cut-off call reports nothing; a crash may report zeros.
- Plain `haiku` runs at medium effort.
- Ollama thinks unless the request says `thinking: disabled`, which Claude Code never sends: a proxy is needed. gemma4 ignores effort; gpt-oss obeys low/medium/high.
- Claude Code does not know the Ollama context size (64k given; gpt-oss reached 62k, Haiku 75k on a bigger task).
- A forked review skill sees only its arguments. `review-pass` wants a temporary clone and deliberate breaking, so with shell limits it rejected good work: review rounds measured the harness.
- Models write `cd "<folder>" && sh .githooks/check`, pipes, redirects, `bash .githooks/check`; narrow allow lists refuse these and cost turns.

Tested since: a PreToolUse hook denies under `acceptEdits` (plan, "Facts checked"). To be checked while implementing the plan: the effect of `CLAUDE_CODE_DISABLE_CLAUDE_MDS` (Task 2 probe) and of `CLAUDE_CODE_MAX_CONTEXT_TOKENS` (Task 9 probe), and the shape of error results (Task 3, from a throwaway server; a used-up limit stays unverified until one happens). From docs only: an allow list does not stop read-only shell commands, and `acceptEdits` approves `rm`, `mv`, `sed` and similar.

## Traps
- A copy with git history, or a shared worktree, can leak the real solution. A file list given to some setups and not others makes them unfair.
- `core.autocrlf=true` on the Windows PC: exported files are CRLF and LF diffs no longer apply.
- Inherited `GIT_DIR` etc. makes git in the copy write into another repository.
- A usage limit, login or connection failure looks like a model failure unless told apart. A known flaky test counts against models.
- The same model as writer and reviewer must keep two separate levels.
- Old result files reused after a restart; results mixed after a ticket or rule changed.
- A project named `Task` collides with the .NET namespace.
- Starter rules: all code C#; WikiTests fails on any unlinked `.md`; the `.editorconfig` test exemptions cover only `tests/**`; Sonar flags literal paths and URIs.
- `gh` is at `C:\Program Files\GitHub CLI`, not on PATH. `sh` is only beside Git.
- Deliberate-break tests by a reviewer created a folder on `C:\`: tell reviewers never to remove a safety guard against real paths.

## Review findings, by cause

### Spec reviews
- Borrowed skill text contradicted the harness: clone demands, files the reviewer lacks, "clean clone" wording, mentions of PRs and trackers.
- Undefined outcomes: flagged runs, turn/time/context limits, hanging tests, unresolved reference rounds, reference failing hidden tests.
- A model could pass by weakening rules, the check script, or adding rule files and suppressions.
- Isolation left open: user settings, plugins, CLAUDE.md, web tools; no place for skills in the copy; missing `.gitignore`, `.gitattributes`, solution file.
- One base project cannot serve tickets that build what others need; start did not have to pass the check, so a visible test could give the bug away.
- Stale or incomparable results: nothing marked a run outdated; a Claude Code version change could make a tier impossible.
- Judging: no rubric, grouping, stored place, rescoring rule or reference score; tokens not split by role and model.
- Story format conflicts with vague top-tier tickets; slice order impossible or too large; folder names with `:`; scores and results committed by accident.
- Thinking on/off could not be written in a setup.

### Plan reviews
- Shell rules assumed an allow list restricts; a denying hook is needed, and it must still allow reading the session's own saved long output and `2>&1`.
- No entry point until late; no owner for "one run end to end"; several slices without named tests.
- Path check missed Glob patterns, `~`, `$HOME`, `/c/...`, `/tmp`.
- Reviewer could edit the copy. Model aliases not resolvable before the run. `ollama serve` needs start/stop, not run.

### Code, steps 1-2
- Cut-off resumed call replaced the session's earlier tokens (usage treated as always a total).
- Git inherited the caller's `GIT_*` variables. Destination outside temp could be deleted. Start commit could be signed by user settings.
- `fable` parsed as a local model; cloud models accepted thinking switches.
- CLAUDE.md above the copy could load; isolation settings had no tests.
- Error reasons (`errors` list) dropped; success written as null; unnamed same-type arguments; comments repeating code.

### Code, step 3 (grading): the 5 Critical
1. Right work failed: the check diffs lock files against the index, which had been reset; the model cannot stage.
2. Weakenings unseen: scanning a git diff the model can influence (`.gitattributes`, `.gitignore`, `obj/*.props`, UTF-16, non-ASCII names), case-sensitive names, missing patterns.
3. Removed rule files still had effect: the model's old `bin/obj` meant nothing was recompiled.
4. Harmless work flagged: words matched anywhere, e.g. `HasNoWarnings`, `TreatWarningsAsErrors=true`.
5. Time limit escaped: a child holding the output open kept the runner waiting.

Also: timeout indistinguishable from failure; a style fault failed the hidden tests too (warnings as errors); missing `src/` crashed the runner; input not sent as UTF-8; a failing check had no test.

Fixes for step 3 are committed on `model-bench-3-grading` but their re-review was stopped: treat them as unverified.

### Task 8 (reviewer)
- A property added to a record that `RunKey` serializes (`Limits`, `ModelIds`) changes every key, and so makes every stored result outdated. Use a method, or accept it knowingly.
- The review and fix prompts and the verdict reading are in the key only for setups with a reviewer, as embedded sources (`RuleSource.CountsFor`). A new file of the review rounds must be added there.
- Copying a changed folder over the start: remove the folders that become empty too, or a file that took a folder's name cannot be written.
- A test that starts bubblewrap through `bash -c` needs `UserShell`: bash replaces itself with its last command, so `--die-with-parent` then watches the test's pool thread and kills the command (exit code 137) when that thread ends.

### Task 9 (writer)
- `dotnet run <file>.cs` does not see a change in a source file that a `Directory.Build.targets` adds: it runs the old build. `mock-server/MockServer.cs` carries a hash of those files as a property, and a test holds it.
- Ollama reads its own `think` field before the effort of a request, so the proxy removes it from Responses calls.
- A prompt that is too long is worded differently by each API of Ollama. The proxy knows several phrases (`AnswerReader`).
- Probed with Claude Code 2.1.358 against the mock server: with `CLAUDE_CODE_MAX_CONTEXT_TOKENS=64000`, an answer that reports 60000 input tokens makes it compact before the next step. Without the variable it goes on.
- Ollama matches the names of a JSON request whatever their case, the last one winning, and runs a `web_search` tool itself on `ollama.com`. So the proxy rebuilds a request from the exact names it knows, and passes on only tools the wrapper runs. A new field or kind of tool a wrapper needs has to be added there.

## The spec test apart from the writing test (31 Dec 2026, SFGR-620)
- Decided by the user: writing runs, with and without skills, get the same approved spec per ticket; the spec test runs on its own, from the same tickets, judged against a Fable reference spec that the user approves; all 15 code references are made new from those specs, and none of the earlier ones is kept or compared.
- It replaces the spec score of SFGR-619 (starter pull request 230), which is not merged.
- The user reviewed the first version of this change (31 Dec 2026): the spec judge is blind like the judge of code; the spec test runs only with skills; it gets its own leaderboard; spec review is a test of its own with its own leaderboard; design is scored nowhere else. The aim in the end is a chain of up to four models, one per leaderboard (spec writing, spec review, code writing, code review).
- Then the user asked (31 Dec 2026) for ordered leaderboards of the writing test and the code review test too, so that all four tests have one. Then (31 Dec 2026): a review leaderboard must punish false alarms, so it orders first by planted defects found minus clean cases rejected, not by the found ones alone. And (31 Dec 2026): finalize rewrites the spec file, so a rule that any edit outside `## Plan` fails a run would have failed every run; the user chose to protect the criteria alone, their numbers and words. And the ticket rule (31 Dec 2026): where the user is not happy with a reference spec that passes every check, the ticket may be the cause; it is then written so that a good spec can follow from it. And (31 Dec 2026): a clean case can hold a real problem, so a "Not clean" answer on it is a false alarm only where no Critical or Important finding of it is valid.
