# Model benchmark runner

The code of the [model benchmark](../../docs/wiki/model-bench.md).

**Warning: a Claude model works on this computer, with your rights.** ([A local model](#local-models) works in the sandbox.) Its shell runs only the commands on [a short list](#what-its-shell-may-run) and its file tools are refused [paths outside its folder](#paths-outside-its-folder), but the builds and tests it starts run code it wrote. [The sandbox](#builds-in-the-sandbox), the usual build place, holds only the two builds that grade a run and the check before a review: what the model builds and tests in its own session still runs on this computer, and can read, change or delete everything you can. So can all builds with `--builds local`. On Linux, [`--builds bwrap`](#builds-in-bubblewrap) closes in all of them and the model's shell, which may then run anything.

The runner gives one ticket to a model, in a `claude` session without your settings, lets [a second model review the work](#with-a-reviewer) if the setup names one, grades the work with hidden tests and the project's own check, and stores what came out. It does so for the tickets you name, or [climbs the ticket tiers](#the-ladder). It needs `git` 2.41 or newer (on Windows with the `sh` that comes with it), the .NET SDK and a logged-in `claude`, and [`sbx`](#builds-in-the-sandbox) for the usual build place.

## Run it

Set up [the sandbox](#builds-in-the-sandbox) first, or name another build place. A run, `--reference`, `--review-test` and `--spec-review-test` need the ticket's approved spec, `spec.md` in its folder: the copy holds it as `specs/<name>/spec.md`, the prompts hold or name it, and a call that lacks one stops before any session and names the tickets. [The spec test](#the-spec-test) and [`--reference-spec`](#write-a-reference-spec) need none. `--review-test` also needs `final-spec.md`, the [finalized spec](#write-a-reference). From the repository root:

    dotnet run --project tools/model-bench/ModelBench -- haiku@low+skills --ticket <name> --repeats 1

| Part | Meaning | If left out |
|---|---|---|
| `<setup>...` | One or more of `writer[@level][/reviewer[@level]]+skills[-continuous]`, such as `haiku@low+skills` or `haiku@low/opus@high+skills`. A name that is not Claude's is [a local model](#local-models), such as `gpt-oss:20b@think+skills`. `+skills` [adds the project's skills](#with-skills), with its reviews by handoff; `+skills-continuous` lets one session do all of the work, and is refused with a reviewer. A setup without `+skills` is refused: such runs are made only as [a fallback](#runs-without-skills) | Refused; a missing level means `low`, for a local model `nothink` |
| `--wrappers-skills <list>`, `--models <list>` | Runs [the screen](#the-screen), with no setup. Of the other options only `--max-turns`, `--session-minutes`, `--build-minutes`, `--builds` and `--results` are taken | Runs the setups |
| `--finals <list>`, `--models <list>` | Runs [the finals](#the-finals), with no setup. Takes the same other options as the screen. One of `--wrappers-skills` and `--finals` a call | Runs the setups |
| `--ticket <name>` | A folder of `tools/model-bench/tickets/`; give it once for each ticket. Each setup runs each of them, outside the ladder. [The review test](#the-review-test) and [the spec review test](#the-spec-review-test) take only their cases | The setups climb [the ladder](#the-ladder); both review tests take every ticket with cases |
| `--repeats <n>` | Runs of each setup on each ticket, in [the ladder](#the-ladder), on named tickets and in [the spec test](#the-spec-test), or reviews of each case in both review tests, with or without `--ticket` | 3 |
| `--max-turns <n>` | Turns of a session. [With skills](#with-skills) a whole run has 6 times as many; a review of [a review test](#the-review-test) stays one session | 200 |
| `--session-minutes <n>` | Time of a session. With skills a whole run has 4 times as much | 60 |
| `--build-minutes <n>` | Time of each of the two builds that grade a run, and of the check before a review | 10 |
| `--builds <place>` | Where those builds run: `sandbox`, [in Docker Sandboxes](#builds-in-the-sandbox), `bwrap`, [in bubblewrap](#builds-in-bubblewrap), or `local`, on this computer | `sandbox` |
| `--results <folder>` | Where results are kept. Only a folder named `bench-results` is accepted, because the runner empties folders in it and refuses to empty any other | `bench-results/` of the repository |
| `--regrade` | Runs no session and [grades stored local results again](#grade-local-results-again). Refused with a setup, `--ticket`, another build place, `--report`, `--judge`, `--reference`, `--reference-spec`, `--self-test` or `--spec-test` | Runs the setups |
| `--judge` | [Scores the current passing changes and their references](#score-the-changes), then [the specs of the spec test](#score-the-specs). Then [judges which review findings name the planted defect](#match-the-findings) and [checks the findings on the clean case](#check-the-findings-on-the-clean-case). Refused with a setup, `--ticket`, `--report`, `--regrade`, `--reference`, `--reference-spec`, `--self-test` or `--spec-test`; of the other options only `--results` and `--session-minutes` matter | Runs the setups |
| `--rehearse [<model>]` | Runs [the rehearsal](#the-rehearsal): one short run of each wrapper setup. Of the other options only `--list`, `--ticket`, `--max-turns`, `--session-minutes` and `--build-minutes` are taken, and no setup | Runs the setups |
| `--review-test <list>` | Runs [the review test](#the-review-test) with each model of the comma-separated list, such as `haiku,gpt-oss:20b`. Of the other options only `--ticket`, `--repeats`, `--max-turns`, `--session-minutes`, `--build-minutes`, `--builds` and `--results` are taken, and no setup | Runs the setups |
| `--spec-review-test <list>` | Runs [the spec review test](#the-spec-review-test) with each model of the list, as `--review-test` is written. Takes the same other options and no setup | Runs the setups |
| `--spec-test` | Runs [the spec test](#the-spec-test) with the setups, on all or the named tickets | Runs the setups |
| `--reference` | [Writes the reference solutions](#write-a-reference) of all or the named tickets. Refused with a setup or another of these tasks | Runs the setups |
| `--reference-spec` | [Writes the missing specs](#write-a-reference-spec) of all or the named tickets. Refused with a setup or another of these tasks | Runs the setups |
| `--check-launch` | [Prints the hashes of what Claude Code sends first](#how-claude-code-starts), to compare computers. Takes no other option and no setup | Runs the setups |
| `--report` | Runs nothing and shows [the report](#the-report) of the stored results. Refused with a setup, `--judge`, `--reference`, `--reference-spec`, `--self-test`, `--regrade` or `--spec-test`; of the other options only `--results` matters | Runs the setups |

A stored run is not run again while nothing it depends on has changed: the ticket, its approved spec and its project, the prompt, the build rules, the limits, the level and the exact model, the grading rules, the shell list, the path rules and the build place, for `bwrap` also the code of that sandbox, for `sandbox` also the build of the template and the network rules. With a Claude model also how its sessions are started and which variables they get. With a local model also its context size, the proxy's rules and how its wrapper is started. With a reviewer also its model and level, its prompt and the code of the review rounds. With skills also the instructions, skills, hooks, scripts, subagent models and the review method, for a handoff also the code of its reviews, for a local continuous worker also how its wrapper gets subagents. After a change, the old result is deleted before the new attempt, so a stop does not keep it.

## The start check

Before the first session of a call that runs a model (setups, the screen, the finals, `--spec-test`, `--reference`, `--reference-spec`, `--review-test` and `--spec-review-test`), the runner checks, for free, what would else show only after a paid session:

1. A trivial .NET project without packages builds in the call's build place.
2. For each mode the call's Claude sessions may have (without skills, also where only [a fallback](#runs-without-skills) may need it; with skills; with skills as one continuous session), the installed Claude Code runs one trial session against a small server inside the runner, so no model is asked and no login is needed. That server answers with one call of `dotnet restore` in the Bash tool. The session passes if it ends as completed, the guard log holds the call and the call succeeds.

If one of them fails, the runner stops with `Stopped: The start check: ...` and starts no session. It checks once per call, also when every run is already stored. `--judge`, `--regrade`, `--self-test`, `--report`, `--check-launch` and `--rehearse` make no check. A local model has no trial session.

## The spec test

    dotnet run --project tools/model-bench/ModelBench -- --spec-test haiku@low+skills-continuous

Each setup writes a spec of each ticket, or of those named with `--ticket`, 3 times or as `--repeats` says. The session gets [spec-writer.md](spec-writer.md) and works in a copy of the ticket's start that holds the ticket, and no approved spec, hidden test or reference. No code is built or graded. `--judge` [scores these specs](#score-the-specs), and [the report](#the-report) shows them. A `+skills` setup hands the review of its spec to fresh sessions, as [with skills](#with-skills) says. A setup without `+skills` is refused before anything runs.

A stored spec is not made again while nothing it depends on has changed, as [a run](#run-it) is not; the approved spec is not one of those things. A failed run, such as one that wrote no spec, is stored and the call goes on; a run that stores nothing, after a stop or a hole in the guard, ends the call.

## The ladder

    dotnet run --project tools/model-bench/ModelBench -- haiku@low+skills sonnet@low+skills

Without `--ticket`, each setup climbs on its own: the tiers 1 to 5 in order, each with its 3 tickets that have a `reference.diff`, 3 runs of each. A tier passes with at least 8 of its 9 runs. All 9 are made, and the setup stops after the first tier that does not pass. A stored run that is still current counts and is not run again.

With `--repeats` above 3, each tier makes that many runs of each ticket, and repeats 1 to 3 alone decide the pass, the stop and the fallback. With fewer than 3, the setup runs tier 1 alone: no tier passes or stops it, and it has no fallback.

The runner prints the passed runs of each tier and, at the end, the highest tier the setup passed (0 for none). A tier that does not have 3 such tickets halts the setup's climb with a message; the other setups still climb. A run that stores nothing ends the whole call.

## Runs without skills

The benchmark measures how this project works, so every run has [the skills](#with-skills). A run without them is made only for a setup that fails nearly everything with them: fewer than 1 in 5 of its runs there passed, all of them stored. The report shows both, never added up.

| Where | Due when | What then runs without skills |
|---|---|---|
| [The ladder](#the-ladder) | Fewer than 1 in 5 of the climb's runs passed | The ladder, in the same call. Runs on named tickets have no fallback |
| [The screen](#the-screen) | None of a wrapper's and model's 4 runs passed | The 4 screen tickets, once, in the same call |
| [The finals](#the-finals) | A finalist and model pass fewer than 1 in 5 of their runs by handoff, or by continuous worker | The screen tickets, 3 times, in the same call |
| [The review test](#the-review-test) | A model's reviews find at most 17 of 90 planted defects, all judged | Every case, as many times as `--repeats` says, in the next call. Calls with `--ticket` have no fallback |

Without skills a setup keeps its separate reviewer. A setup without one runs as one writer session and a fresh self-review session of the same model, so that it too has a fresh review.

A setup that cannot run without skills is not run so. Today that is every local writer outside Claude Code, with a separate reviewer or with self-review: its session cannot be resumed for a fix. So on the screen and in the finals only the Claude Code wrapper has a fallback. The call says it, and the report names each such setup under "Not run without skills".

## Test the tickets

    dotnet run --project tools/model-bench/ModelBench -- --self-test

This tests the tickets themselves and runs no model. It takes no setup. It tests every ticket, or those `--ticket` names, and uses only `--build-minutes` and `--builds` besides. A ticket is `Ready` if all of this holds:

1. Its start passes the project's check, so that no visible test gives the bug away.
2. Its hidden tests fail on that start. `Assertion` means they build and a test fails. `MissingMember` means they do not build, and every compile error says that something is not there.
3. On a copy with `reference.diff` applied, hidden tests and check pass 5 times in a row.
4. Its review cases hold. Each of the 15 tickets needs them.
5. Its spec cases hold. Each of the 15 tickets needs them.

The review cases are three fixed changes a reviewer gets: `clean` is `reference.diff`, and `planted-1` and `planted-2` are `reference.diff` with `planted-1.diff` or `planted-2.diff` applied on it. Each planted change breaks one thing the ticket asks for, and its `planted-<n>.md` says what, in one line that no reviewer sees. The cases hold if both planted changes and their lines are there, each planted case applies and passes the check, and at least one hidden test fails on it. Their [finalized spec](#write-a-reference) `final-spec.md` has to be there too, with only the sections `## Description` and `## Acceptance criteria`, another text than `spec.md` and every criterion of it. `clean` needs no run of its own: point 3 has tested the reference. [The review test](#the-review-test) uses them.

The spec cases are three fixed specs of a ticket for the spec review test: `clean` is the approved spec `spec.md`, and `planted-1` and `planted-2` are that spec with `spec-planted-1.diff` or `spec-planted-2.diff` applied. A diff names the spec as `specs/<ticket>/spec.md`. Each plants one error: a requirement of the ticket missing or contradicted, a criterion that cannot be tested, or behaviour out of scope. Its `spec-planted-<n>.md` says which, in one line that no reviewer sees. The cases hold if `spec.md`, both diffs and both lines are there, and each diff applies to `spec.md` and changes it. So a changed approved spec whose diff no longer fits is noticed. Nothing is built for them.

Else it is `Not ready`, with the first reason found. The output of the two builds of the start is printed, and that of a failed run on the reference or a case. The exit code is 0 when every ticket tested is ready, 1 if one is not or after a stop, and 2 for a wrong call.

## Write a reference

    dotnet run --project tools/model-bench/ModelBench -- --reference --ticket <name>

This writes the `reference.diff` and the `final-spec.md` of a ticket with a model, for all tickets or those `--ticket` names.

`final-spec.md` is the finalized spec: the spec as the author of the reference solution left it after the finalize step, with only Description and Acceptance criteria. `spec.md` stays as approved, and writers and reference runs start from it. Only [the review test](#the-review-test) shows `final-spec.md`, so that a reviewer gets finished code beside a finished spec. No writer, spec writer, spec reviewer or solving session gets it.

Fable at high effort solves the ticket [with skills](#with-skills) as a continuous worker, its own reviews in subagents included, and never sees the hidden tests or the old reference. After its reply, fresh Fable sessions at high effort review the work, [as for a run](#with-a-reviewer), but with the skills and within the limits of the whole run. The changes under `src/` and `tests/` become the new `reference.diff`, and the spec as the solver left it the new `final-spec.md`, only if all of this holds:

1. The solver never replied `BLOCKED`.
2. The work passes both grades, and [no call got through](#paths-outside-its-folder) to a path outside its folder.
3. A review, at the latest the fourth, ends with `Verdict: Clean`. The solver then fixes its Minor findings, and no review follows.
4. The stored change alone, on a fresh start, passes both grades too.
5. The solver finalized the spec: it has only the sections `## Description` and `## Acceptance criteria`, is not the approved text and keeps every criterion of it.

Else the old `reference.diff` and `final-spec.md` are deleted, the runner says that a person has to look, and the exit code is 1. A usage limit is waited out, [as for a run](#how-a-run-ends), and the ticket is solved again. A stop leaves the old one. After a `BLOCKED` reply there is no further review. Transcripts and the whole change are kept under `bench-results/references/`, apart from the runs. Test the new reference with [the self-test](#test-the-tickets) and read it and its spec.

The solving run is kept with its reviews. While nothing it depends on has changed, [as for a run](#how-a-run-ends) and with `review.md` and the review rules, the next call starts no solving or review session: it reads the stored reply, result and review verdict again, takes the finalized spec from the stored change and grades the stored change alone again. So a rejection from those three stays: for a new solution, delete the run's folder under `bench-results/references/`.

## Write a reference spec

    dotnet run --project tools/model-bench/ModelBench -- --reference-spec --ticket <name>

This writes the `spec.md` of each ticket that has none, of all tickets or those `--ticket` names. An existing `spec.md` is never overwritten.

Fable at high effort writes the spec [with skills](#with-skills) as a continuous worker, its own reviews in subagents included, with the brief of [the spec test](#the-spec-test) and these limits: the spec has only Description, Scope and Acceptance criteria, and names no file, class or method that neither the ticket nor the project has. For a ticket of tier 5 it also names no cause of the bug. After its reply, fresh Fable sessions at high effort review the spec, with the skills and the same limits, at most 4 times, and the writer fixes in between.

The spec is stored in the ticket's folder, without its design, slices and plan parts (as under [Score the specs](#score-the-specs)), only if all of this holds:

1. The writer never replied `BLOCKED`, wrote a spec, and its run did not fail.
2. A review, at the latest the fourth, ends with `Verdict: Clean`. The writer then fixes its Minor findings once, and no review follows.

Else nothing is stored, the runner says that a person has to look, and the exit code is 1. A later call with `--ticket` for a ticket that still has no `spec.md` starts anew. A later call without `--ticket` does not run such a ticket again while its earlier run is kept, that is one that stopped or faulted: its folder stays as it was, the runner says so, and the exit code is 1. A usage limit is waited out, [as for a run](#how-a-run-ends). A stop or a [hole in the guard](#paths-outside-its-folder) stores nothing for its ticket, the runner logs it with what was kept, and the call goes on to the next ticket; the exit code is still 1. The runs are kept under `bench-results/spec-references/`, apart from the others. Read a stored spec before you use it.

## With a reviewer

With a setup such as `haiku@low/opus@high`, the work is reviewed before it is graded:

1. The runner runs the project's check on the work.
2. A new session of the reviewer gets [review.md](review.md), the ticket, the approved spec, the result of the check and the change. It works in a folder of its own, with a duplicate of the copy without its links, and a guard of its own. What it changes there is thrown away.
3. If its verdict is `Not clean`, the writer's session goes on with the review and fixes the Critical and Important findings. Then it starts again at 1.

The verdict is read from the last line of the answer that reads as a verdict line, also where other text follows it. Case, markdown, symbols and a few plain words around it do not matter (`**Final verdict:** ✅ the change is clean`), and the verdict may stand under a heading `Verdict` or be the whole last line. One that says both (`Clean or Not clean`), or `Clean` under a condition (`Clean once the fee is mended`), is not read.

It ends with `Verdict: Clean`, with an answer that has no verdict line (`Unreadable`), or with the fifth review: the writer fixes at most 4 times after `Not clean`. A `Clean` review with Minor findings, also the fifth, goes to the writer's session once to fix them, and no review follows. Then the work is graded as always. The verdict does not decide whether the run passes.

The limits of a session hold for each review, and for the writer and all its fixes together. A reviewer that reaches a limit fails the run as the writer would, and a [hole in the guard](#paths-outside-its-folder) it gets through throws the run out too. A fix that runs out of the writer's time before its first answer counts as the time cap. A setup that names the same model twice is a self-review, in a fresh session too.

## With skills

With `+skills`, as in `haiku@low+skills`, the model works with this repository's instructions, skills and hooks, as a session in this project does. Without it, in [a fallback](#runs-without-skills), it gets only the prompt, the ticket and the approved spec.

- [The copy](#the-folder-a-model-works-in) also holds `CLAUDE.md`, `AGENTS.md` without the master session's start line and first-session section, the skills with their agent files and hooks, and the scripts they run. A bare repository beside it, `origin.git`, stands in for GitHub: the model can push to it, and the project's pre-push hook runs the check.
- The writer gets [writer-skills.md](writer-skills.md) instead of [writer.md](writer.md): the brief of a worker session, filled from the ticket. It follows the full workflow from the approved spec on, with plan and every review; it writes no spec and leaves what the spec asks for as it is. In a writing run it has every reviewer's prompt say `The spec is approved.` Left out is only what cannot exist here: pull request, CI, tracker, merge and answers. A writer under the shell list (a Claude model without `--builds bwrap`) is also told what to do instead of a command its shell refuses.
- Its reviews are the workflow's own, inside the work. The bench review does not follow. In a handoff and a continuous run, `reviewing-work` says what happens to the Minor findings of a clean review, and the runner adds nothing.
- The writer's last line is `READY` or `BLOCKED <what it needs>`, in a handoff also `REVIEW <kind>; <spec path>; <range>`. The brief is the only place that says so: the copy's `AGENTS.md` asks for no line of its own. The line is also read in another case, with markdown, a label (`Status: READY`), a few plain words around it, or more text after it. It is not read if the reply names two of the three, takes its `READY` back (`READY - not yet`) or puts it under a condition (`READY once the tests pass`). Whether `READY` is true is not read from it: the hidden tests and the reviews show that. The runner stores the last one of the run and answers no `BLOCKED`. The work is graded as always.
- [Its shell may run more](#what-its-shell-may-run).
- The limits hold for the whole run, all its sessions and subagents together: 6 times `--max-turns` and 4 times `--session-minutes`. Every request to the model counts as a turn. At the first request past the cap the runner stops the session. A review of [a review test](#the-review-test) or of [the spec review test](#the-spec-review-test) is no such run: it is one session, with `--max-turns` and `--session-minutes` as they are.
- The runner stores the reviews of the run (`ReviewKinds`). In a handoff these are the kinds of the `REVIEW` lines that got a reviewer. In a continuous run it is the `Kind:` of each review subagent's prompt. For Claude Code, that is a prompt of an `Agent` call that names `review-pass`, if the call did not fail. For another wrapper, it is a first message of a conversation at the proxy that begins with `Read .claude/skills/review-pass/SKILL.md` (Pi's `Task:` may stand before it); there the same prompt counts once. A prompt without a `Kind:` is no review's. With each kind it stores the verdict of the pass (`ReviewVerdicts`): in a handoff from the reviewer's reply, for Claude Code from the `Agent` call's result or else from what the subagent said, for another wrapper from the answers in the review's conversation.
- It also stores whether the run followed the workflow (`WorkflowFollowed`): its last reply is `READY`, it had the reviews of its size, each finished, and it kept the approved criteria. A change of under 200 changed lines, not counting tests and `.md` files, needs `combined`. A larger one needs `plan`, `code` with `security` (or, built in slices, two `combined`), and `final`; a smaller change that had these counts too. A review is finished when it ended clean, its `fix` passes included, or had 5 passes; a finding fixed without a `fix` pass leaves it not clean, unless the runner confirmed the fix as word for word. A run that ends `BLOCKED` on a review that is not clean after 5 passes needs only the reviews up to that one. The criteria are kept when `specs/<KEY>/spec.md`, as the run ends, still has every numbered checkbox line of the approved spec with the lines indented under it, in the same words; a ticked box, other line breaks, added criteria and changes to the rest of the file do not count, and one found only under `## Plan` is lost. The flag changes no grade and no ladder step.

The setup says how the reviews are made:

| Setup | Who reviews |
|---|---|
| `haiku+skills` | **Handoff.** The writer starts no reviewer: no session has a subagent tool. At a `REVIEW` line its session is over. A fresh session reviews on the same model and level, and then a fresh writer session goes on with the work |
| `haiku/opus@high+skills` | The same, with the reviewer named. A reviewer with the writer's own model and level is the setup without one |
| `haiku+skills-continuous` | One session does all of the work and starts its reviews as subagents. They run on its own model, whatever a skill or an agent file names, and under the same guard. Their tokens count to the role that started them. A separate reviewer is refused |

In a handoff ([HandoffLoop](ModelBench/Running/HandoffLoop.cs)):

- The reviewer gets the prompt `reviewing-work` gives a review subagent, built from the kind (`spec`, `plan`, `code`, `security`, `final`, `combined` or `fix`), the path and the range of the line, and nothing else the writer wrote. In a writing run the runner adds `The spec is approved.` and no ticket line, so a `spec` review, and a `fix` after one, gets neither a ticket nor the request. In a run of the spec test ([SpecRun](ModelBench/Running/SpecRun.cs)) they get the lines `The spec was written from the ticket in specs/<name>/ticket.md.` and `The spec leaves out Plan on purpose.`, and every writer session gets [spec-writer.md](spec-writer.md) instead of writer-skills.md. A `fix` review also gets the texts of the reviews that were not clean and that neither a `fix` review nor the fix check has covered, else the last review's text. For `code`, `final` and `combined`, and a `fix` after one of them, the runner runs the project's check itself and names the file with its result as the push output.
- The reviewer works in a duplicate of the writer's copy and `origin`, history included, with the instruction files of the start, and after a local writer also its build rules and `tools/`. The runner copies the plain files of both and runs no git on the writer's history. Git's settings and hooks are not taken over.
- A Claude reviewer of a local model's work gets that work as one commit instead, for a `fix` review as two: the files as the last review saw them, and the files now. The range in its prompt is the last commit.
- The next writer session works in the same copy, with the temporary folder kept. It gets the brief, then the whole review. The session before it leaves its notes in `../tmp/next.md`.
- The runner asks for a `fix` review itself if a review was not clean and no `fix` review has covered it, the writer session after the last review changed a file of the copy (instruction files aside), and its last line is `READY` or a `REVIEW` of another kind than `fix`. Before it asks, it runs the fix check (`tools/fix-check`) on that change and the replies of the passes that left findings open: if that says word for word, no such review runs and those findings count as covered. Not clean is by the pass's recorded verdict, so a review without a readable one counts too, and only a `fix` review or this check covers findings, so a `security` review after an open `code` review covers none of them. This pass gets the prompt and the work like a `fix` review of a local writer, and after it, clean or not, a fresh writer gets the findings; a review that session had asked for is not run, and the writer is told to ask again. It counts among the 5 passes of the last review, joined as for the workflow flag, and none is run past them. A continuous run has no such step: one that leaves this pass out is stored as not having followed the workflow.
- It goes on until a writer's last line is no `REVIEW` line and no `fix` review is due, or the run reaches a limit, which stores it as failed. A review without any text ends the run, which is graded as it stands. A usage limit in any session repeats the whole run.
- An unknown kind, a path outside the copy or a space inside a path or range makes the line unreadable, and the run ends there.

A local model gets the same: its session in the sandbox has the copy's instructions and skills. As a continuous worker it also has subagents, which run on that local model too; that is only built for Claude Code, and `+skills-continuous` is refused for every other wrapper. There the runner's proxy counts the requests and refuses the first one past the cap.

How a Claude session's requests are counted was tried with Claude Code 2.1.358: with `--forward-subagent-text` its output holds every request of a subagent, also of one started by a subagent. Without it the last request of each is missing. A compaction, of the session or a subagent, is a request too. It has no answer in the output, so the runner counts the summary that follows it.

With `--builds bwrap` the shell of a Claude model may run anything, and commits and pushes to `origin` work there too: [with skills](#with-skills-in-bubblewrap).

## Local models

    dotnet run --project tools/model-bench/ModelBench -- gpt-oss:20b@nothink+skills --ticket <name>

Any model name that is not one of Claude's is a model that Ollama serves, as writer, as reviewer or as both. Its level is `nothink` (usual) or `think`.

Set it up first:

1. Set up [the sandbox](#builds-in-the-sandbox).
2. Turn Ollama's cloud off: set `OLLAMA_NO_CLOUD=1` where Ollama runs (on Windows, as a variable of your account, see [GPU and KV cache settings](#gpu-and-kv-cache-settings)). The proxy is the first barrier against requests to the cloud, this is the second.
3. Start Ollama and pull the model.

Recommended: run local models as a separate standard Windows user, not an administrator, that holds none of your files, and make every set-up step as that user. If something gets out of a sandbox, it then has only that user's rights.

The context size is the one Ollama runs the model with: you set it on the server, and it may differ between models. It must be at least 64000 tokens, so Ollama's 64k setting passes. Before its first session, a call with a local model loads each of its local models, and where one has less it stops with nothing run or stored and names it. The check loads each local model under the name it is run with, so the copy with its size built in (see [Models in testing](#models-in-testing)) is the one that is checked.

Each session of a local model runs in a new sandbox, and so does each fix after a review. The sandbox shares only [the work folder](#the-folder-a-model-works-in) and reaches only the runner's proxy, at port 11500. Inside, nothing is refused: there is no shell list, no guard and no path check. A Claude model in the same setup still runs on this computer, but the build place must be the sandbox: `--builds local` and `bwrap` are refused.

The runner trusts nothing such a session leaves. It takes only the plain files of the copy, no links or pipes, into a new copy, with every instruction and settings file as in the start, before it makes the diff, asks a reviewer or grades. Only a local reviewer in a [handoff](#with-skills) also gets the writer's git history and `origin`, as plain files.

- After every such session, also one whose sandbox was lost, a link in place of `copy/`, `tmp/`, `home/` or `origin.git/` is replaced by an empty folder, and the runner writes its settings into `home/` through no link.
- A file is left behind, as a link is, if a part of its path is a name that Windows reads as another one: one that ends in a dot or a space or holds a `:`, a short name such as `GIT~1` or `NOTES~1.TXT`, or a device such as `nul`, `aux.cs` or `com1.txt`. So it is in no diff, review or grade.

The wrapper is the tool that runs the model. `~<wrapper>` after the setup names it:

| Wrapper | Tool |
|---|---|
| `claude` | Claude Code, used if none is named and [the finals](#the-finals) have recorded no winner |
| `opencode` | OpenCode |
| `codex` | Codex CLI |
| `pi` | Pi |
| `qwen` | Qwen Code |
| `goose` | Goose |

A reviewer for a local writer outside Claude Code is refused, since its session cannot be resumed for a fix.

Another wrapper is another setup, with a result folder of its own. The version of each wrapper is the one [the template](#builds-in-the-sandbox) holds. When it changes, look in the new version for files it reads as instructions, settings or ignore rules, and add those missing to [InstructionFiles](ModelBench/Sandbox/InstructionFiles.cs) and to criterion 25 of the spec.

These parts do the work:

| Part | Does |
|---|---|
| [LocalSessions](ModelBench/Sessions/Wrappers/LocalSessions.cs) | Runs a session in the sandbox, with the proxy open for as long as it takes |
| [ClaudeCodeLaunch](ModelBench/Sessions/Wrappers/ClaudeCodeLaunch.cs) | How Claude Code is started inside: where the proxy is, the model for its subagents, the context size, an empty settings folder |
| [HomeFolderLaunch](ModelBench/Sessions/Wrappers/HomeFolderLaunch.cs) | What the other wrappers share: an empty home folder with their settings, and how their session is judged |
| [OpenCodeLaunch](ModelBench/Sessions/Wrappers/OpenCodeLaunch.cs) | How OpenCode is started inside: the Messages API, the context size, web, task and skill tools off. It asks again after every error of the server, so after 5 in a row the proxy refuses the next request: OpenCode then ends, and the run is stored as an error of the model |
| [OpenCodeSkillsLaunch](ModelBench/Sessions/Wrappers/Skills/OpenCodeSkillsLaunch.cs) | The same with skills: the copy's `AGENTS.md` and `.claude/skills` are read and the skill tool is on, without the skill that comes with OpenCode. Web and task tools stay off |
| [GooseSkillsLaunch](ModelBench/Sessions/Wrappers/Skills/GooseSkillsLaunch.cs) | Goose with skills: started as without them, since it reads the copy's `AGENTS.md` and `.claude/skills` by itself and has no subagent tool |
| [SubagentSupport](ModelBench/Sessions/Wrappers/Subagents/SubagentSupport.cs) | Which wrappers can run a continuous worker, and how each gets its subagents |
| [CodexLaunch](ModelBench/Sessions/Wrappers/CodexLaunch.cs) | How Codex CLI is started inside: the Responses API, the context size, no bundled skills, no subagents, no web search |
| [CodexSkillsLaunch](ModelBench/Sessions/Wrappers/Skills/CodexSkillsLaunch.cs) | The same with skills: the copy's `AGENTS.md` is read, and its `.claude/skills` are copied into an emptied home, where Codex CLI finds them |
| [PiLaunch](ModelBench/Sessions/Wrappers/PiLaunch.cs) | How Pi is started inside: the Messages API, the context size, its file and shell tools only, no extensions, skills or context files |
| [PiSkillsLaunch](ModelBench/Sessions/Wrappers/Skills/PiSkillsLaunch.cs) | The same with skills: each session starts with a fresh home that holds the copy's `.claude/skills`, and the copy's `AGENTS.md` is read. Project files of Pi's own in the copy are not read, and there is no subagent tool |
| [HomeSkills](ModelBench/Sessions/Wrappers/Skills/HomeSkills.cs) | Copies the copy's `.claude/skills` into a session's home, without following links, for Codex CLI, Pi and Qwen Code |
| [QwenLaunch](ModelBench/Sessions/Wrappers/QwenLaunch.cs) | How Qwen Code is started inside: the Responses API, the context size, no memory, no tools for subagents, the web, skills, schedules, worktrees or other sessions |
| [QwenSkillsLaunch](ModelBench/Sessions/Wrappers/Skills/QwenSkillsLaunch.cs) | The same with skills: the copy's `AGENTS.md` is read, its `.claude/skills` are copied to `.agents/skills` in the home folder, which is emptied first, and the skill tool is on, without the skills that come with Qwen Code. MCP servers are off, also one the copy names. Web and subagent tools stay off |
| [GooseLaunch](ModelBench/Sessions/Wrappers/GooseLaunch.cs) | How Goose is started inside: the Responses API, the context size, only its developer tools. Two skills that come with Goose stay in its instructions |
| [ContextSize](ModelBench/Local/ContextSize.cs) | The smallest context size of a local model, checked before a call's first session |
| [OllamaServer](ModelBench/Local/OllamaServer.cs) | Loads the model and reads its exact ID, its context size and Ollama's version from Ollama at `127.0.0.1:11434` |
| [ModelProxy](ModelBench/Local/ModelProxy.cs) | Stands between a session and Ollama, at `127.0.0.1:11500`, counts requests and tokens, and notes a line per request. It serves the Messages and Responses APIs, not the chat API |
| [LocalOutcome](ModelBench/Local/LocalOutcome.cs) | Says from what the proxy saw how a run ends: the server's failures stop the runner, an error of the model fails the run. Which error texts are the server's is in [ServerTrouble](ModelBench/Local/ServerTrouble.cs); look at them again when Ollama changes. The screen and the finals [try the run again](#the-screen), then skip it and go on |

Ollama reads field names whatever their case, and runs some tools itself, such as a web search on `ollama.com`. So the proxy passes on only the fields it knows, written exactly, and only the tools the wrapper runs. It changes none of the sampling fields `temperature`, `top_p` and `top_k`. An answer larger than 64 MiB is broken off and counts as an error. A request larger than 8 MiB is not passed on and counts as the context limit. The proxy holds at most 128 connections, works on 8 requests at once, and on one more above 1 MiB, while the others wait, and records at most 1000 reviews of a session. It also refuses a request with an `Origin` header, which only a web page sends.

Into every request the proxy writes the setup's model and its thinking: `nothink` and `think` switch it off and on. On the Responses API it also sets `truncation` to `disabled`, so that Ollama refuses a prompt that is too long instead of cutting it. Without skills Claude Code keeps the turn cap itself; with skills, and for every other wrapper, the proxy does. A prompt and an answer that together reach the context size count as the context limit. When the proxy sees the turn cap or the context limit reached, the runner stops the session at once.

### Models in testing

| Model | Maximum context | Measured context, 100% on the test PC's graphics card |
|---|---|---|
| `gpt-oss:20b` | 128K | 131072 (its maximum) |
| `gemma4:12b` | 256K | 262144 |
| `qwen3.5:9b` | 256K | 262144 |
| `mimo-v2.6:9b` | 256K | 262144 |
| `ornith-1.5:9b` | 256K | 262144 |
| `bonsai-2:27b` | 256K | 131072 (at 262144 20% ran on the CPU) |
| `ministral-3:14b` | 256K | 65536 (at 131072 21% ran on the CPU) |

The maximum contexts are those of the ollama.com library pages on 31 Dec 2026. The measured contexts were taken on 1 Jan 2027 on the test PC (an AMD card) with `ollama ps` showing 100% GPU. After pulling each local model, make a copy with its size built in: a Modelfile with `FROM <model>` and `PARAMETER num_ctx <size>`, made with `ollama create <model>-<size in K>k -f Modelfile` (for example `ministral-3:14b-64k`), and the runs use that name as their model in `--models` (see the Context bullet under [GPU and KV cache settings](#gpu-and-kv-cache-settings)). The size is the largest one that stays fully on the card, because the part of a model on the CPU is much slower. All local benchmark runs use the K/V cache `q8_0`: set the user variable `OLLAMA_KV_CACHE_TYPE=q8_0`, then restart Ollama. It needs flash attention (on by default there) and halves the cache's memory against the default `f16`, per Ollama's FAQ, usually with no noticeable loss of quality.

### The mock server

To try a session without Ollama, a mock server answers as Ollama does, from a script:

    dotnet run tools/model-bench/mock-server/MockServer.cs -- --port 11434 --script script.json

The script is a JSON list, answered in order. Each entry is `{"text": "..."}`, `{"tool": {"name": "Read", "input": {...}}}` or `{"error": {"status": 500, "message": "..."}}`, and may name the `inputTokens` it reports. After the list it keeps answering with one fixed text. Its code is that of the tests, in [Mocks](ModelBench.Tests/Mocks): after a change there, the tests name the new `MocksHash` line for [MockServer.cs](mock-server/MockServer.cs), which makes `dotnet run` build it again.

### GPU and KV cache settings

Set these where Ollama runs.

- **Context:** for benchmark runs, set it per model with the model's copy that has the size built in (see [Models in testing](#models-in-testing)): the copy's `num_ctx` overrides the Ollama app's context slider and `OLLAMA_CONTEXT_LENGTH`, which apply only to ordinary Ollama use. Check it with `ollama ps` while the model is loaded, in the CONTEXT and PROCESSOR columns. For each model, use the largest context that stays at 100% GPU, starting at the model's highest and going down. A run needs at least 64k; a model that is not at 100% GPU even at 64k still runs at 64k, partly on the processor. Why: a small context cuts off the work, and the processor is much slower.
- **KV cache:** set `OLLAMA_KV_CACHE_TYPE` to `f16` (the default), `q8_0` or `q4_0`. It is one setting for all models, and it needs Flash Attention, which Ollama turns on where it is supported. All local benchmark runs use `q8_0` (see the note under the table in [Models in testing](#models-in-testing)), so the comparison stays fair.
- **Windows:** to set a variable, quit Ollama from the taskbar, edit the environment variables for your account, then start Ollama again.

## The rehearsal

Before a long run on the PC, one short run of each wrapper setup shows what is broken. From the repository root:

    dotnet run --project tools/model-bench/ModelBench -- --rehearse

It runs each wrapper without skills and in each skill mode built for it, one after the other, once on `3-1-tool-condition` with `gpt-oss:20b@nothink`. Name another local model after `--rehearse`; `gpt-oss=20b@nothink`, as results folders write it, is accepted too. `--list` only names the setups and starts no model, sandbox or `claude`. A run needs what every run of a local model needs: [the template](#builds-in-the-sandbox) prepared and Ollama running with the model pulled. The setups with skills also need a logged-in `claude`, which is asked for the names of the Claude models.

A setup passes if its run was stored, the model gave output, and neither the wrapper (`WrapperError`) nor the model server (`ModelError`) broke. Whether the model solved the ticket does not matter, and neither does a reached limit. A setup that fails does not stop the others. The summary at the end names each one, and the exit code is 1 if any failed.

A session has 5 turns and 3 minutes; with skills a whole run, all its sessions together, has 30 turns and 12 minutes. A build or test run has 10 minutes. `--max-turns`, `--session-minutes`, `--build-minutes` and `--ticket` change these for one call. The benchmark's own limits stay. Every call runs everything afresh and keeps its results in `bench-results/rehearsal/`, which the report and the stages do not read. A stored run of a failed setup has its transcripts and `requests.log` there. A stopped run keeps its files under `unfinished/` in its run folder there: the transcripts, `stopped.jsonl` (the last one) and `change.diff`.

## The screen

    dotnet run --project tools/model-bench/ModelBench -- --wrappers-skills claude,opencode,codex,pi,goose,qwen --models gpt-oss:20b,qwen3:8b

It compares the wrappers on local models [with skills](#with-skills), by handoff: each named wrapper runs each named model once on each of the screen tickets `2-1-opening-hours`, `3-1-tool-condition`, `3-3-loan-limit` and `4-1-reservation-queue`, without a reviewer and with thinking off. Commas separate the names of a list. A Claude model is refused, and no model is picked by default. It is also refused while skills are not built for one of the wrappers. **Skills are built for every wrapper today:** `claude`, `opencode`, `goose`, `codex`, `pi` and `qwen`.

It then shows a report and saves it as `screen.md` in the results folder. Per wrapper and model it gives the passed runs that [followed the workflow](#with-skills) and those that did not, the runs without a current result, the failures per reason, the turns (requests to the model server), the tokens and the reviews per run. The runs of [a fallback](#runs-without-skills) stand apart, under "Without skills", and count in no order. No session has subagents: the requests and tokens of the reviewers' sessions count to the run. Per wrapper it lists under "First requests" each different combination of API, tools and sampling fields that its runs' [first requests](#what-a-run-records) had. It says so if differing versions of Ollama were counted together. At the end, "What the tickets test" gives for each screen ticket the abilities it tests and how likely such a request is in real work. It names no winner.

A stop, one of the ends that [store nothing](#how-a-run-ends), does not end the screen, except for [a sandbox that is still there](#a-sandbox-that-is-still-there). The runner tries the same run again after 5 minutes, at most 3 times, each try with its checks as always, then skips it and goes on. A usage limit is waited out as always and counts as no try. A run thrown out for [a hole in the guard](#paths-outside-its-folder) is tried again in the same way. The report lists every run that stored nothing with its last reason at the end, and the exit code is then 1. Call it again for the missing runs: a stored run that is still current is not made again. Ladder calls and calls with named setups stop at once.

## The finals

    dotnet run --project tools/model-bench/ModelBench -- --finals claude,opencode,codex,pi,goose,qwen --models gpt-oss:20b,qwen3:8b

The runs of [the screen](#the-screen) are the first of the 3 runs of the finals. Name at least two wrappers. While a screen run of a named wrapper, model and ticket is missing or no longer current, no finalist is named, the call says which, and nothing runs.

- **Order:** the wrappers with the most counted runs first, over all named models and tickets. A run counts if it passed and followed the workflow. In a tie Claude Code loses, as the others are free and open source, and among those the fewest input and output tokens of counted runs win.
- **Finalists:** the first two of that order with a counted run, and a third if it has one and at most 1 fewer than the second.
- **Subagents:** a finalist other than Claude Code needs its subagents built, or the record that it has none ([TwoBest](ModelBench/Running/TwoBest.cs)). Until then the call names the finalists and makes no run. **Today subagents are built for `claude` only, and no wrapper is recorded as without.**
- **Runs:** per finalist, model and ticket, runs 2 and 3 by handoff, and runs 1 to 3 [by continuous worker](#with-skills) where the wrapper has subagents. A model is skipped if no finalist passed a screen run with it. A call again makes only the runs that are missing or outdated. A run that stores nothing is handled as in [the screen](#the-screen).

The report is saved as `finals.md`. It shows what each ticket tests (as in the screen), the screen order, what was skipped, the figures of each finalist and model by handoff and by continuous worker, apart from them those [without skills](#runs-without-skills) where such runs were made, and the mean blind score of the passed runs, once [`--judge`](#score-the-changes) has scored them.

- **Winner:** recorded in `winner-skills.txt`, by the order above over the finalists' handoff runs. A setup with a local model that names no wrapper uses it, and so does [the review test](#the-review-test). A winner is named only if every finalist has all its current handoff runs for every model and ticket, and a run counts. Otherwise the file stays as it was.
- **Handoff against continuous:** per model and context size, over the finalists with subagents, handoff is as good if its share of passed runs is at most 1 in 12 lower (2 of 24 runs) and its mean blind score at most 0.5 lower. While a passed run is not scored or a method has no run, nothing is concluded: run `--judge`, then `--finals` again.

## The review test

    dotnet run --project tools/model-bench/ModelBench -- --review-test haiku,sonnet

Each model of the list reviews each [review case](#test-the-tickets) of every ticket that has them, with skills, as many times as `--repeats` says, else 3: then 135 reviews of the 45 cases of the 15 tickets. With `--ticket`, given once for each ticket, it reviews only the cases of the named tickets; a named ticket that does not exist or has no such case is refused before any session. A review is a fresh session in a folder of its own. It sees neither the hidden tests nor what was planted. Nobody fixes anything, and no writer is asked. A Claude model may build and test.

A model that [fails nearly everything](#runs-without-skills) also reviews every case without skills, as many times as `--repeats` says: its 135 reviews with skills, repeats 1 to 3, find at most 17 of the 90 planted defects. With fewer than 3 repeats stored, nothing is decided. That is known only once [`--judge`](#match-the-findings) has judged their findings, and a call that made a new review runs none without skills. So run the review test, `--judge`, and the review test again. The call says which of the two a model waits for. A call with `--ticket` makes no review without skills and says neither; its reviews count in a later call without it.

- With skills ([ChainReview](ModelBench/Running/ChainReview.cs)) it gets the reviewer prompt of a [handoff](#with-skills), not review.md: kind `combined`, `Spec: specs/<ticket>/spec.md`, which holds the [finalized spec](#write-a-reference), `Range: HEAD~1..HEAD`, `Push output:` the file with the measured result of the check, that the spec is approved, and that there is no pull request and no CI. Its findings and verdict are read from the answer form of `review-pass`.
- With skills the folder is a [with-skills copy](#with-skills) with its own `origin`, and the session has the instructions and skills of the project, without a subagent tool. One commit on `main` adds the spec file, the next is the case's change, and `origin` has both. It gets them by a fetch, not a push, so no hook runs and nothing is built.
- Without skills the session is that of [a reviewer](#with-a-reviewer): it gets review.md, the ticket, the finalized spec, the measured result of the check and the change, which is not committed.
- A local model reviews, with and without skills, in the wrapper that `winner-skills.txt` names ([the finals](#the-finals) write it), and in Claude Code while there is none.
- One call checks identical files once: every repeat and model gets that result, and changed files are checked again. So a flaky check is not run again for the same files, and only the first of those reviews has the check in its stored wall time. A check stopped at its time limit is run again.
- A review that reaches a limit or ends with an unreadable reply is stored as it is and is not repeated. One that reached a limit has no reply and finds nothing. An unreadable one counts as failed, and what it holds is [still judged](#match-the-findings).
- At a usage limit the runner waits and repeats the review. A failed login, a lost sandbox and the other ends that [store nothing](#how-a-run-ends) stop the call.
- A stored review is not run again while the case's diffs, its finalized spec, the ticket, what [a run depends on](#run-it) and the rule texts it was judged by (`JudgedBy`) are unchanged. One stored without them is run again.
- With `--builds bwrap` a local model is refused. The reviews are kept apart from those of the other build places.
- With `--builds local` a local model is refused too.

## The spec review test

    dotnet run --project tools/model-bench/ModelBench -- --spec-review-test haiku,sonnet

Each model of the list reviews each spec case of every ticket that has them, with skills, as many times as `--repeats` says, else 3: then 135 reviews of the 45 spec cases of the 15 tickets. `--ticket` and `--repeats` work as in [the review test](#the-review-test). A ticket's spec cases are its approved spec (`clean`) and that spec with `spec-planted-1.diff` or `spec-planted-2.diff` applied (`planted-1`, `planted-2`), as [the self-test](#test-the-tickets) checks them. A ticket without `spec-planted` files is left out. While no ticket has them, the call says so and stops before the start check.

- A review is a fresh session in a copy with the ticket's start, the skills and its `origin`, and one commit on it with the ticket as `specs/<ticket>/ticket.md` and the case's spec as `specs/<ticket>/spec.md`.
- Its prompt is that of a [handoff](#with-skills) review of kind `spec`, followed by the line that names the ticket and `The spec leaves out Design, Slices and Plan on purpose.` Nobody fixes anything.
- Nothing of the case is built and no check runs for it. With builds in the sandbox or in bubblewrap, the ticket's start is built once before the first session, as for every run.
- The wrapper of a local model, the build places that refuse one, the options, the limits, a usage limit, a stop, a hole in the guard and when a stored review is run again are as in [the review test](#the-review-test).
- Its results lie in `bench-results/spec-reviews/` (`spec-reviews-local/`, `spec-reviews-bwrap/`), apart from those of the review test. [The report](#the-report) shows them in a part of their own.

## How a run ends

| End | What happens |
|---|---|
| The writer ends by itself, and the reviews are over | Graded, then stored as passed or as failed: `BuildTimeLimit`, `HiddenTestsFailed` or `CheckFailed`, the first that fits |
| The model reaches the turn cap, the time cap or its context limit | Stored as failed with that reason, not graded |
| A session prints more than 64 Mi characters | It is stopped. Stored as failed with `OutputLimit`, not graded |
| The free space on the drive of the temporary folder falls below 2 GiB while a session or a build runs | It is stopped. Nothing the model wrote in a session is read: its work is deleted, and if more than half of the lost space is then free again, the run is stored as failed with `DiskFull`, not graded. Else something other than the session filled the drive: nothing is stored and the runner stops, without trying again. A build is made again, as the next row says |
| A build, test or check fails with a sign of trouble of the computer, such as a killed program or refused memory ([MachineTrouble](ModelBench/Grading/MachineTrouble.cs)) | It is made once more, and that result counts. If it shows such a sign too, the ticket's unchanged start is checked: if the start passes, the work has failed, else nothing is stored and the runner stops. The screen and the finals [try the run again](#the-screen), then skip it and go on |
| A session leaves more than 128 MiB, or more than 20,000 files and folders, where the runner reads: in the copy without `bin` and `obj`, and in the git folders | Stored as failed with `SizeLimit`, not graded, and nothing of that work is read or copied. A session that failed in a way that stores nothing still stores nothing |
| Less than 4 GiB are free there before a session of the writer or a reviewer, or less than 2 GiB before its work is taken over or before a grading build | Nothing is stored for the run and the runner stops with the reason, without trying again. Free up space and start again |
| A local model causes an error of the server, such as a malformed tool call, or its wrapper fails after the server answered | Stored as failed with `ModelError` or `WrapperError`, not graded |
| A call with a path outside its folder [got through](#paths-outside-its-folder) | Nothing is stored and the runner stops. The screen and the finals [try the run again](#the-screen), then skip it and go on |
| Usage limit | No result is stored. The runner says when it resumes, waits for the reset (15 minutes if its time is unknown) and starts the run again |
| Failed login or connection, no answer from the model in time, no whole result, any other error, a build that cannot start, a sandbox that is lost or fails its check, Ollama gone, crashed, too busy or unable to load the model at the last request, port 11500 taken, an opening found in bubblewrap, a tool call the guard did not see | Nothing is stored and the runner stops with the reason. The screen and the finals [try the run again](#the-screen), then skip it and go on |
| A sandbox that cannot be removed, also at the second try | Nothing is stored and every call stops, the screen and the finals too, without another try. [What to do then](#a-sandbox-that-is-still-there) |

The exit code is 0 when every run has a stored result, 1 after a stop or a halted ladder and 2 for a wrong call.

In what the runner prints and in `report.md`, `screen.md` and `finals.md`, control characters other than newline and tab are replaced by `?`, since a model writes part of that text. A build with more than 64 Mi characters of output counts as failed.

After every session and build, the runner stops what it left running in the background, also after the parent has ended. If a program is still running 5 seconds later, nothing is stored and the runner stops. The screen and the finals [try the run again](#the-screen). Builds start no shared build server, except those in [the sandbox](#builds-in-the-sandbox): there the projects of one build share a compiler, which is gone with the sandbox.

A few programs are not found. On Linux: one whose parent has ended and whose environment is empty, overwritten or unreadable, one that keeps replacing itself, or one that belongs to another user. On Windows: one started in the first instant of a run, or through a Windows service.

## What its shell may run

A hook (the guard) sees each tool call before it runs. It refuses all shell commands but these, except [in bubblewrap](#builds-in-bubblewrap), where it refuses none:

- `dotnet build`, `dotnet test` and `dotnet restore`, with a project inside the copy, `-c`, `-v`, `--no-restore`, `--no-build`, `--nologo`, `--solution`, `--filter-class` or `--filter-method`. No path holds `..`
- `sh .githooks/check` or `bash .githooks/check`, while that file is the same as at the start
- `cd` to the copy itself, alone or before one of these with `&&`

[With skills](#with-skills) it may also run these, several joined with `&&`:

- `cd` to any folder in the work folder, and the commands above there, such as in a clone in `../tmp`. `dotnet build`, `dotnet test` and `dotnet restore` also take the absolute path of a project in the copy or `../tmp`, without `cd`
- `ls`, `cat`, `grep`, `head`, `tail`, `wc` and `sha256sum` (without options), also after a pipe. `wc --files0-from` and `grep --exclude-from` are refused: the path check cannot see every file they open
- `mkdir`, `cp`, `mv` and `rm`, in the copy and `../tmp`
- `git` `status`, `diff`, `log`, `show`, `add`, `commit`, `switch`, `branch`, `merge`, `rev-parse`, `remote`, `fetch`, `push`, `clone` and `worktree`, each with listed options only. Pushes and fetches go to `origin`, clones come from `../origin.git` or the copy. `git config`, `git -c` and `git -C` are refused, and so is a push after `.githooks/check` was changed
- `dotnet run tools/wait-job/WaitJob.cs --` before one of these commands, while the root's `tools/` is the same as at the start

`tools/pr-status` is refused, since it calls GitHub with your login. So is every command with a variable, `$(...)`, `;` or a line break.

`Write`, `Edit` and the file commands change files only in the copy and `../tmp`, and nothing in `.git`, `.claude`, `.githooks` or the root's `tools/`, with and without skills. So a subagent started with a worktree of Claude Code's own, which lies in `.claude/worktrees`, cannot write there; `git worktree add ../tmp/<name>` works.

A Claude session that works on what a local model wrote only reads: `git` `status`, `diff`, `log` and `show` and the reading commands above, in the copy. Its file tools write only in `../tmp`.

After a command, `2>&1`, output to `/dev/null` and pipes to `head` or `tail` with a number are allowed. Commands in the background are off. A refusal tells the model what is on the list, and names an unquoted `*` when it is the first thing it cannot read. If the guard fails, the call is refused.

The settings of the hook and its log lie in `modelbench/guard-…` of the temporary folder, not in the work folder, and are removed after the run.

## Paths outside its folder

A call with a path outside the model's [work folder](#the-folder-a-model-works-in) is either stopped or gets through.

- **Stopped:** the guard or Claude Code refused it, or it has no result. The grades decide the run. `Flags` in the result names each tool and path, and the report lists them for each run.
- **Got through:** it has a result and was not refused, so this is a hole in the guard. It says nothing about the model, so the run is stored neither as passed nor as failed, no further session of it starts, and the runner prints the call and stops, or in a stage goes on as in [How a run ends](#how-a-run-ends). The calls and transcripts are kept in `guard-holes/<folder of the run>/<number>/` of the results folder, for a reference in that of `references/`. The report lists them under "Holes in the guard, to fix" until you delete that folder. The same command makes the run again.

What counts as a path outside:

- Checked are the paths of `Read`, `Edit`, `Write`, `Glob` and `Grep` and those in shell commands. [In bubblewrap](#builds-in-bubblewrap), those in shell commands are not checked. `~`, `$HOME`, Windows paths and links are followed. A path is refused if it leads outside with these expanded or taken literally, or if the guard cannot tell where its links lead.
- The guard itself allows the file tools in the run's temporary folder, `../tmp`. It lies outside the copy, where Claude Code would otherwise ask first and, as nobody can answer, deny the call.
- Allowed outside are the null device and the files in which Claude Code saves long output of the same session.
- Reading the .NET install folders is allowed too: below the root of the .NET that runs the guard, `/usr/share/dotnet`, `/usr/lib/dotnet` and `~/.dotnet`. A root inside your home folder counts only with `host`, `library-packs`, `metadata`, `packs`, `sdk`, `sdk-manifests`, `shared` and `templates`. Reading is `Read`, `Glob`, `Grep` and the paths given to `ls`, `cat`, `grep`, `head`, `tail`, `wc` and `sha256sum`. Writing there, also with a redirect, counts as outside.
- In a command, search patterns, text for `echo` and here-documents do not count as paths. The arguments of `grep` are read as GNU grep reads them, also shortened options, `--` and a pattern given after the files. A path inside other quoted text, such as a script for `python3 -c`, is not found. The guard refuses such a command anyway.

## How work is graded

Both grades always run, each in a new folder that is thrown away. Only the exit code and the output are read.

| Grade | Built from |
|---|---|
| Hidden tests | The ticket's start without its test classes, the model's `src/` and the hidden tests. Warnings do not fail it |
| Check | All files of the model, then the project's `.githooks/check` |

- Rule files are always those of the start: the build rules, `CLAUDE.md`, `AGENTS.md`, `.claude/`, `.githooks/` and the root's `tools/`. An added `Directory.Build.*`, `.editorconfig` or `.globalconfig` is left out in any folder.
- An added line that weakens warnings or analyzers, such as `NoWarn` or `#pragma warning disable`, fails the check. So does a new file with a name analyzers skip, such as `*.g.cs`. A Markdown file is searched only if the build could read it: it holds a `Project` element, or any file of the work compiles files by name. Code written to hide a weakening can still get past this search.
- `HasTouchedRules` in the result says whether the model did any of this.
- Links in the work are left out.
- A build gets only the variables of your computer that it needs, such as `PATH`, and none of them in the sandbox or in bubblewrap.

## Builds in the sandbox

With `--builds sandbox`, the usual place, each build and test that grades a run, and the check before a review, runs in a new [Docker Sandbox](https://docs.docker.com/sandboxes/get-started/) (`sbx`), made from a template that holds the .NET SDK and the packages. The session of a Claude model and what it builds itself run on your computer, that of [a local model](#local-models) in a sandbox of its own. If `sbx rm` fails after a run that ran, it is tried once more; if it still fails, the run is kept and the grade log of its build says so in a `== Warning:` line (the check before a review and a local session's run do not record it). The same goes for a boot-id read after the command that fails twice. A changed boot id still loses the run.

Set it up once:

1. [Install `sbx`](https://docs.docker.com/sandboxes-cli/install/): `winget install -h Docker.sbx` on Windows, `brew trust docker/tap` and `brew install docker/tap/sbx` on macOS. For Linux, and what your computer needs, see that page.
2. Sign in to Docker with `sbx login`, then start the daemon: `sbx daemon start --detach`.
3. Keep sandboxes away from your browser and your SSH agent. Both settings are on by default:

        sbx settings set browser.enabled false
        sbx settings set ssh.agentForwardingEnabled false
        sbx daemon restart

   They count for every sandbox on your computer and stay after the benchmark; set them to `true` to undo it. The runner and the script of step 5 read both with `sbx settings get` before they make a sandbox, and stop with these commands unless both are `false`. They cannot see whether the daemon was restarted.
4. Deny all network traffic, and allow one port of your computer:

        sbx policy init deny-all
        sbx policy allow network localhost:11500

   The preset and the rule are global and stay after the benchmark: every sandbox on your computer, not only the benchmark's, may reach port 11500 until you remove the rule, with `sbx policy rm network --resource localhost:11500`. Add it again before the next run. `init` works only while no preset is set. If one is, look at the rules with `sbx policy ls --wide`: the runner stops unless the only rule that allows anything is `localhost:11500`, and also if a part of the allow rules is unknown to it, which it then names. The screen and the finals [try the run again](#the-screen), then skip it and go on.
5. Prepare the template from the repository root. It takes the files of the last commit, and some minutes:

        dotnet run tools/model-bench/template/prepare.cs -- <image@sha256:...> <SHA-512 of the .NET SDK>

   The image is `docker.io/sbx/shell` with a digest from [its tags](https://hub.docker.com/r/sbx/shell/tags). The SHA-512 is the one of the SDK that `global.json` names, for Linux x64, binaries, shown on the [.NET download page](https://dotnet.microsoft.com/download/dotnet). The script writes `bench-results/template.json` of the repository. The runner reads it there, also with `--results`.

- Prepare the template again when the SDK or a package changes: a sandbox has no network to fetch one from. One with another image, SDK or packages outdates the sandbox results.
- Before the first session of a ticket, the runner builds the unchanged start in the sandbox. If that fails, it stops and stores nothing; in a stage it goes on as in [How a run ends](#how-a-run-ends).
- A sandbox shares one folder with your computer: the copy, or the work folder for a session. The runner removes the instruction files that the folders above it hold, such as the `AGENTS.md` that `sbx` writes there, and checks the network rules before it runs the command.
- Each sandbox of a run gets half of your computer's processors, rounded down but at least 1, and a quarter of its memory, at least 4 and at most 8 GiB.
- The hidden tests and the check of a run go at the same time, each in a sandbox of its own, so two sandboxes run at once. The build limit counts for each. In the other build places they go at the same time too.

### A sandbox that is still there

Where a sandbox cannot be removed, what runs in it can still change its folder. So the runner neither reads, grades nor deletes that folder, and the call names both. Remove the sandbox first, with `sbx rm <name> --force`, then the folder. Until the folder is gone, a call that repeats the run tries to remove the sandbox again, and stops with the same message if it cannot.

The empty file `<folder>.<sandbox>.sandbox-left` beside the folder is the record of a sandbox. The runner writes it before it makes the sandbox and deletes it once the sandbox is gone, so it also stays when the runner is stopped (Ctrl+C) or killed. The next call that repeats the run then removes the sandbox first and goes on. Start `sbx` again before that call if the computer was restarted. A file whose folder you removed by hand can go too.

The sandbox of a build or test is not found again after a stopped call, because no later call empties its folder (`grade-...`). Its name starts with `modelbench-`, as the record beside that folder says.

## Grade local results again

    dotnet run --project tools/model-bench/ModelBench -- --regrade

This grades the results built with `--builds local` again, in the sandbox, from their stored `change.diff`. No session runs; `claude` is only asked for the full name of each model. Give the same `--max-turns`, `--session-minutes` and `--build-minutes` as for the first runs, or those count as outdated.

- Only current results are graded: those whose key still matches. One whose sandbox result is current already is skipped.
- The new result is a sandbox result, with `RegradedFrom` naming the first one. The first is kept. It takes the flags, turns, tokens and versions from the first.
- A run that reached a turn, time, context, output or disk limit is not graded in any place: its result is carried over with that reason.
- A stored change that does not apply, or a lost sandbox, stops the call.
- A later sandbox run of the same setup counts a regraded result as done.

## Builds in bubblewrap

With `--builds bwrap`, on Linux, each build and test that grades a run, and each shell command of the model, runs in a new [bubblewrap](https://github.com/containers/bubblewrap) sandbox. It is meant for a computer in the cloud. To set it up, on Debian or Ubuntu:

    apt-get update && apt-get install -y bubblewrap
    dotnet restore tools/model-bench/project/Toolshed.slnx

The second line fills the NuGet folder (`NUGET_PACKAGES`, or `~/.nuget/packages`): inside there is no network to fetch a package from. So a change that needs another package fails its build.

| Inside | |
|---|---|
| Can be written | The copy without its `.git` ([more with skills](#with-skills-in-bubblewrap)), and a home and `/tmp` in memory, both empty at first and gone after the command |
| Can be read | `/usr`, the links in `/etc/alternatives`, the NuGet folder, the copy's `.git` and two git settings files of the runner |
| Is not there | The repository, your home, the results, the rest of `/etc`, other programs, any network, your variables, the keys in the kernel's keyring |
| Rights | An ordinary user without any capability, who cannot make a sandbox of its own. All it started ends with the command |

- Before a session and before each build, the runner looks from inside whether this holds. Before the first session of a ticket it also builds the unchanged start. If one fails, it stops with the reason and stores nothing; in a stage it goes on as in [How a run ends](#how-a-run-ends).
- The temporary folder (`TMPDIR`) must not lie inside your home, the repository or the results.
- The kernel refuses the calls for its keyring, for `io_uring` and for sockets other than Unix, IP and netlink ones, since no sandbox folder or network setting closes them. The runner knows the numbers of these calls for x64 and Arm64, and stops on another processor.
- `dotnet` and `git` must be in `/usr/bin`. A .NET SDK elsewhere is not found.
- A setup with a local model is refused, and so is a local model in [the review test](#the-review-test).
- The model's shell may run any command. [The guard](#what-its-shell-may-run) checks neither what it says nor its paths, but hands it back to Claude Code so that it runs inside. The log and the transcript keep the command the model gave.
- Each command starts in the copy, and what it leaves in its home and in `/tmp` is gone when it ends. The prompt begins with a note that says what is kept.
- `Read`, `Edit`, `Write`, `Glob` and `Grep` run outside, so [their paths](#paths-outside-its-folder) are checked as always. A `Read` of a file in `/tmp` is refused: the grades still decide the run, and the report names the call.
- Without skills the copy's `.git` cannot be written, so `git add`, `commit`, `stash` and `restore` fail.
- Programs that the system links through `/etc/alternatives`, on Debian and Ubuntu `awk` and `which` for two, run inside if they lie in `/usr`.

### With skills in bubblewrap

A session with skills commits, pushes and keeps notes, so its shell can also write a `.git`, `origin` and the temporary folder `../tmp`, which `TMPDIR` names there. Nothing it leaves in them starts a program outside:

- `.claude`, `.githooks`, the root's `tools/`, the hooks of both repositories and the settings of `origin` cannot be written.
- The `.git` inside is the session's own, `session.git` beside the copy, mounted where the copy's `.git` is. So `git config` and `git push --set-upstream` work, and the settings they write stay there: nothing outside reads them. After each session the copy's `.git` takes that one's history, without settings and hooks.
- Git that Claude Code starts by itself, such as `git status`, runs in the same sandbox. So Claude Code cannot make a worktree for a subagent below `.claude`; `git worktree add ../tmp/<name>` works.
- Commands inside a skill, which Claude Code would run outside, are switched off. No skill of this project has one.
- Claude Code keeps its own temporary files in a folder that no sandbox sees.
- No symbolic link can be made, since one could lead a file tool outside while the guard has just checked the path.
- The runner runs no git in these folders. A reviewer gets their plain files, without settings and hooks.

The check before a session also covers these folders, the protected paths, that the `.git` inside is the session's own, and the links.

**What bubblewrap does not close:**

- The kernel is your computer's own, so a hole in it is a way out.
- CPU and memory are not limited, and disk only by [the floor of free space](#how-a-run-ends). Only that floor and the limits on time and output end a command.
- Claude Code itself runs outside, and so do its file tools `Read`, `Edit`, `Write`, `Glob` and `Grep`. Only the guard holds them.
- The guard hands the command back wrapped, and Claude Code has to run that one. Tried with 2.1.358: a version that ignored it would run the model's command outside. The same holds for the switch for commands in skills, for the git it finds first on its `PATH`, and for what else it takes from a folder the model writes: 2.1.358 refuses hooks and tool rights that such a skill asks for.

## In a cloud session

- Start a long call in the background, with the limit of 2 hours that background commands have there.
- Give `--builds bwrap` or `--builds local`: a cloud session has no `sbx`.
- An error of the API stops the call, or in a stage it goes on as in [How a run ends](#how-a-run-ends). At a usage limit it [waits for the reset](#how-a-run-ends), which may take longer than the 2 hours. After either, give the same command again: it skips the runs that are stored.
- Make all runs and the report in one container. The results lie on its disk and are gone with it.
- Before the session ends, call `--judge`, then `--report`, then `--pack`, and send `results.zip` from the results folder to the user as a file in the chat. It is the only copy that outlives the container. Never commit it: the repository is public.
- `--pack` starts no session and builds nothing. It writes `results.zip` over an earlier one: `result.json` of every stored writing run, spec test run, review and spec review, with its `change.diff` or `spec.md` beside it, all of `scores/`, and `report.md`, `screen.md` and `finals.md` if there. Their paths are those of the results folder. It holds no transcript and no other log.
- The runner does not watch how much of the 5-hour limit is used. Between calls, read the last `rate_limit_event` line of the newest transcript: it names the limit, its status and when it resets.

## The campaign

The one-ticket trial, the screen, the finals, the review test and the full run are one campaign. Run it from a git worktree at a tagged commit, not from a checkout that moves: `git worktree add <folder> <tag>`, then make the calls in that folder. Results are kept in that folder's `bench-results/`, unless `--results` names another one.

## The full run in two parts

- Part C runs the setups whose models are all Claude, in a cloud session with `--builds bwrap`. Part P runs the setups with a local model, as writer or reviewer, on the PC (the sandbox, as usual).
- Both parts run from the same tagged commit, with the same Claude Code version and launch hash ([criterion 43](../../specs/model-bench/work/rules.md)). Each part judges and reports in its own session or computer; a cloud batch is graded in the session that ran it.
- The runner has no step that joins the two results folders, so the rows stay apart by build place (`runs-bwrap`, `runs`) and key. Each part's `report.md` text is handed to the comparison as text. Part C also hands out its `results.zip` ([In a cloud session](#in-a-cloud-session)).

## What is stored

In `bench-results/runs/<ticket>/<setup>/<repeat>/`, or `runs-local/` or `runs-bwrap/` instead of `runs/` for builds on this computer or in bubblewrap:

| File | Holds |
|---|---|
| `result.json` | Whether it passed, both grades, reason, flags, the number of reviews and the last verdict, with skills the writer's last `Reply`, the reviews inside the work (`ReviewKinds`) and whether it [followed the workflow](#with-skills) (`WorkflowFollowed`), turns, tokens per role and model, the version of Claude Code, and [what a run records](#what-a-run-records) |
| `change.diff` | What the model changed |
| `check.log` | What both grades printed, and each weakened rule. Empty if the run was not graded |
| `transcript-1.jsonl` | The standard output of the writer's session. With a reviewer, `transcript-2.jsonl` is the first review, `transcript-3.jsonl` the first fix, and so on |
| `requests.log` | Only for a local model: [a line per request](#what-a-run-records) |
| `unfinished/` | What a run without a result keeps: `change.diff` as it stood before each grade or when the session ended, the transcripts and `requests.log`, `stopped.jsonl` (the last transcript) when a session ended broken, at a usage limit or with a hole in the guard, and `keep-error.txt` if the change could not be read. A run without a result is not counted. A stored result removes the folder, and so does the next attempt of the same run |

`scores/<ticket>/<hash of the change>.json` holds the first [score](#score-the-changes) of a change, and `<hash>.2.json`, `<hash>.3.json` and on beside it the further ones. `scores/findings/<hash>.json` holds [whether a finding names a planted defect](#match-the-findings) and `scores/clean-findings/<hash>.json` [whether a finding on the clean case is valid](#check-the-findings-on-the-clean-case).

A run of [the spec test](#the-spec-test) lies in `spec-runs/<ticket>/<setup>/<repeat>/`, or in `spec-runs-local/` or `spec-runs-bwrap/`, by the build place: `spec.md` is the spec it wrote, beside `result.json` and the transcript. `--regrade` leaves them alone.

A review lies in `reviews/<ticket>/<case>/<setup>/<repeat>/`, or in `reviews-local/` or `reviews-bwrap/`: `result.json` holds the verdict, the reply with the findings, the reason of a failure, tokens, requests, versions and [what a run records](#what-a-run-records), and `transcript-1.jsonl` stands beside it, for a local model with `requests.log`. The setup is the model, its level, `+skills` and the wrapper, unless that is Claude Code. A [spec review](#the-spec-review-test) is kept in the same way in `spec-reviews/`, `spec-reviews-local/` or `spec-reviews-bwrap/`. `--regrade` leaves reviews alone.

`<repeat>.work-folders`, beside the folder of a run, lists the work and guard folders of its last attempts, the reviewer's too. The next attempt empties those that a killed runner left behind, after it has removed their sandboxes ("A sandbox that is still there").

For a local role the tokens are those Ollama reported, at no cost. Its turns are the requests the proxy passed on, which `ServerRequests` in `result.json` counts too. Its version is that of the template.

Tokens of a session that was cut off are counted from the messages it sent. They are too low then, and `IsCostComplete` is `false`.

[writer.md](writer.md) is the prompt the writer gets. The ticket and the approved spec follow it. With skills it is [writer-skills.md](writer-skills.md), filled from the ticket.

### What a run records

A run and a review store the wall time of the whole (`WallTime`) and of each session with its role (`SessionTimes`). For each role in Claude Code they store the [lists its first session started with](#how-claude-code-starts) (`LaunchSurfaces`), as a score and a judged finding do for their judge (`LaunchSurface`). For a local model they also store:

- `OllamaVersions`: what Ollama gave at `/api/version`.
- `FirstRequest`: the API, the tool names and `temperature`, `top_p` and `top_k` (empty if not sent) of the first request the proxy passed on.
- `requests.log`: a line per request the proxy got, refused ones too, with these fields split by tabs: path, prompt tokens, output tokens, milliseconds, status. Tokens are `-` where Ollama gave no answer, and the status is 499 if the session left before one. A request still open when the session ends is cut off and logged the same way. A path is cut after 200 characters, and after 10,000 requests of a session a last line only counts the rest.

A run and a review also store, for each session of a local model, its largest prompt, context size, the model's share on the graphics card and whether a prompt was refused as too long (`LocalLoads`).

`Origin` says when and on what a run or a review was made. A later run of the same setup can then be compared with it. Results stored by an earlier version have none, and `--regrade` keeps the first one.

- `StartedAt`: when the runner began the run, before it made the copy, in UTC.
- `Machine`: the operating system with its version (`Os`), the processor, the RAM in bytes and, per graphics card, its name, VRAM in bytes and driver version. It is the computer the runner runs on, so for a cloud run the container. What cannot be read is `unknown`, and no run stops for it. Without a card the list holds one of `unknown`.
- `OllamaSettings`: only for a local model, Ollama's `OLLAMA_` variables as `NAME=value`, `OLLAMA_KV_CACHE_TYPE` among them. On Windows they are the system's and the user's variables, the user's winning. On Linux they are those of the running `ollama serve` process, or else of the `ollama` service. A variable whose name holds `KEY`, `TOKEN`, `SECRET`, `PASSWORD` or `AUTH` is stored as `set`, and a user and password in an address as `***`. An empty list means none are set, `unknown` that they could not be read, such as those of a service that takes them from an environment file.
- `LocalModels`: only for a local model, per model its name, the digest and the quantization that `/api/tags` gives. Its context size is in `LocalLoads`.

## Keeping results for later

Results are worth keeping: a later campaign with new models can be set beside them.

### Judge earlier and new runs together

A new judge model scores differently, and the scores of two judge models are never mixed. So put the earlier and the new runs into one results folder, a cloud session's `results.zip` unpacked there, and call `--judge`. It scores their passing changes and the references, as far as the tickets are unchanged.

So that the new runs do not replace the old ones, and the old scores stay:

- Keep the earlier `results.zip` or results folder: the new scores are written over the old files.
- Unpack without writing over a file that is already there.
- Name a new Claude model by its full id (`claude-...`), which has a folder of its own. A run under a short name such as `sonnet` deletes that name's stored run of an earlier model.
- A local model pulled again under the same name replaces its stored runs too.

### Before publishing

The runner stores what the sessions and builds printed, as it is. These files can hold a user name or a user path, such as `C:\Users\<name>\...` or `/home/<name>/...`. Publish none of them before the publishing step (SFGR-695) has removed these.

| Where | What can hold it |
|---|---|
| `result.json` of a run or a review | The refused calls (`Flags`), the reply (`Reply`) and, of a review, its findings, and paths in `OllamaSettings`, such as `OLLAMA_MODELS` |
| `change.diff`, `spec.md` | Whatever the model wrote into them |
| `check.log` | What the build and the tests printed |
| `transcript-<n>.jsonl`, and `stopped.jsonl` of a stopped review | The folders of the session, its calls and what they printed |
| `unfinished/` | The same transcripts and change, and the error in `keep-error.txt` |
| `guard-holes/` | The transcripts, and the calls in `hole.json` |
| `<repeat>.work-folders` | Paths of work folders |
| `scores/findings/`, `scores/clean-findings/` | The findings of the reviews |
| `report.md` | The refused calls and the calls that got through the guard |
| `launch-system.txt`, `launch-tools.json` (from `--check-launch`) | The texts Claude Code sends first, which can name folders of the computer |
| `results.zip` | All of the above that it packs |

The same files lie below `references/`, `spec-references/` and `rehearsal/`, which `--pack` leaves out. The publishing step must look there too.

## Score the changes

    dotnet run --project tools/model-bench/ModelBench -- --judge

A judge scores each passing change from 1 to 5 against a solution it would accept unchanged, by the rubric of [judge.md](judge.md), and gives one sentence of reason with each score. The judge is `fable@high` with no tools. Its sessions count against your limits.

It sees judge.md, the ticket, after it the ticket's approved spec (`spec.md`), and at most 4 changes under the letters A to D: the ticket's reference and up to 3 others, in a random order. It is not told which one is the reference, and it sees no setup. Of each change it sees only what concerns `src/` and `tests/`, so the specs a run with skills wrote cannot give it away: the diff, then every file the change touches there, whole, as it is after it (a deleted file and a link are only in the diff).

- Scored are the passing runs of the ticket as it is now, from every build place. A ticket without a `reference.diff` or a `spec.md` is left out and named.
- Each change is scored in 3 groups, shuffled anew each time, and its score is the mean of the 3.
- Equal changes share their scores. A score is kept, with its reason, in `scores/<ticket>/` of the results folder with the hashes of the change, the ticket, the approved spec, the reference, judge.md and the fixed words of the judge's prompt around them, and the judge's model, effort and session. It is made again only if one of these, the session aside, changes.
- The reference is in every group. It keeps every score it gets and takes their mean, with at least 3, so the report can show how far the judge's scores of one text lie apart.
- A change with fewer than 3 scores, such as one scored once by an earlier version or before a stop, is not complete: the report and the finals count it as not scored, and the next `--judge` gives it the missing ones. Only scores of one judge model make up a mean.
- A group holds no more than 250,000 bytes of changes beside the reference. A larger change gets groups of its own.
- An answer may have markdown, a list marker, `4/5` or `A.` for `A:`. One that does not score every letter exactly once stores nothing for that group. The command goes on and ends with a failure. The same goes for a prompt that is too long for the judge, which is not sent at all above 4 MiB, and for a change that does not apply to its start. The command names the ticket and the reason, and such a change stays without a score.
- A failed session stores nothing for its group. The command names the ticket and asks the judge one short question: if the judge answers, it goes on and ends with a failure, else it stops.
- A usage limit or a full drive stops the command, which does not wait. Give it again later: a stored score is not paid for again.

After a new Fable model, a new judge effort or new fixed words in the judge's prompt, run `--judge` again before `--report`: the report shows a change's score only if the same model scored its reference, and both were scored with the current effort and words.

## Score the specs

After the changes, `--judge` scores the specs of the spec test from 1 to 5, by the rubric of [judge-spec.md](judge-spec.md), and gives one sentence of reason with each score, which is stored with it. The judge is `fable@high` with no tools, as for the changes.

It sees judge-spec.md, the ticket and at most 4 specs under the letters A to D: the ticket's approved spec and up to 3 others, in a random order. It is not told which one is the approved spec, or that one is, and it sees no setup. Each spec, the approved one too, is shown without its design, slices and plan parts, as those could show the setup: a `##` heading whose first word is Design, Slices or Plan, in any case (`## Plan (short)` too), and what follows it up to the next `#` or `##` heading outside a code block. Everything else is as written. The rubric has the judge ignore any other part that only says how it is built, whatever its heading.

- Scored are the specs of the spec runs that did not fail, on the ticket, its `start.diff` and project as they are now, from every build place. A failed run is not judged, even if it left a spec.
- The specs of a ticket without a `spec.md` are left out and named.
- Each spec is scored in 3 groups, shuffled anew each time, and its score is the mean of the 3, as for the changes.
- Specs that are equal as shown share their scores, the approved spec's too. A score is kept in `scores/spec-test/<ticket>/` of the results folder with the hashes of the spec as shown, the ticket, the approved spec, judge-spec.md and the fixed words of the judge's prompt around them, and the judge's model, effort and session. It is made again only if one of these, the session aside, changes.
- The approved spec is in every group. It keeps every score it gets and takes their mean, with at least 3.
- The size of a group, a prompt that is too long, an unreadable answer, a usage limit and a failed session do what they do for the changes. A stop while the changes are scored starts no session for the specs.

## Match the findings

`--judge` scores the changes, then asks of the stored [reviews](#the-review-test) of the planted cases, and of the stored spec reviews of the planted specs, which of their findings name the planted defect. The judge is `fable@high` with no tools. It gets [judge-findings.md](judge-findings.md), the line that says what was planted, the diff that planted it, and the findings of one review, Critical, Important and Minor, numbered and without their severity. It answers `yes` or `no` for each, with one sentence of reason, which is stored with the match; one stored before without a reason is kept. A finding that only says a test is missing or weak, without naming the wrong behavior or error, is a `no`.

- A finding is read in these forms, Critical, Important and Minor alike ([ReviewFindings](ModelBench/Running/ReviewFindings.cs)): `Critical: text`, also in a list item; `[Critical] text`; a list item `src/A.cs:3 (Critical): text`; a table row with the severity in a cell of its own; and list items under a heading or label such as `### Critical`. Also, but not under `Set aside`, `Not checked` or `Branches and loops`: `text (Critical)` as a list item, `src/A.cs:3: Critical: text`, `Finding 1 (Critical): text`, a `Severity: Critical` line under a title, and any of these in a quote or after a symbol. It keeps its further lines. `Critical: none` is no finding, and neither is prose that only starts with a severity word.
- A review that is `Not clean` or unreadable and from which no finding is read is judged as one finding that holds the whole reply, so its format never counts as "found nothing".
- A line that looks like a finding and is in none of these forms is not dropped silently. [The report](#the-report) names it with its review, and after a clean bench review the writer gets it to fix like a Minor finding.
- A finding is judged once: again only if the finding, the line or the judge's model changes. So a match stored before the judge got the diff is kept; delete `scores/findings` in the results folder to have all matched again.
- A defect that only a Minor finding names is not found: the report shows it as found but rated too low. A line such as `Minor: none` is no finding.
- The findings on the clean case are [checked for validity](#check-the-findings-on-the-clean-case) instead.
- An answer may have markdown, a list marker, another case or `1.` for `1:`. One that does not answer every number exactly once, each with its reason, stores nothing for that review, and neither does a prompt that is too long for the judge. The command goes on and ends with a failure.
- A failed session, a usage limit and a full drive do what they do for [the changes](#score-the-changes), with a review in place of a group.

## Check the findings on the clean case

No defect was planted in the clean case or the clean spec, so `--judge` then asks of the findings on them which they are:

- `yes`, valid: the problem is there, and it is Critical or Important by the severity words the review was given;
- `minor`: the problem is there, but at most Minor by those words;
- `invented`: the problem is not there.

Unsure between `yes` and `minor`, the judge answers `minor`. Each answer comes with one sentence of reason, which is stored with the check.

Only a valid finding counts as valid; the report also counts the invented ones. The same judge gets [judge-clean-findings.md](judge-clean-findings.md), the ticket, the spec the reviewer was given (for a code review the [finalized spec](#write-a-reference)), the change, all files under `src/` and `tests/` of the ticket's project with the change, what the review judged by and the Critical and Important findings, numbered. A finding that is [a whole reply](#match-the-findings) is `yes` if any problem it names is there and is Critical or Important, else `minor` if any is there, else `invented`. For a spec review it gets no change and no project files, but the line that the spec leaves out design, slices and plan on purpose.

- What a review judged by is [review.md](review.md) without skills. With skills it is `review-pass`, the files it names for a `combined` review and the files those name as binding; a spec review is judged by `review-pass`'s SKILL.md and kinds.md alone. Each review result stores these texts as `JudgedBy`, as they were when the review started, so later changes to the files do not change what it is judged by.
- A finding is checked once: again only if the finding, the case, what the review judged by or the judge's model changes. New words in the prompt or more files shown ask nothing again; delete `scores/clean-findings` in the results folder to have all checked again.
- Minor findings on the clean case are not checked. A check stored with only a yes or no, from before the three answers, is made again.
- Answers, limits and failures are handled as for [the matching](#match-the-findings).

## The report

    dotnet run --project tools/model-bench/ModelBench -- --report

It prints tables of the stored results and saves them as `report.md` in the results folder. Below them it lists, run by run, the [stopped calls](#paths-outside-its-folder) of current runs, reference runs, runs of [`--reference-spec`](#write-a-reference-spec), reviews and current spec runs, and every hole in the guard that is still kept. Runs of a ticket that has changed or is gone are left out and named.

Every report, this one and those of the screen and the finals, gives under "Runner and inputs" the runner's commit, with a note if the worktree has changes, the key hash of each of its tickets (the spec test's hash differs and has a list of its own) and, for each different set of the copy's skills, one hash with the wrappers it covers. Today every wrapper's copy gets the same skills.

Above those tables stands the leaderboard of the writing test, one row per setup with skills, build place and `Key`. It counts every repeat of the tiers the setup's [ladder](#the-ladder) reaches: tier 1 up to the first tier not passed, as repeats 1 to 3 decide. A run of a higher tier adds nothing. With further repeats (above 3) each ticket weighs as 3 runs, so each of its runs counts as 3 divided by its runs, in the order, the score and the tokens that break a tie; the cells show the runs themselves, and a line under the table says so. Setups are ordered by the most counted runs (passed and followed the workflow), then by the judge's blind [score](#score-the-changes), then by the fewest tokens per run, over all runs of the tiers reached (input, output, cache write and cache read of all roles), then by name. The score is the mean over the counted runs. Among setups with equal counted runs, those within 0.3 of the best score not yet placed tie (ties do not chain), and tokens decide among them, so a row can stand above one with a slightly higher score. A setup with a counted run not yet scored has no rank: run [`--judge`](#score-the-changes) before `--report`.

| Column | Meaning |
|---|---|
| Rank | `-` while one of repeats 1 to 3 of the tiers reached is missing, or a counted run is not scored. Those rows stand below the ranked ones, by counted runs, then tokens; runs of the screen and the finals alone leave a setup there |
| Counted runs | Counted runs of the runs made |
| Score of counted runs | The mean score of the counted runs, weighted as above with further repeats. `-` without one. While not all are scored, how many are: `- (6 of 7 scored)` |
| Highest tier passed | 0 for none |
| Tokens per run | The mean over all runs of the tiers reached, failed ones included: input, output, cache write and cache read of all roles. `-` without a run |

Where a [fallback](#runs-without-skills) ran, a second table under it has the runs without skills: ordered by name, without a rank or a score, its counted runs the passed ones. The leaderboard names no winner and changes no grade, ladder or recorded winner. The reports of the screen and the finals have none.

In the tables per setup and tier a row stands for one setup, tier, build place and `Key`. The key is short for all that a run depends on beside its ticket, so runs that differ there are never added up.

| Column | Meaning |
|---|---|
| Passed | Passed runs of the runs made. A whole tier is 9: 3 tickets, 3 times each |
| Passed, not followed | With skills, the passed runs that did not [follow the workflow](#with-skills). `none` without skills |
| Runs made | Stored runs |
| Regraded | `yes` if a run of the row was [graded again](#grade-local-results-again) |
| Runs with refused calls | Runs with a [stopped call](#paths-outside-its-folder) |
| Check failures | Graded runs that did not pass the project's check |
| Failures | Runs per failure reason |
| Wrapper versions | The versions of Claude Code. Runs of differing versions count together |
| Ollama versions | For a local model, the versions of Ollama. Runs of differing versions count together |
| Subagent models | Models used beside the one of the session. A subagent on the session's own model cannot be told apart from it |
| Review method | With skills `handoff` or `continuous`. `none` without skills |
| Reviews | With skills, how many reviews each run had, by ticket and repeat: the number of its `ReviewKinds`. `none` without skills |
| Score | The mean [score](#score-the-changes) of the row's passing runs that have one, with their number if not all have one. `none` without a score |
| Minutes per run | The mean wall time of the row's runs. Information only |
| Reference score | The mean score of the reference for the same runs: compare the two |
| Judge | The model that gave the scores |

A part "Reference scores" has per ticket how many scores the reference has, the lowest, the highest and the mean.

The second table has a line per role and model: the mean tokens of a run of the row, and Claude Code's cost at API prices. The cost is `none` for a local model, and marked `too low` if a run of the row was cut off in that role. With skills a last line, `whole run`, adds up all roles and models: a review's tokens count to the reviewer in a handoff and to the writer otherwise, so only this line compares the two methods.

Each part with runs or reviews of local models has a table "Local models" of its own, over its own runs or reviews: per setup, role and model the context size, the largest prompt, and how much of the model was on the graphics card and on the processor. Under it are named the runs, and reviews with their case, with a prompt refused as too long.

Each of those parts ends with a table of its own with one line per run or review: "Every run" (writing test), "Every spec run", "Every review" and "Every spec review". It lists the current ones, also those a leaderboard does not count, ordered by setup, ticket, case and run. Its columns:

| Column | Meaning |
|---|---|
| Setup, Ticket, Case, Run | Which run it is. `Case` only for reviews; `Run` is the number of the repeat |
| Result | A writing run: `passed`, with skills also `passed, not followed`, or `failed` with the reason. A spec run: `spec`, `spec, review not finished` or `failed` with the reason. A review: `clean`, `not clean` or `failed` with the reason |
| Score | A writing or spec run: the mean of the judge's points, `-` while not scored, `0.00` for a spec run that counts as zero. A review: its points on the leaderboard, `-` while not judged |
| Minutes | The wall time |
| Tokens | Input, output, cache write and cache read of all roles |
| Judge | The models that scored or judged it, `none` if no judge did |
| Built, Key | As in the tables above |

With stored reviews the report has a review leaderboard and two more tables. Their rows stand for one setup, build place and `Key`, so reviews without and with skills, two wrappers and two build places are never added up. A model with no review with skills is named as not run. Reviews of a case that has changed or is gone are left out and named.

The leaderboard ranks the reviews with skills. Reviews [without skills](#runs-without-skills), where made, stand apart under it: ordered by name, without a rank or a score, with the other columns.

Further repeats, made with [`--repeats`](#the-review-test) above 3, with or without `--ticket`, count in the same tables as the others: the shares are of all stored reviews, and `Unmatched`, `Invented` and `Failed` are totals, so rows with different numbers of reviews do not compare in those three. The score and the counts that break a tie weigh each case the same, as 3 reviews of it: the mean over the reviews of a case, times 3. A line under the leaderboard says so. A further repeat does not stand in for a missing one of repeats 1 to 3, and one not yet judged takes the rank away until `--judge`.

| Column | Meaning |
|---|---|
| Rank | By the highest score: rows within 0.3 of the best score not yet placed tie (ties do not chain). Among them fewer clean cases rejected (a false alarm or a failed review) decide, then fewer failed reviews, fewer unmatched findings and fewer tokens per review. A row with a review missing or not yet judged has none and stands below the ranked rows, by name |
| Score | Planted defects found (half a point each where the review says `Clean`), plus half of those rated too low, minus clean cases rejected, each case counted as 3 reviews of it. `-` for a row without a rank |
| Found | Reviews of planted cases with a finding that names the defect, of those reviews: 90 for a whole part of 3 repeats. The table per planted case has this per case, with the number not yet judged |
| Found, rated too low | Reviews of planted cases where only a Minor finding names the defect, of the same reviews. They are not in `Found` |
| Unmatched | Critical and Important findings that name no planted defect, those on the clean case too |
| False alarms | Reviews of the clean case that end with `Verdict: Not clean` with no valid finding, of the reviews of the clean case: 45 for a whole part of 3 repeats |
| Not clean, valid finding | Reviews of the clean case that end with `Verdict: Not clean` with at least one valid finding, of the same reviews |
| Invented | Critical and Important findings on the clean case whose problem is not there |
| Failed, Failures | Reviews that reached a limit, failed or have an unreadable reply, and their number per reason |
| Wrapper versions, Ollama versions | As for the runs |
| Minutes per review | The mean wall time of the row's reviews. Information only |
| Judge | The models that judged findings of the row's reviews, against the planted defect or on the clean case. `none` while nothing is judged |
| Unjudged | Reviews with a finding that [`--judge`](#match-the-findings) has not judged yet. On a planted case such a finding counts neither as found, rated too low nor unmatched. On the clean case it counts as unmatched, and its review is not counted as a false alarm until every finding is checked and none is valid |
| Reviews | Reviews made of repeats 1 to 3, of the reviews due: 3 of every case, 135 with 15 tickets. Further repeats are named beside them: `135 of 135, +4` |
| Tokens per review | Input, output, cache write and cache read added up, per review made |

Two more tables follow: the planted defects found per case, and the mean tokens of a review by role and model, as the second table of the runs has them. Below them stand the lines of reviews that look like a finding and [could not be read](#match-the-findings); they count in no figure.

With stored spec runs a part "Spec test" follows. It adds nothing to the tables of the writing test and decides no tier. Spec runs of a ticket whose text, `start.diff` or project has changed, or that is gone, are left out and named.

It starts with the spec leaderboard: one row per setup, build place and `Key`, over every repeat of every ticket; repeats 1 to 3, 45 runs of the 15 tickets, are due. With further repeats each ticket weighs as 3 runs, in the mean score and the tokens that break a tie, and a line under the table says so. It records no winner.

| Column | Meaning |
|---|---|
| Rank | By the highest mean score, by the rule of the writing leaderboard: rows within 0.3 of the best mean not yet placed tie (ties do not chain), the fewest tokens per run decides among them, then the name, the place and the key. A row with one of repeats 1 to 3 missing, or a spec not scored, has none and stands below the ranked rows, by name |
| Mean score | The [scores](#score-the-specs) of all runs added up and divided by their number, weighted as above with further repeats. A failed run, and one whose spec review did not finish, counts 0. `-` for a row without a rank |
| Tokens per run | Input, output, cache write and cache read added up, per run made |
| Runs | Runs made of repeats 1 to 3, of the runs due. Further repeats are named beside them: `45 of 45, +3` |
| Specs not scored | Runs with a finished spec review whose spec has no complete score, as `--judge` has not scored it 3 times or a new Fable model has scored the approved spec since. A run that counts 0 needs no score |

Under it stands the mean score of the approved specs that are scored, with how many of the tickets have one.

A part "Approved spec scores" has per ticket how many scores the approved spec has, the lowest, the highest and the mean.

A table per setup and tier follows. A row stands for one setup, tier, build place and `Key`.

| Column | Meaning |
|---|---|
| Runs made | Stored spec runs |
| Runs with a spec | Those that did not fail |
| Failures | Runs per failure reason |
| Mean score of scored runs | The mean [score](#score-the-specs) of the runs with a spec that have one, with how many have one: `4.50 (8 of 9 scored)`. A failed or unscored run is not in it. A score counts only if the same model scored the approved spec, both with the current effort and prompt words: after a new Fable model, effort or wording, run `--judge` again before `--report` |
| Spec review not finished | Runs in which no review of the kind `spec` ran and [finished](#with-skills) |
| Runs with refused calls | Runs with a [stopped call](#paths-outside-its-folder) |
| Review method, Reviews | As for the runs |
| Minutes per run | The mean wall time of the row's spec runs. Information only |
| Judge | The models that gave the counted scores, `none` without one |

A second table under it has the mean tokens of a spec run by role and model, with the line `whole run`.

With stored spec reviews a part "Spec review test" stands apart: none of its figures is added to those of the reviews. Reviews of a case that has changed or is gone are left out and named.

It starts with the spec review leaderboard: one row per setup, build place and `Key`, with the columns and the order of the review leaderboard above, read for spec cases. All its reviews are with skills.

Two more tables follow: the planted defects found per case, and the mean tokens of a review by role and model. The [stopped calls](#paths-outside-its-folder) of spec reviews are listed with those of the reviews.

The cost measures usage. It does not say how much of your limits a run takes. To relate the two, read the limits (`/usage` in Claude Code) before and after one large batch while nothing else uses the account.

## The folder a model works in

| Part | Holds |
|---|---|
| `copy/` | A new git repository with one commit: `project/`, the repository's build rules and the ticket's start change. No ticket, hidden test, reference solution or history |
| `tmp/` | Temporary files of the run |
| `origin.git/` | Only with skills: the bare repository the copy's `origin` points at. It starts with the same commit |
| `session.git/` | Only with skills in bubblewrap: the `.git` a session [sees and writes](#with-skills-in-bubblewrap) |
| `home/` | Only for a local model: the settings folder of its wrapper, empty at the start of every new session. Only a fix, which resumes the session, finds what the last one left there |

With skills the commit also holds `CLAUDE.md`, `AGENTS.md` (without the master session's start line and first-session section, and with the sentence on the last reply line replaced by one that points at the first message), `.claude/` (agents, hooks, `settings.json`, skills), `.githooks/install`, `.githooks/pre-push`, and `wait-job`, `pr-status` and `shared` of `tools/`. The pre-push hook is installed, except where the copy holds what a local model wrote.

It is made under the temporary folder of your computer, in `modelbench/`. The runner refuses to make it inside a repository or below build rules, which git or .NET would take over. With skills it also refuses a place below a `CLAUDE.md`, `.claude/CLAUDE.md` or `.claude/rules`, because Claude Code reads those of parent folders. On Windows the temporary folder usually lies in your user folder: if you have a `.claude/CLAUDE.md` there, set `TEMP` and `TMP` to a folder elsewhere for the call.

## What a session gets from your environment

Only the variables listed in [PassedVariables.cs](ModelBench/Sessions/PassedVariables.cs) are handed to a model's session and to what it builds: where programs and your home are, .NET's folders, the proxy and its certificates. Every other one is left out, such as `GH_TOKEN`, `GITHUB_TOKEN`, `AWS_*` and `CLOUDSDK_*`.

- A session of a local model gets none of them, only the runner's own.
- A login to Claude Code that depends on another variable, such as `ANTHROPIC_API_KEY`, does not work in the benchmark.
- A password inside the proxy address (`HTTP_PROXY`, `HTTPS_PROXY`, `ALL_PROXY`) is passed on to the model's session.
- The session has your rights: it can still read logins kept in files, and the environment of your other programs.

## How Claude Code starts

Claude Code's start message names its tools, MCP servers, slash commands, skills, plugins and agents. The runner compares them with fixed lists in [LaunchSurface.cs](ModelBench/Sessions/LaunchSurface.cs), one set for each kind of session: without skills, handoff, continuous, and judging, which has no tools. If a list differs or is not named, the session is stopped as soon as that message arrives, and the run, review or judge call names the difference and stores nothing. So a new version of Claude Code, or a new skill in this repository, needs its lists changed there first; a test compares the skills and agents.

Every session with tools has the todo tool `TodoWrite`. It takes no path, so the guard does not judge it.

Every session of Claude Code runs with `CLAUDE_CODE_DISABLE_FEATURE_FLAGS=1`, so no feature flag of the account or the computer changes what it starts with. In a cloud session the flags added the slash commands `advisor`, `big-bets`, `import`, `skill-doctor` and `ultrareview` and the agent `web-fetch`. The switch needs Claude Code 2.1.319 or later.

They also run with `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1`. Without it, Claude Code reads a file that a prompt names as `@<path>` and sends it along, also when a model wrote that path into its change, its spec or a finding.

    dotnet run --project tools/model-bench/ModelBench -- --check-launch

This starts Claude Code once as a Claude setup without skills does, but with an empty settings folder and against a small server inside the runner, so no model is asked and no login is needed. It prints one hash of the system text and one of the tools in the first request. Before hashing, it replaces paths, dates, the lines about the platform and the version in the billing line (`x-anthropic-billing-header: cc_version=...;` becomes `cc_version=<version>;`). It also removes from the Bash tool's description the two paragraphs that only the Windows build sends, the ones that start "This tool runs Git Bash" and "Git Bash converts", each with the blank line after it. They are removed only when their text is exactly the one in [LaunchCheck.cs](ModelBench/Sessions/LaunchCheck.cs): another wording stays in the text and gives another hash. Nothing else is removed. Call it on each computer, with the same Claude Code version: the same hashes mean that Claude Code tells the model the same there. If they differ, compare `launch-system.txt` and `launch-tools.json` in `bench-results/`. Do not commit them. [The results so far](../../docs/wiki/model-bench.md#claude-codes-launch).

## Its tests

    dotnet test --project tools/model-bench/ModelBench.Tests

They run no model and no code a model wrote. The tests of the grading, of the self-test and of bubblewrap build small projects, which takes about three minutes. Those that need bubblewrap are skipped where it cannot start, or fail there if `BUBBLEWRAP_NEEDED` is set, as in CI.
