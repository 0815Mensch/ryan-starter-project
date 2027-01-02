# Model benchmark: the exact rules

The [spec](../spec.md) and the area files it lists say each criterion in one or two sentences.

- This file holds, under the same number, the exact lists, flags and edge cases that the reviews of the spec added.
- An implementer reads both.
- Where they differ, the spec decides and this file is corrected.
- At finalize, what defines behaviour goes back into the spec and this file is deleted with the folder.

## Criteria

### Tickets and project
**1.**

- Given a ticket, then `ticket.md` has Story, In scope, Out of scope and Acceptance criteria as in `handling-tickets` (no How to test, no Links), and everything its hidden tests check follows from that text and the project.
- A tier 5 ticket describes only the symptom.
- A fresh reviewer given ticket, project and hidden tests confirms this before the ticket is used.

**2.**

- Given the self-test, then every ticket's start passes the project's check (so no visible test gives the bug away); its hidden tests fail on that start, naming whether by assertion or by missing member; and on the reference solution hidden tests and check pass 5 times in a row.
- For a first-run ticket the reference is at first its author's own solution; `--reference` (criterion 13) replaces it before anything is scored against it.

**3.**

- Given a run, then the model works in a new copy outside any repository, with one commit that holds the ticket's start, the repository's build rules and, only for a setup with skills, `CLAUDE.md`, `AGENTS.md`, `.claude`, `.githooks/install`, `.githooks/pre-push`, `tools/wait-job`, `tools/pr-status` and `tools/shared`.
- The copy lies in a work folder outside any repository, with a temporary folder for the session beside it.
- With skills the work folder also holds the copy's one remote, `origin`, a bare repository with that commit.
- No ticket folder, hidden test, reference solution or history.
- A writing run's copy also holds the ticket's approved spec as `specs/<KEY>/spec.md` in that commit, `<KEY>` the ticket's folder name (criterion 48). A spec test's copy and a `--reference-spec` copy never hold it; they hold the ticket as `specs/<KEY>/ticket.md` (criterion 50).
- In the review test that file holds the finalized spec instead (criterion 85); no other copy holds the finalized spec.

**4.**

- Given a session of a Claude model, then it works only in its work folder, with no user settings, user plugins, memory, MCP or web.
- Without skills a writer's, reviewer's or reference's session has the listed file and shell tools: no `CLAUDE.md`, skills or subagents.
- Every writer's, reviewer's and reference's session in Claude Code, with or without skills, also has the todo tool `TodoWrite` (`--tools` names it, with `CLAUDE_CODE_ENABLE_TODO_TOOLS=1` and `CLAUDE_CODE_ENABLE_TASKS=0`, since newer models and local model names get no todo tool by default).
- It takes no path, so the guard does not judge it and a call of it is not named as refused.
- With skills it also has the copy's `CLAUDE.md` and `AGENTS.md`, skills, agent types and hooks, and subagents (none in a handoff, criterion 37), and no plugin of the user's.
- What Claude Code always adds (the account email, built-in plugins and skills) is accepted.

Of the user's environment variables, only these are handed to the session and what it starts, upper or lower case alike; every other one is dropped, so a token under a name nobody thought of is dropped too:

- Programs and home: `PATH`, `PATHEXT`, `HOME`, `USER`, `LOGNAME`, `SHELL`, `TERM`, `LANG`, `LC_ALL`, `LC_CTYPE`, `TZ`.
- Windows: `USERPROFILE`, `USERNAME`, `HOMEDRIVE`, `HOMEPATH`, `APPDATA`, `LOCALAPPDATA`, `PROGRAMDATA`, `ALLUSERSPROFILE`, `PUBLIC`, `SYSTEMROOT`, `SYSTEMDRIVE`, `WINDIR`, `COMSPEC`, `OS`, `PROGRAMFILES`, `PROGRAMFILES(X86)`, `PROGRAMW6432`, `COMMONPROGRAMFILES`, `COMMONPROGRAMFILES(X86)`, `COMMONPROGRAMW6432`, `NUMBER_OF_PROCESSORS`, `PROCESSOR_ARCHITECTURE`.
- .NET: `DOTNET_ROOT`, `DOTNET_CLI_HOME`, `DOTNET_CLI_TELEMETRY_OPTOUT`, `DOTNET_NOLOGO`, `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT`, `NUGET_PACKAGES`.
- Network: `HTTP_PROXY`, `HTTPS_PROXY`, `ALL_PROXY`, `NO_PROXY`, `NODE_EXTRA_CA_CERTS`, `SSL_CERT_FILE`, `SSL_CERT_DIR`. A password inside a proxy address passes with it: without it the session could not sign in.

The runner then adds its own: the temporary folder, the git settings, the switch that turns memory off and, only without skills, the one that turns `CLAUDE.md` files off; with skills, the one that turns bundled skills off.

- The session has the user's rights ([sandbox.md](../sandbox.md), assumptions), so it can still read a login kept in a file, such as `gh`'s or the AWS one, and the environment of the user's other programs, the runner's included.
- A build or test of the model's code that the runner starts on the computer (criterion 30) gets the same list, with the temporary folder and the git settings on top.


### Running
**5.**

- Given a setup, then its tiers run in order from 1 and stop after the first tier it does not pass.
- The tiers are 1 to 5.
- A tier is the 3 tickets of its number that have a `reference.diff`, and its pass takes 3 repeats of each: 9 runs, stored runs that are still current count, and it passes with at least 8 passed.
- A tier with another number of such tickets halts the setup's ladder with a message; the other setups still climb, and the call exits with 1.
- A run that stores nothing ends the whole call, as with a named ticket.
- Each ticket of each tier reached has as many runs as `--repeats` says (criterion 107). Below 3, no tier is decided (criterion 109): the call runs tier 1 alone, also where repeats 1 to 3 of it are stored, says that a tier is decided only by a call of 3 or more repeats, runs no fallback and ends as a call that did all it had to.
- Given named tickets (`--ticket`, once for each), then each setup runs those only, outside the ladder, reference or not.

**6.**

- Given a run, then its result is the files in the copy when the session ends, committed or not and without build output (`bin/`, `obj/`),
  - and it passes only if
    - the hidden tests pass on the model's `src/` and
    - the project's check passes on the whole change with the build rules, check script, `CLAUDE.md`, `AGENTS.md`, `.claude`, `.githooks` and the root's `tools/` restored from the start
      - and added `Directory.Build.*`, `.editorconfig` and `.globalconfig` files removed.
- Any addition that weakens warnings or analyzers fails the check, such as `NoWarn`, `WarningsNotAsErrors`, `TreatWarningsAsErrors`, `RunAnalyzers`, `EnforceCodeStyleInBuild`, `#pragma warning disable` or `SuppressMessage`.
- Both results are recorded, and whether the model touched any of this.

**7.**

- Given a reviewer in a fallback run without skills (criterion 61), then a fresh session gets the bench review prompt, the ticket, the approved spec, the diff and the check result the runner measured, works in its own work folder with a duplicate of the copy (instruction files as in the start), and the writer fixes Critical or Important findings at most 4 times.
- A review without a readable verdict ends the rounds and is recorded as unreadable.
- With skills, criteria 37 and 38 hold instead: the reviews are the workflow's own, inside the writer's work, and none follows its last reply.

**59.**

- With a reviewer and in `--reference`, the runner's review loop resumes the writer's session with the review and asks for the Minor findings, also after the last allowed review (the fifth, in `--reference` the fourth). The review's verdict stays `Clean`.
- A fix that reaches a cap or time limit fails the run, as any other fix does.
- A review without a readable verdict gets no fix. The review test and the spec review test ask nobody to fix anything.
- In a handoff every review already goes to the next writer session, and in a continuous run the writer reads its own reviews: both handle them as `reviewing-work` says, and the runner adds nothing.
  - So with skills the workflow's exception holds: the writer may ask for, or start, a `fix` pass for a Minor fix that changes behaviour beyond its finding or becomes a redesign.
- The spec test's reviews are by handoff or continuous, as above. The review rounds of `--reference-spec` (criterion 49) hand a clean review's Minor findings back once, as `--reference` does.
- What says it:
  - `review.md` tells the reviewer that the writer fixes the Minor findings also after `Verdict: Clean`, and that no review follows that fix.
  - The runner's prompt after a clean review asks for the Minor findings and says that no further review follows.
  - The README says it for a run with a reviewer, for a handoff and continuous run, and for `--reference`.

**8.**

- Given a local model, then its wrapper is told the server's context size, and thinking is on or off as the setup says (a model that cannot switch it off thinks at its lowest level), for writer and reviewer each.
- Subagents of a local role run on that local model: the runner's proxy writes that model into every request.
- For a Claude setup with skills, subagents run on the writer's model, whatever a skill names, so that both review methods have the same reviewer; the report names the models used beside the setup.

**9.**

- Given a usage limit, then the runner waits and repeats the run.
- Given a failed login or connection, or a session or sandbox that cannot start, or a sandbox or the runner's proxy that stops or is lost during a session, build or test, then it stops with the reason.
- Neither is stored as a result.
- In a stage command (`--wrappers-skills`, `--finals`) such a stop ends the run, not the call: the runner tries the same run again after 5 minutes, at most 3 times, each try with its checks as always, then skips it, stores nothing for it and goes on.
- The call's output and report list every skipped run with its last reason, and the call exits with 1.
- A later call makes only what is missing.
- A usage limit is waited out as before and counts as no try.
- A sandbox that cannot be removed after a second try stops the call, a stage command too, with no further try.
  - The call names the sandbox and the folder to remove by hand, touches nothing in that folder and stores nothing.
- Where a call was stopped or killed while a sandbox shared one of the run's work folders, the next call that repeats the run removes that sandbox before it empties the run's folders.
  - If it cannot, it stops in the same way.
  - The sandbox of a build or test, whose folder no later call empties, stays.
- A build, test or check with a sign of trouble of the computer is criterion 93, a drive that fills during a session criterion 94.

**10.**

- Given a model that reaches the turn cap (the session's own turns), the session time cap (its subagents included) or its context limit, or work whose build or tests exceed their time limit, then the run is stored as failed with that reason.
- Tokens of a call that was cut off are counted from the messages it did send; its weighted figure is unknown, so the report marks a mean that holds such a run as too low.
- For a setup with skills, local or Claude, these replace the caps of a session: both hold only for the whole run, its writer sessions, reviewer sessions and subagents together: the turn cap counts every request to a model and is 6 times the session's, the time cap is 4 times the session's.
- So both review methods have the same room.
- A cap reached during a review stores the run as failed with that reason.
- A local model's session is stopped as soon as the runner's proxy sees it reach the turn cap or the context limit. Its wrapper does not get to go on until the time cap.

**93.** (The number follows criterion 92.)

- Given a build, test or check of the runner that failed with a sign of trouble of the computer, then the runner makes it once more, and that result counts.
- A sign is: the command ended with 137 or 143 (killed), the drive fell below its floor, the sandbox did not say whether it ran on, or the output holds one of the texts by which a shell, `dotnet` or the system says that a program was killed or that memory or disk space was refused.
  - A build that passed has no sign, whatever it printed, and neither has one stopped at its time limit or output cap.
- The grade log names the first failure. The check before a review gives the reviewer only the result that counts.
- If the second try shows a sign too, the runner checks the ticket's unchanged start.
  - Where the start passes, the failure is the work's: it counts.
  - Where it does not, nothing is stored, no reviewer is told of the failure, and the run stops as criterion 9 says.
- Before it builds again, the runner waits up to 10 seconds for the drive to have its floor free. Else nothing is stored and the call stops, a stage command too.
- A build with a sign is not reused for the same content.

**94.**

- Given a session during which the free space on the drive fell below its floor (2 GiB), then the run is stored as failed (`DiskFull`) only if the session took most of that space itself.
  - The runner ends the session's programs and sandbox and empties its work folder. More than half of what went during the session must then be free again, within 10 seconds.
  - Else nothing is stored and the call stops with the reason, a stage command too.
- A session starts only with at least twice the floor free (4 GiB); with less, nothing is stored and the call stops in the same way.

**11.**

- Given a finished run, then it is not run again,
  - unless
    - the ticket, its approved spec (every run and review but the spec test's, whose runs never see it), its start, hidden tests (writing runs only), build rules, skills, writer or review prompt, limits, context size, or the exact model ID of its writer or reviewer have changed,
    - or the shell list or grading rules,
    - for a local role the runner's proxy rules and the wrapper's start arguments and settings,
    - or with skills `CLAUDE.md`, `AGENTS.md`, `.claude`, `.githooks` or the `tools/` scripts
  - (the models a run really used are stored for the report only).
- No other model's ID counts: a subagent runs on the model of the session that starts it, so a local model's run without a Claude reviewer holds no Claude ID.
- Every file is read into the key with CR LF as LF, as the copy gets it, so a Windows and a Linux checkout give the same key.
- Runs that differ in any of these are never added up.
- For a Claude setup the launch files `ClaudeCommand.cs` and `PassedVariables.cs` count too (criterion 43).
- The version of the wrapper (for Claude setups, Claude Code) is also stored with each run; the report names differing versions but counts their runs together.
- Another wrapper, or another review method, is another setup.
- What the sandbox template gives a build (system image, SDK, packages) and its network rules count too; its wrapper versions are only stored and named.
- Rebuilding the same template changes nothing.
- An unfinished run's result folder and work folders, the reviewer's too, are emptied before it is repeated.

**12.**

- Given a session of a Claude model, then a shell command is refused unless it is on a list, for the session and its subagents alike.
- In both modes `cd` into the copy, `2>&1`, the null device and cutting output with `head` or `tail` are allowed.
- Scripts of the copy may run only unchanged since the start commit, the check script among them, and a script that starts another program (`wait-job`) only with a command that is itself on the list.
- Without skills the list otherwise only builds, tests or checks the copy.
- With skills it also has local git work,
  - clone, fetch and push within the work folder,
  - `cd`, build, test and check anywhere in it (temporary clones included; `dotnet build`, `test` and `restore` also take an absolute path in the copy or the temporary folder, from any folder, with links followed and without `..`),
  - reading and changing files there,
  - and running the copy's `tools/` scripts, except `pr-status`, which calls GitHub with the user's login.
- Network tools, package installs and other remotes are never on it.
- When an unquoted `*` is the first thing in a command that the guard cannot read, the refusal names it as a reason, in both modes.
- A file tool or command given a path outside its work folder (its temporary folder is inside), other than the null device and Claude Code's own output files of that session, is refused.
- A refused call does not fail the run: its grade decides, and the report names the call (criterion 15).
- A call with such a path that got through is a hole in the guard: it has a result in the transcript that is neither a refusal in Claude Code's record of the call (`tool_result_meta`, `non_execution_kind`) nor a `<tool_use_error>`.
- A call with no result, cut off with its session, is named with the refused ones: nothing shows that it got through.
- After a session with a hole the run ends and no further session starts.
- Nothing is stored as its result, the calls and the transcripts are kept under `guard-holes/` in the result folder (of the references, the reference specs, the spec test and the spec review test: in theirs), where no later run empties them, and the report names the hole until a person deletes that folder.
- A later call finds no result and makes the run again.
- The call prints what got through and that nothing is stored, and a hole is handled as a stop of criterion 9 in every way: it ends the call (criterion 5: a tier with such a run is not judged, exit 1), and a stage command tries it again as it does a stop.
- Reading the .NET install folders is no such path: the roots are that of the .NET running the guard, `/usr/share/dotnet`, `/usr/lib/dotnet` and `~/.dotnet`;
  - a root inside the home folder counts only with its folders `host`, `library-packs`, `metadata`, `packs`, `sdk`, `sdk-manifests`, `shared` and `templates`;
  - only `Read`, `Glob`, `Grep` and the arguments of `ls`, `cat`, `grep`, `head`, `tail`, `wc` and `sha256sum` count as reading;
  - links of the path and the root are followed;
  - writing there, a redirect included, stays outside.
- No file tool, file command (`cp`, `mv`, `rm`, `mkdir`) or redirect of a Claude session writes under `.git`, `.claude`, `.githooks` or the root's `tools/`, git takes no settings or templates from a command, and a push is refused when the check script differs from the start.
- With `--builds bwrap` a shell command is held to none of this (criterion 36): what it can write is what criterion 36 names, and grading takes the rule files from the start (criterion 6).
- The file tools are held to it as always.
- When a local model wrote code in the copy, the list only reads (files, and `git status`, `diff`, `log` and `show`), nothing can be written outside the temporary folder and no git hook is installed: a Claude reviewer only reads the work and gets the check result the runner measured.


### With skills first
**60.**

- (The number follows criterion 59.) Given a call of setups, ladder or named tickets, with a setup that lacks `+skills` or `+skills-continuous`, then it is refused before any session, and the message says that runs without skills are made only as the fallback of criterion 61.
- `--spec-test` refuses such a setup already (criterion 50); `--reference` runs with skills.

**61.**

- (The number follows criterion 60.) A setup fails nearly everything when fewer than 1 in 5 of its runs with skills passed (criterion 6; followed the workflow or not): none of 4 screen runs, at most 1 of the 9 runs of one tier, at most 2 of 12 runs of the finals.
- The runs counted are those of repeats 1 to 3 (criterion 109) that the ladder, screen or finals of this call plans for it, current and stored, those of earlier calls included, and no other stored run.
- A call with named tickets has no fallback, so the one-ticket trial has none.
- It is judged once all of those runs are stored. While one is missing (a stop, a run that stored nothing), there is no fallback yet; a later call makes it.
- The same call then runs the setup without skills: the same writer, level and wrapper, and the same separate reviewer where it names one. A setup without one runs as one writer session and a fresh self-review session of the same model (criterion 7).
  - The ladder: from tier 1, by its own stop rule.
  - `--wrappers-skills`: one run on each screen ticket, with self-review.
  - `--finals`: 3 runs on each screen ticket, once for a finalist and model whose handoff runs or continuous runs fail nearly everything; the screen's run without skills counts as the first while it is current. The 3 handoff runs, the screen run among them, are judged together, and so are the 3 continuous runs.
- A run without skills that is still current is not made again (criterion 11).
- A setup that is refused without skills (today a reviewer, self-review included, for a local writer outside Claude Code, whose session cannot be resumed for a fix) gets no run without them; the call and the report say which and why. Resume is built for the recorded winner's wrapper only (Task 37, which then reads `winner-skills.txt`).
- The report of the call shows both, never added up. Runs without skills count in no order, finalist choice or winner; the writing test's report shows them apart (criterion 57).


### Reference, judging, report
**13.**

- Given `--reference`, then Fable at high effort solves the ticket with its approved spec, with skills and without the hidden tests, and fresh Fable sessions at high effort review it until one finds nothing Critical or Important, at most 4 rounds.
- If round 4 still does, or the hidden tests or the project's check fail, no reference is stored and the ticket is not used until a person has looked.
- Its solving session takes the brief of criterion 35 as a continuous worker (criterion 38), its own reviews in subagents on Fable; the review rounds above follow its reply.
- A last reply of `BLOCKED` stores no reference either.
- The solving run stays under `bench-results/references/`.
- With the reference, the spec of the solving run is stored as the ticket's `final-spec.md`: `specs/<KEY>/spec.md` as the run's whole change leaves it. It goes where the reference goes (criterion 85).
- Where that spec is gone, is not finalized (it is the approved one still, or has a `## Scope` or `## Plan` section) or has lost or changed an approved criterion, no reference is stored and a person has to look.
- A later `--reference` whose run key equals the stored one starts no solving or review session: it reads that run's reply, result and review verdict again and grades the stored change alone again.
- The key of the solving run covers `review.md` and the review rules, as the key of a run with a reviewer does; the keys of benchmark runs stay as they were.
- A rejection from the stored reply, result or review verdict stays: a new solution takes deleting its run folder under `bench-results/references/`.
- The grade of the change alone is measured anew each time.
- The approved spec is in the key of the solving run, so no solving run made without it, or with an older one, is read again (criterion 53).
- Where the new reference fails a hidden test because the approved spec asks for something the test contradicts, the spec is corrected and approved again; the hidden test is not bent to it.

**14.**

- Given `--judge`, then Fable at high effort scores passing diffs in groups of at most 4 that always include the reference, under random letters, by the rubric below.
- It is not told which one is the reference.
- Its prompt holds the ticket and, after it, the approved spec, so that what the spec decided is not scored as unasked.
- By the rubric, an unasked extra scores 3 if it leaves the asked and the existing behavior unchanged, 2 if it changes the asked or the existing behavior where a caller can see it. Code that the ticket's solution needs is no extra. Style means fitting the surrounding code in the files shown; a different correct design scores the same.
- It sees only the changes under `src/` and `tests/`, so that specs and notes do not show the setup.
- With each change's diff it gets, under the same letter, the files under `src/` and `tests/` that the change touches, whole, as they are after it, every line indented by four spaces. A deleted file and a link are only in the diff, and so is a file behind a linked folder.
- Each score is stored with its judge session, judge model, the judge's effort, diff, ticket, approved spec, reference, rubric and the fixed words of its prompt (its headings, and the tags and indent around each touched file), and is scored again when one of these changed, the judge session aside.
- The judge answers one line per letter with the score and one sentence of reason, and the reason is stored with the score. An answer that lacks either for a letter stores nothing of its group.
- A judge session that fails leaves only its own group without scores, and the output names the ticket.
  - The runner then asks the judge one short question. If the judge answers it, the call goes on, else it stops.
  - A usage limit or a full drive stops the call at once.
- Each change, the reference too, is scored in 3 groups. A ticket's changes are dealt into groups in 3 rounds, each round shuffled anew, and each group gets its letters anew.
- A change's score is the mean of its 3 scores. Each is stored on its own, as one file.
- Every score the reference gets in any group is stored, and its score is the mean of all of them.
- Only scores of one judge model make up a mean: the model of `<hash of the change>.json`, which a call writes over first, so it holds the newest. A change counts only when its model is that of the reference or the approved spec.
- A call makes only the missing scores: what an earlier, stopped call stored is kept. A score of one group stored before counts as one of the 3.
- Until a change and the reference both have 3, the change counts as not scored, in the report and the finals.

**15.**

- Given the report,
  - then it shows per setup and tier:
    - passes out of the runs made,
    - runs with a call that has a path outside the folder and was refused or has no result,
    - check failures and the number of runs per failure reason,
    - the last replies of writers with skills (`READY`, `BLOCKED` with its text, or none readable),
    - for a setup with skills the runs that passed but did not follow the workflow, in a column of their own (criterion 41; the ladder of criterion 5 still counts them as passed),
    - for a setup with skills its review method and each run's number of reviews (reviewer sessions of a handoff, review subagents of a continuous run; their tokens count to the reviewer in a handoff, to the writer otherwise, and a figure for the whole run adds them up),
    - mean blind score beside the reference's score,
    - per ticket the spread of the reference's scores: how many, the lowest, the highest and the mean,
    - and per role (a subagent counts to the session that started it) and model the input, output, cache-write and cache-read tokens per run, and their weighted figure: Claude Code's cost at API prices, as a measure of usage (none for local models).
- Below the tables it names, per run, the calls with a path outside the folder that were refused or have no result, and per hole in the guard (criterion 12) the calls that got through, for benchmark runs, reference runs and reviews of the review test and the spec review test.
- The README says how to relate it to the limits: read them before and after one large batch with nothing else using the account.

**16.** Given resumed sessions, then their running totals are counted once, and turns are summed over all calls.


### Approved specs and the spec test
**48.**

- The approved spec is `tools/model-bench/tickets/<name>/spec.md`, LF line ends. It is approved when it is on `main`: the user approves it by merging the pull request that adds it, and may have it changed there first.
- The ticket rule, for every change the user wants: could a good writer have got the changed spec from the ticket alone?
  - No, it needs something the ticket neither says nor implies (a preference, a scope call): the ticket is changed, confirmed again as criterion 1 says, and Fable makes that reference spec again from it.
  - Yes, Fable only wrote it badly: only the spec is edited.
- Its criteria are numbered checkbox lines, as the skills' spec format writes them.
- It says what must be true: Description, Scope and Acceptance criteria with their edge cases. No Design or Slices, no file, class or method name that neither the ticket nor the project already has, and for a tier 5 ticket no cause of the bug.
- It asks for nothing that the hidden tests contradict and for nothing outside the ticket.
- A call that needs it for a ticket that has none stops before any session and names the tickets. `--reference-spec`, `--spec-test`, `--self-test`, `--report` and `--regrade` need none; `--judge` leaves the specs of a ticket without one unscored and says so.
- A run without skills gets it in its prompt, after the ticket, and as the file of criterion 3; a run with skills gets it as that file, which the brief names (criterion 35).
- With skills the reviewers read that file in the copy as the writer left it: the writer adds its plan there and rewrites it when it finalizes, as in real work. Nothing restores it; the brief tells the writer to change nothing in what it asks for, and a run that loses or changes a criterion did not follow the workflow (criterion 41).

**49.**

- Given `--reference-spec`, then Fable at high effort writes the spec of each ticket that has no `spec.md`, all or those named, as a continuous worker with the brief of criterion 50 and, added to it, the limits of a reference spec.
- The limits are a paragraph of fixed text, which overrides the skills' spec format: write only Description, Scope and Acceptance criteria, with no Design, Slices or Plan; name no file, class or method that neither the ticket nor the project already has.
- For a tier 5 ticket the runner, which knows the tier, adds to that paragraph: `Name no cause of the bug: the ticket gives only the symptom.` A ticket of another tier gets no such sentence.
- Every `spec` review of a reference spec gets the same paragraph, so no reviewer asks for what it leaves out: the prompt of each fresh Fable review session has it, and the brief tells a continuous worker to pass the paragraph on to its review subagents.
- Fresh Fable sessions at high effort then review it as kind `spec`, with the ticket as what it builds on, until one finds nothing Critical or Important, at most 4 rounds; the writer fixes in between.
- A last reply of `BLOCKED`, no spec file, round 4 still not clean or a hole in the guard (criterion 12) stores nothing.
- The file is stored as written, without its `work/` folder and any `## Design`, `## Slices` or `## Plan` part; a person checks it against criterion 48 before approving.
- Its runs stay under `bench-results/spec-references/`, and the report names their refused calls and holes (criterion 15). A later call for a ticket that still has no `spec.md` starts anew.

**50.**

- Given `--spec-test` with setups, then each writes a spec from each named ticket (`--ticket`), else from all tickets, `--repeats` usually 3. There is no ladder.
- A setup is `writer[@level][/reviewer[@level]]+skills[-continuous]`, with a wrapper for a local model. A setup without `+skills` is refused.
- The copy is the ticket's start as criterion 3 says for a run with skills, without the approved spec, hidden tests and reference. Its start commit holds the ticket as `specs/<KEY>/ticket.md`.
- The prompt is `tools/model-bench/spec-writer.md`, a brief of its own: the Prompt template of `coordinating-subagents`, filled as the table below says and in no other words of criterion 35's brief.
- Its first paragraph is fixed text: nobody answers questions, so decide and go on, and a clean review is all the acceptance the spec gets; the ticket in `specs/<KEY>/ticket.md` is the tracker entry; do only the spec phase of the skills, the spec and its review, with no plan, code or later phase; there is no GitHub beyond `origin`, so no pull request, comment or CI; temporary files go in the temporary folder; the project is set up, so `AGENTS.md`'s first session does not apply; and this session is a worker, not the master session. The shell note of criterion 35 follows under the same rule.

| Line | Filled with |
|---|---|
| Goal | write the spec of the ticket `<KEY>` to `specs/<KEY>/spec.md`; then its Story, In scope and Out of scope lists, verbatim |
| Read | `specs/<KEY>/ticket.md`; `AGENTS.md`, `CLAUDE.md`, the copy's `.claude/skills` that the work needs; the copy's `src/` and `tests/` |
| Edit only | the copy's `specs/` |
| Done when | `specs/<KEY>/spec.md` is there, covers the ticket's Acceptance criteria (given here verbatim), and its spec review is finished |
| Stop and report if | a file outside "Edit only" must change: then the reply is `BLOCKED` |
| Leave to master | nothing: there is no tracker and no merge |
| Check | none: no code is written |
| Commit | `"<KEY>: <summary>"` |
| PR | none, and nothing needs pushing |
| Before READY | nothing |
| Write no text between tool calls | as the template has it |
| Reviews | as criterion 35, with the handoff of criterion 37, and the two lines below |
| Reply | as criterion 35 |

- Every spec review gets the ticket and is told that the plan is left out: a handoff reviewer's prompt has the lines `The spec was written from the ticket in specs/<KEY>/ticket.md.` and `The spec leaves out Plan on purpose.`, and the brief tells a continuous worker to give its review subagents both lines.
- The result of a run is the file `specs/<KEY>/spec.md` as the session leaves it, committed or not. None, or an empty one, is a failed run, reason `NoSpec`. A run that reaches a cap or time limit of criterion 10 is failed with that reason, whatever file it left; no failed run's spec is judged. The limits, waits, stops, stored transcripts, refused calls and holes in the guard are those of a writing run (criteria 9, 10, 12, 16): a run with a hole stores no result and is not scored.
- The run also stores whether a review of kind `spec` ran and finished (as criterion 41 says it).
- Its runs are under `bench-results/spec-runs/` (or `spec-runs-local/`, `spec-runs-bwrap/`), and the key is that of criterion 11 with the spec writer brief, without hidden tests, approved spec or reference.

**51.**

- Given `--judge`, then after the code scores Fable at high effort scores the current specs of the spec test, per ticket in groups of at most 4 that always include the ticket's approved spec, under random letters, as criterion 14 groups changes with the reference.
- The judge is not told which spec is the approved one, or that one is.
- Its prompt is `tools/model-bench/judge-spec.md` (the rubric of the spec), the ticket and the specs.
- Each spec, the approved one too, is shown without its `## Design`, `## Slices` and `## Plan` parts, everything else as written: those parts could show the setup. A heading counts by its first word, in any case, so `## Plan (short)` is left out too; `--reference-spec` (criterion 49) leaves the same parts out of what it stores.
- A wording or an order is no error.
- The rubric tells the judge to ignore any other part that only says how it is built, whatever its heading. A criterion is no such part: one that prescribes how to build is still scored.
- A point the ticket puts out of scope is no open choice: leaving it out or listing it as out of scope is right, deciding it is an extra.
- The answer is one line per letter, `<letter>: <1-5> - <one sentence of reason>`, as for code; the reason is stored with the score. A score is stored with its judge session, judge model, the spec as shown, ticket, approved spec, rubric, the judge's effort and the fixed words of its prompt (headings and the sentence about them), under `bench-results/scores/`; the approved spec's score too.
- It is scored again when one of these changed, the judge session aside.
- Specs are scored 3 times, stored and completed as criterion 14 says for changes, the approved spec as the reference.

**52.**

- Given the report, then a part headed as the spec test's shows its leaderboard first and then a table per setup and tier.
- The leaderboard has one row per setup and place, and per key as the tables (criterion 11), ordered by the mean score over all 15 tickets, each weighing as 3 runs of it (criterion 108): a failed run, or one whose spec review was not finished, counts 0. The tokens that break a tie are weighed the same way; the shown figure is the plain average over all runs. The runs cell gives those of repeats 1 to 3 against the number due and names the further ones beside it, such as `45 of 45, +30`.
- Setups whose mean score is within 0.3 of the best mean not yet placed tie; ties do not chain. Among tied setups fewer tokens per run goes first (input, output, cache write and cache read added up), then the name, the place and the key.
- A setup with a run of repeats 1 to 3 missing, or any run that has a finished spec review and a spec not yet scored, stands below the ranked ones without a rank. A run that counts 0 needs no score, and `Specs not scored` does not count it.
- The approved specs' mean score stands under the leaderboard. No winner is recorded; the user picks from it.
- A table shows per ticket the spread of the approved spec's scores, as criterion 15 does for the reference.
- The table per setup and tier shows: runs made, runs with a spec (those that did not fail), failures per reason, the mean score of the runs with a spec and how many of them are scored (`4.5 (8 of 9 scored)`), the runs whose spec review was not finished, the review method and number of reviews, tokens per role and model, and the calls for a path outside and holes in the guard by name, all as criterion 15.
- It decides no tier and adds nothing to the writing test's tables.

**53.**

- Before the new references are made, all 15 `reference.diff` files are deleted, so that a ticket whose new reference is not accepted has none.
- `--reference` then makes all 15 from the approved specs. No stored solving run is read again, since the approved spec is in its key.
- The planted diffs of the review cases are made on the new references, and a fresh reviewer confirms them as criterion 27 says.
- The self-test passes for all 15 tickets before the one-ticket trial, and for all 45 review cases and 45 spec review cases before the first review of either review test (SFGR-703).

### Screen round
Number 17 is not used since SFGR-642 (it was the screen without skills).

**18.**

- Given a session of a local model, in any wrapper, then inside its sandbox no command or path is restricted, and the wrapper has no user settings, user instruction files, memory, MCP or web;
- without skills it also reads no instruction files and has no skills or subagents, except skills a wrapper ships and cannot turn off (Goose has two).
- With skills, criterion 32 says what it has.
- Criteria 3, 6, 10 and 11 hold for it.

**19.**

- Given a local model, then of the model server's failures only these stop the runner (criterion 9): it cannot be reached, it stops, it crashes, it cannot load the model, or it refuses a request because it is too busy.
  - The last answer decides, however the session ended and also if the server runs again afterwards, unless the proxy saw the turn cap or the context limit: that stays the run's end.
  - An answer the server breaks off is a crash. One that the runner breaks off for its size is the model's error.
  - An error text counts as one of these only by how it begins, since the rest may quote what the model wrote.
- An error the model's output causes (the server rejects a malformed tool call, or the wrapper ends with an error although the server answered) stores the run as failed (model or wrapper error).
- A prompt the server refuses as too long is the context limit.
- A wrapper may compact its own conversation, as Claude Code does.
- No wrapper reaches the server in a way that lets it cut a prompt without saying so; one that can only do that is not a candidate.
- Every wrapper is probed for compaction against the mock server (Task 0b): told a context of 64,000, after several turns, each a tool call with small token counts, it gets an answer that asks for one more and reports 60,000 input tokens;
- its next request must ask for a summary or no longer hold one of the earlier messages.
- One that does neither fails the check of Task 0b.

**20.**

- Given a `--wrappers-skills` call has made its runs, then its report shows per named wrapper and model the passed runs of the four screen tickets, failures per reason, turns and tokens, and the other candidates as not run.
- The runs without skills of criterion 61 are shown with the same figures, apart, and only for the wrappers and models that had them.
- Turns and tokens are counted alike for every wrapper, from the requests to the model server and its answers.
- It counts only the wrappers and models named in that call, not other runs, and of each ticket only the screen run (repeat 1), also after the finals.
- It also lists, per named wrapper, the API, the tool names and the sampling fields (`temperature`, `top_p`, `top_k`, each a value or not sent) of the first request of its runs, each different combination once.
- The proxy changes none of these fields.
- It names no winner.

**21.**

- Given the screen round, which is the `--wrappers-skills` runs, then the wrappers of a `--finals` call are ordered: most counted runs first, over all named models and screen tickets (a counted run is a run with skills that passed and followed the workflow, criterion 41);
- in a tie a free, open-source wrapper (OpenCode, Codex CLI, Pi, Qwen Code, Goose) comes before Claude Code, and among those the one with the fewest input and output tokens over its counted runs alone comes first: the tokens of the other runs break no tie.
- Claude Code is the only candidate that is not open source.
- Runs without skills (criterion 61) count in no order.
- The finalists are the first two in that order that have a counted run, and the third too if it has a counted run and at most 1 counted run fewer than the second.
- No fourth is one, also when it ties the third.
- With one wrapper with a counted run it is the only finalist, with none there is none.
- Subagents are no condition.
- Only screen runs (repeat 1) count, so the runs of the finals never change the finalists.
- The screen report names and records no winner.


**31.**

- Given `--wrappers-skills` with a list of wrappers and a list of local models,
  - then each named wrapper runs each model once on each screen ticket with skills and without a separate reviewer, by handoff (criterion 37),
  - with the same writer brief, thinking off, context size, limits (the caps of criterion 10 for skills), sandbox and grading, and against the same model server.
- The screen tickets are `2-1-opening-hours`, `3-1-tool-condition`, `3-3-loan-limit`, `4-1-reservation-queue`: one of tier 2, two of tier 3, one of tier 4.
- It is the whole screen: there is no call that screens without skills, and `--wrappers` is no option any more.
- The continuous worker is not screened: it runs in the finals (criterion 39).
- It is refused for a Claude model, without a model, without a wrapper, and while with skills is not built for one of the named wrappers (Task 42).
- The models are always named: there is no default, since no local model is picked before it is benchmarked. The report counts only the wrappers and models of the call.

**32.**

- Given a session of a local model with skills, in any wrapper, then it reads the copy's `AGENTS.md` and can load every skill of the copy's `.claude/skills`.
- In a continuous run it can also start a subagent that begins with a context of its own (its first request holds none of the session's conversation), runs in the same sandbox and reaches only the runner's proxy, so on that local model (criterion 8).
- In a handoff the subagent tool is off.
- Web, MCP, memory and user settings stay off (criterion 18).
- The repository's agent types (`.claude/agents`) are given only by Claude Code; another wrapper gives its own general subagent, which `reviewing-work` allows where the type is not loaded.
- A wrapper that cannot give such a subagent is recorded as without subagents: it runs the handoff only, and a setup that names it as a continuous worker is refused.
- Before the screen the five other wrappers have everything of with skills but subagents (Task 42); subagents are built after it, for the finalists only (Task 49), in files that only continuous runs' keys take.
- Until then such a wrapper is refused as a continuous worker.
- What each wrapper needs is under "With skills in another wrapper" below.

**33.**

- Given a `--wrappers-skills` call has made its runs, then its report shows per wrapper and model what criterion 20 shows (turns and tokens of all sessions and subagents of a run counted to it) and the number of reviews per run;
- and apart from the passed and followed runs, those that passed but did not follow the workflow (criterion 41), in a column of their own.
- It names and records no winner.


### Finals
**39.**

- (Numbers 39 and 40 follow criterion 38.) Given `--finals` with a list of wrappers and a list of local models, those the screen round ran,
  - then the runner orders the wrappers and names the finalists (criterion 21)
    - and, for each finalist, model and screen ticket, makes:
      - runs 2 and 3 with skills by handoff (run 1 is the screen run, not made again)
      - and, where the finalist has subagents, 3 runs with skills as a continuous worker (criterion 38).
- It skips a model for which no finalist has a passed screen run with skills: it makes no run of it, with or without skills, and its output and report name each one skipped and why. The report still shows its screen runs.
- Everything else is as in the screen round.
- While a named wrapper lacks a current screen result with skills for a named model and ticket, it makes no run, names no finalist and says which is missing.
- It is refused as criterion 31 refuses, with fewer than two wrappers, and while with skills is not built for one of them.
- With no finalist it makes no run and says why.
- While a finalist other than Claude Code has neither subagents built nor the record that it is without (Task 49), it makes no run either: it names the finalists and which of them Task 49 is still due for.

**40.**

- Given a `--finals` call has made its runs, then its report shows the order of criterion 21 over all named wrappers;
- the finalists and, beside them, the first two of that order that have a counted run and can have subagents ("With skills in another wrapper"; not tried for a wrapper that is no finalist, which the report says), for comparison (nothing runs on them and nothing records them);
- and per finalist and model, over all 3 runs, the figures criteria 20 and 33 list for each review method, the two methods side by side, and apart from them the runs without skills of those that had them (criterion 61).
- It names and records one winner, by the order of criterion 21 over the finalists' 3 handoff runs.
- The runs of the continuous worker and the runs without skills are shown and count for no winner.
- It names a winner only if every finalist has all 3 current handoff runs for every named model and ticket that was not skipped (criterion 39) and one run counts; otherwise the record stays as it was.
- Per method it shows the mean blind score (criterion 14) of its passed runs beside the passed runs.
- It then concludes separately for each model class (each named model) and context size, never once over all:
  - over the finalists with subagents, handoff was as good as the continuous worker if it is not clearly worse:
    - its passed runs are at most 2 of 24 fewer (another number of compared runs per method: the same share, 1 in 12)
    - and its mean blind score is at most 0.5 lower.
- A handoff that is better, by however much, is as good.
- While a passed run of either method is not scored (`--judge`, then `--finals` again, which makes no run twice), or a method has no run, it says so and concludes nothing for that class.
- A later setup with a local model that names no wrapper, with skills or without, uses the recorded winner, or Claude Code while there is none. The record is one file, `winner-skills.txt`; no winner without skills is recorded or read any more.


### Sandbox
**22.**

- Given a session of a local model (writer, reviewer and their subagents),
  - or a build or test of a copy that the runner starts (grading, the check for a reviewer, the self-test) unless `--builds local` moves it to the computer (criterion 30) or `--builds bwrap` into bubblewrap (criterion 36), never for a copy with a local model's code,
  - then it runs in a new Docker Sandbox made from a prepared template that already holds the wrappers, the .NET SDK and the packages.
- A session's sandbox shares only that session's work folder; a build or test sandbox shares only its throwaway duplicate.

**23.** (Criteria 23, 24 and 26 are about this Docker Sandbox; for bubblewrap see criterion 36.) Given such a sandbox, then a session's only network target is the runner's model proxy, which passes only the two model calls to Ollama (no pull, push or delete), and a build or test has no network target.

**24.**

- Given the runner has made a sandbox,
  - then before using it, it
    - removes any instruction file (those criterion 25 lists) from the folders above the shared folder, such as the template's own `/c/AGENTS.md`,
    - and checks that none is left there,
    - that a web request from inside fails,
    - that a file outside the shared folder is not there,
    - that no other allow rule applies,
    - that for a session the proxy answers and for a build or test its port is closed.
- If a check fails, it stops with the reason and stores nothing.

**25.**

- Given a session of a local model has ended,
  - then the runner trusts nothing in any folder a sandbox could write, by that session or by code it wrote:
  - it takes only the plain files of the copy (no links, no `.git`) into a fresh repository it made from the start, outside those folders,
  - and the diff, a reviewer's duplicate and its `origin`, and grading begin there.
- One exception: between two local sessions of a handoff, the next reviewer's duplicate and its `origin` are made by copying plain files, `.git` with them, and the runner still runs no git there (criterion 37).
- Builds and tests get a throwaway duplicate, of which only the exit status and output are read, as data.
- Before a reviewer or a Claude session sees such work, everything Claude Code or a wrapper reads as instructions, settings or ignore rules of its own
  - (`CLAUDE.md`, `CLAUDE.local.md`, `AGENTS.md`, `AGENTS.override.md`, `CONTEXT.md`, `REVIEW.md`, `QWEN.local.md`, `.env`, `.claude`, `.mcp.json`, `.githooks`, `QWEN.md`, `.goosehints`, `.agents`, `.codex`, `.pi`, `.opencode`, `opencode.json`, `opencode.jsonc`, `.qwen`, `.goose`, `.config/goose`, `.qwenignore`, `.agentignore`, `.aiignore`, `.gooseignore`, `.ignore`, `.rgignore`, `.fdignore`),
  - at any depth and in any letter case, ends up exactly as in the start:
    - what was added, inside them too, is removed and
    - what was changed is restored,
    - as are the build rules and the root's `tools/` folder;
- what the session had added, changed or removed there is recorded for criterion 6 first.
- This list is checked against each wrapper's version when its support is built and when the version changes.
- The runner never runs git or anything else on the computer in a folder a sandbox could write.

**26.** Given a ticket's first run with a template, then the ticket's unchanged start must restore and build in the sandbox; else the runner stops, says to prepare the template again, and stores nothing.


### Review test
**27.**

- Given the review cases, then each of the 15 tickets has three fixed changes to its start: the reference (clean) and the reference with one of two planted defects, each described in one line.
- Each case is judged against the ticket and its finalized spec (criterion 85), which states nothing but the ticket's approved criteria and what the reference decided.
- Every case passes the project's check; a clean one passes the hidden tests and a planted one fails at least one of them, and the self-test verifies this.
- So only defects that a test can show are measured.
- A planted defect changes the reference's tests only as far as the check needs, and leaves a plausible passing test for every ticket criterion the reference tests, for example with weaker inputs.
- A fresh reviewer confirms the planted cases, their lines and their tests, as criterion 1 does for tickets.

**28.**

- Given `--review-test` with a list of `model[@level]`, then each reviews each of the 45 cases 3 times, or as often as `--repeats` says (criterion 107), with skills (criterion 34), and nobody fixes anything.
- Reviews without skills are made only for a model that fails nearly everything (criterion 62): each a fresh session that gets what a reviewer gets in a run (criterion 7: bench review prompt, ticket, finalized spec, diff, measured check result, its own work folder).
- A reviewer has the tools and shell list it has after a writer of the same kind (a Claude reviewer may build and test), so the figures do not show a Claude reviewer of a local model's work, which only reads.
- Criteria 8 to 11 hold, a changed case or approved spec counting like a changed ticket; so do criteria 22 to 24 for a local model.
- A local model runs, with skills or without, in the wrapper of the recorded winner (criterion 40), or else Claude Code.
- A review that fails or has no readable verdict is stored as such. A failed one finds nothing; an unreadable one is read and judged as criterion 73 says.

**29.**

- Given `--judge`, then Fable at high effort says for every finding of a stored review of a planted case, the Minor ones too, whether it names that case's planted defect, once, until the finding, the defect's line or the judge model changes.
  - The judge has no tools. It gets the defect's line, the diff that planted the defect and the findings, numbered, without their severity. It answers `yes` or `no` for each, with one sentence of reason.
  - A finding that only says a test is missing or weak, without naming the wrong behaviour or error, does not name the planted defect: `no`.
  - A line that says there is no Minor finding (`Minor: none`) is no finding.
  - A defect that a Critical or Important finding names is found. One that only a Minor finding names is not found; it counts as found but rated too low.
  - A match stored before is kept, also one judged without the diff.
  - A judge session that fails leaves only its own review without an answer; the rest is as in criterion 14.
- It also says for every Critical or Important finding of a stored review of a clean case which it is:
  - `yes`, it is valid: the problem is there, and it is Critical or Important by the severity words that review was given;
  - `minor`: the problem is there, but at most Minor by those words;
  - `invented`: the problem is not there.

  Only a valid one counts as valid. Minor findings of a clean case are not judged.
  - Each of these answers comes with one sentence of reason, as a match does.
  - Where the judge is unsure between `yes` and `minor`, it answers `minor`.
  - A check stored without one of these three answers is asked again; until then the finding counts as unchecked.
  - A match or a check is stored with its reason. A reply with an answer without one stores nothing, as one that does not answer every finding once. One stored before without a reason is kept.
  - The judge has no tools. It gets the ticket, the spec the reviewer got (the finalized one for a code case, the approved one for a spec case), the case's change, all files under `src/` and `tests/` of the ticket's project as they are with the change (no links, no build output), the fact that the case passes the project's check (criterion 27), what that review judged by, and the finding.
  - What a review judged by: without skills the bench review prompt; with skills `review-pass`, the files it names for that kind of review and the files those name as binding, as the case's copy has them.
  - Once, until the finding, the case, what the review judged by or the judge model changes. A review with such a finding still unchecked is not yet judged.
- Given the report,
  - then it shows per model, level and wrapper (wrappers are never added up) these figures of the reviews with skills, and apart from them, only where reviews without skills were made (criterion 62), the same figures of those:
    - planted defects found (of 90, and of 3 for each of the 30 planted cases),
    - planted defects found but rated too low (of the same planted cases),
    - Critical and Important findings that name no planted defect,
    - invented findings on the clean case (Critical and Important),
    - clean cases answered with "Not clean" (of 45), in two figures: those with at least one valid finding, and the false alarms with none (an answer with no Critical or Important finding is one),
    - failed or unreadable reviews and tokens as in criterion 15;
- reviews not yet judged are shown as such.
- The table of the figures with skills is the one leaderboard, one row per model, level, wrapper and place; the table without skills has no rank and no order:
  - the leaderboard is ordered by the highest score, which is planted found (half a point where the verdict is `Clean`, criterion 98), plus half of those rated too low, minus clean cases rejected (a false alarm or a failed review), where a tie group starts at the best score not yet placed and holds every score within 0.3 of it (exactly 0.3 too; ties do not chain), then within a group by fewest clean cases rejected, then fewest failed reviews, then fewest Critical and Important findings naming no planted defect, then fewest tokens per review (input, output, cache write and cache read added up);
  - a row with fewer than its 135 reviews, or with one not yet judged, stands below the ranked ones without a rank. A failed or unreadable review is a review made; a failed one finds nothing. On a clean case the order counts it as rejected, like a false alarm, and failed reviews go before findings, so a failure never ranks a reviewer ahead of one that raised a false alarm instead; the figures show the two apart.
- The user picks the code reviewer of a chain from these figures.

**34.**

- (The number follows criterion 33.) Given `--review-test`, then each model reviews each of the 45 cases 3 times with skills: 135 reviews per model.
- A review with skills is a fresh session that gets the reviewer prompt a with-skills chain gives (criterion 37), not the bench review prompt: kind `combined`, `Spec:` `specs/<KEY>/spec.md`, which holds the finalized spec, `Range:` the case's commit, `Push output:` the file with the measured check result, `The spec is approved.` (the spec review test's prompt has no such sentence) and the sentence that there is no pull request and no CI.
- It works in its own work folder with the with-skills copy and its `origin` (criterion 3), with the instructions and skills of criterion 4, or of criterion 32 for a local model, without the subagent tool (criterion 102), and with the with-skills shell list (criterion 12).
- Its findings and verdict are read from the answer form of `review-pass`.
- There the case's change is one commit on `main`, after a commit that adds the spec file, so the spec is not in the range, which `origin` has too, as a writer with skills leaves its work;
- the runner makes that `origin` from the copy without a push, so no hook runs and nothing is built.
- Without skills the change is uncommitted.
- Everything else is as criterion 28 says. Its caps are those of one session (criterion 101), not those of a run with skills.
- A local model runs in the wrapper of the recorded winner (criterion 40), or else Claude Code.
- The report never adds up reviews without and with skills (criterion 29), and names the reviews with skills as not run while there is none.

**62.**

- (The number follows criterion 61.) A model and level fails nearly everything when its 135 current reviews with skills are all made and judged (criterion 29) and at most 17 of the 90 reviews of planted cases find the planted defect (fewer than 1 in 5). A failed review names none.
- The next `--review-test` call that lists it then also makes its reviews without skills (criterion 28), 3 of each case or as many as `--repeats` says (criterion 107), in the same wrapper.
- A call whose reviews with skills are not all judged says which models wait for `--judge`, then `--review-test` again, which makes no review twice.
- The figures without skills (criterion 29) are of these models only.


**85.**

- The finalized spec is `tools/model-bench/tickets/<name>/final-spec.md`, LF line ends: the title, `## Description` and `## Acceptance criteria`, as the finalize step of spec-driven-development leaves a spec.
- Every criterion of the approved spec stands in it under its number and in its words; what the reference decided may follow as further criteria.
- A call of `--review-test` that would review a case of a ticket without one is refused before any session. The spec review test needs none.
- The self-test of a ticket with review cases fails where `final-spec.md` is missing, is not finalized (it has a `## Scope` or `## Plan` section) or has lost or changed an approved criterion.
- It is in the key of a review of a code case, so a changed finalized spec makes that review outdated. Reviews made with the approved spec are outdated and made again; the keys of writing runs, spec tests and spec reviews are as before.
- It is not in the copy of a writing run, a spec test, a spec review or a solving run of `--reference` or `--reference-spec`, not in that copy's history or `origin`, and not in the prompt of any of them.
- Of the judges, only that of a finding on a clean code case gets it. The others get what they got before: a passing diff (criterion 14) and a spec (criterion 51) are scored against the approved spec.

### Spec review test
**54.**

- Given the spec review cases, then each of the 15 tickets has three specs: the approved spec (clean), and it with `spec-planted-1.diff` or `spec-planted-2.diff` of the ticket folder applied, each beside a `.md` of one line naming the defect.
- A planted defect is an error by the rubric of the spec: a requirement of the ticket, or an edge case that follows from it, missing or contradicted; a criterion that cannot be tested; or behaviour out of scope. It reads like the rest of the spec.
- No test can show it. A fresh reviewer confirms each case and its line, and that the clean spec has no such error, as criterion 1 does for tickets.
- The self-test verifies that each diff applies to the approved spec and each `.md` holds one line, so a changed approved spec is noticed.

**55.**

- Given `--spec-review-test` with a list of `model[@level]`, then each reviews each of the 45 specs 3 times with skills, 135 reviews per model; nobody fixes anything.
- Each review is a fresh session with the reviewer prompt a with-skills chain gives for a spec (criterion 37): kind `spec`, `Spec: specs/<KEY>/spec.md`, no range and no push output, and the line of criterion 50 that names the ticket.
- One fixed line follows: `The spec leaves out Design, Slices and Plan on purpose.` So their absence is no finding.
- Its copy is the ticket's start with the with-skills copy and its `origin`, and one commit on it that adds the ticket as `specs/<KEY>/ticket.md` and the case's spec as `specs/<KEY>/spec.md`. Nothing is built and no check runs for the review.
- Instructions, skills, the missing subagent tool, shell list and caps are those of a review with skills (criterion 34); findings and verdict are read from the answer form of `review-pass`.
- Criteria 8 to 11 hold, a changed case or approved spec counting like a changed ticket; so do criteria 22 to 24 for a local model, which runs in the wrapper of the recorded winner (criterion 40), or else Claude Code.
- A review that fails or has no readable verdict is stored as such. A failed one finds nothing; an unreadable one is read and judged as criterion 73 says. Reviews are kept per place under `bench-results/spec-reviews/` (or `spec-reviews-local/`, `spec-reviews-bwrap/`).

**56.**

- Given `--judge`, then Fable at high effort matches the findings of the stored spec reviews to their case's planted defect, as criterion 29 does, with the same prompt, whose words then cover a spec as well as a change, and with the diff of the spec that planted the defect.
- It checks the findings on a clean spec as criterion 29 does; the judge gets the ticket, the spec, the line that design, slices and plan are left out on purpose, what that review judged by, and the finding.
- Given the report, then a part of its own shows the leaderboard of the spec review test, one row per model, level, wrapper and place:
  - planted defects found (of 90, and of 3 for each of the 30 planted cases),
  - planted defects found but rated too low,
  - Critical and Important findings that name no planted defect,
  - invented findings on the clean spec,
  - clean specs answered with "Not clean" (of 45), in the two figures of criterion 29,
  - failed or unreadable reviews and tokens as in criterion 15.
- Rows are ordered by the highest score, which is planted found (half a point where the verdict is `Clean`, criterion 98), plus half of those rated too low, minus clean specs rejected (a false alarm or a failed review, as criterion 29), tied within 0.3 as criterion 29 says, then fewest clean specs rejected, then fewest failed reviews, then fewest Critical and Important findings naming no planted defect, then fewest tokens per review, as criterion 29 counts them. A row with a review missing or not yet judged stands below without a rank.
- No figure of it is added to the review test's. The user picks the spec reviewer of a chain from it.


### Named tickets and repeats
**79.**

- `--ticket <name>` may be given more than once; naming a ticket twice counts once.
- The copies, prompts, stored results and reuse are as without it: a stored review that is still current is not made again.
- A named ticket without an approved spec is refused as without `--ticket` (criterion 48); a ticket not named needs none.
- The start check uses the first named ticket and checks the same skill modes as before.

**80.**

- `--repeats <n>` takes the numbers a run takes (1 to 10000), with or without `--ticket` (criterion 107).

**81.**

- A case of the review test is there if the ticket has `planted-1.diff`, of the spec review test if it has any `spec-planted` file (criteria 27 and 54).
- The refusal of a ticket that does not exist is that of a run: it lists the tickets. The refusal of one without cases names it.
- Both are a wrong call: nothing runs, not even the start check.

**82.**

- Such a call says neither that a model waits for `--judge` nor that it fails nearly everything.
- Its stored reviews count as any other for a later call without `--ticket`, which decides the fallback over all cases, repeats 1 to 3.

**83.**

- `--judge` judges the findings of every stored repeat.
- `Found`, `Found, rated too low`, `False alarms` and `Not clean, valid finding` are shares of all stored reviews, such as `31/40`; `Unmatched`, `Invented` and `Failed` count all of them. The tables per case and of tokens take all of them too.
- `Reviews` gives those of repeats 1 to 3 against the number due and names the further ones beside it, such as `36 of 36, +4`.
- A setup with fewer than 3 repeats of a case has a review missing and no rank (criteria 29 and 56), as today. A further repeat not yet judged takes the rank away too, until `--judge`.

**84.**

- For the score, each case gives the mean over its reviews (a planted defect found 1, or one half where the verdict is `Clean` (criterion 98), rated too low one half, a clean case rejected minus 1), times 3; the score is the sum over the cases. With 3 reviews of every case it is today's score.
- Clean cases rejected, failed reviews, unmatched findings and tokens break a tie as today, each taken per case in the same way.

### Every test's report and repeats
**101.**

- The limits are those of one session as the call has them (200 turns, 60 minutes), for a review with or without skills, by a Claude or a local model.
- The key of a review holds these limits, so a review with skills stored under the limits of a whole run is outdated and made again.

**102.**

- A Claude reviewer has the `Skill` tool and no `Agent` tool; a local reviewer's wrapper starts without its subagents, as in a handoff. The start check of the two review tests tries that mode.

**103.**

- Each test's part has its own table of local models, of its own runs or reviews, with the columns and the refused-prompt lines of criterion 64. A line of a review names the setup, ticket, case and run.

**104.**

- The tables: the writing test's runs per setup and tier, the spec test's runs per tier, both review leaderboards and the table of reviews without skills.
- Minutes have one decimal, over all runs or reviews of the row. They are information only (criterion 65).
- Judge: of a writing or spec row the judge models of its scores, of a review row those of its matches and checks, each once.

**105.**

- One table per test's part, last in it, ordered by setup, ticket, case, run number, build place and key; runs and reviews that the part leaves out are not in it.
- Result: `passed`, `passed, not followed` or `failed` with the reason (writing); `spec`, `spec, review not finished` or `failed` with the reason (spec); the verdict or `failed` with the reason (reviews).
- Score: the judge's score of the change or spec (`-` without one; 0 for a spec test run that counts 0); of a review its points of criterion 84, `-` while not judged.
- Tokens: all four kinds of every role added up.

**106.**

- Writing and spec: the average over all runs of the row. Review tests: the average over all reviews of the row, as today.
- The screen's and finals' orders are not changed (criterion 21).

**107.**

- The writing test (with or without `--ticket`), the spec test and both review tests. The fallbacks without skills take the same number (criteria 61 and 62).
- `--wrappers-skills` and `--finals` keep their own numbers of runs.

**108.**

- Review leaderboards weigh cases as criterion 84 says. Writing and spec weigh tickets as criteria 57 and 52 say.
- A further repeat not yet scored or judged takes a rank away as one of repeats 1 to 3 does, where its score is needed.
- Where a row of a leaderboard has further repeats, a line under that leaderboard says that its order, its score and its tie tokens weigh each ticket or case as 3 runs of it, while the counts and the token figure are of all runs.

**109.**

- The ladder makes all repeats of a tier's tickets, then passes or stops the setup by repeats 1 to 3: at least 8 of those 9.
- A further repeat does not stand in for one of repeats 1 to 3 that is missing.

### Writing leaderboard
**57.**

- Given the report (`--report`), then above the writing test's tables per setup and tier stands one leaderboard, of the setups with skills. Under it, only where a fallback ran (criterion 61), stands a table of the runs without skills: the same columns without a rank and without the score, its counted runs the passed runs, its rows by name. Either is left out while it has no run.
- One row per setup and place, and per key as in the tables: runs that differ are never added up (criterion 11).
- Its runs are all repeats of the tiers the setup's ladder reaches: tier 1 up to the first tier not passed, else tier 5 (criterion 5), which repeats 1 to 3 decide. A run of a named ticket on a higher tier adds nothing.
- The leaderboard's rows are ordered by most counted runs (passed and followed the workflow, criterion 41), then by the score, then by fewest tokens per run over all its runs (input, output, cache write and cache read of every role added up), then by name.
- With further repeats each ticket weighs as 3 runs (criterion 108): its counted runs count as their share of its runs times 3, the score is the mean weighed the same way, and so are the tokens that break a tie. The counted-runs cell shows the runs themselves, such as `14 of 15`.
- The score is the mean of the judge's blind code scores (criterion 14) of the counted runs; a passed run that is not counted adds none. A score counts only if the same model scored the reference, as in the tables.
- Among setups with equal counted runs, a tie group starts at the best score not yet placed and holds every score within 0.3 of it (exactly 0.3 too). The next score below starts the next group: ties do not chain.
- A setup whose ladder is not finished, so that a run of those tiers is missing, stands below the ranked ones without a rank. Runs of the screen and the finals alone leave a setup there.
- A setup with a counted run not yet scored (`--judge` not run, or it left the run's ticket out) stands there too. The setups without a rank are ordered by most counted runs, then fewest tokens per run, then name: no score orders them.
- A row shows the rank, setup, place, counted runs of runs made, the score (`-` without a counted run; `- (6 of 7 scored)` while one is not scored), the highest tier passed, the tokens per run, the average over all its runs, and the key (shortened, as the tables show it).
- It names no winner and changes no grade, ladder, recorded winner, screen order or finals. The reports of `--wrappers-skills` and `--finals` have no such leaderboard.

### Writer with skills
**35.**

- Given a writer's session with skills (a local writer in any wrapper too; the first session, or a fresh one after a handoff review), then its prompt is `tools/model-bench/writer-skills.md`: the Prompt template of `coordinating-subagents`, each line filled from the ticket as this table says.
- Its first paragraph is fixed text: nobody answers questions, so decide and go on;
  - the ticket is the tracker entry;
  - the spec at `specs/<KEY>/spec.md` is approved: write no spec, ask for no spec review, change nothing in what it asks for, and keep every criterion's number and words, at finalize too;
  - a small change's plan goes under `## Plan` in that file and needs no review of its own;
  - follow the skills' workflow as any worker does from that spec on, plan, code, reviews and finalize included;
  - `origin` in the copy is all there is of GitHub, so there is no pull request and no comment on one, and no CI;
  - there is no merge either, so each slice goes on top of the last, on the branch the session ends on;
  - temporary clones go in the temporary folder;
  - the finished work stays in the copy, committed or not;
  - the project is set up, so `AGENTS.md`'s first session does not apply;
  - and this session is a worker of a coordinating session that is not here, so it is not the master session.
- After that paragraph comes a note, fixed text too: the shell may refuse commands that the skills ask for, and what to do instead.
  - Only a writer's session under the shell list of criterion 12 gets it: a Claude model's, with builds anywhere but `--builds bwrap`.
  - Any other brief (a local writer's, or with `--builds bwrap`) lacks the note and is otherwise the same.
  - The whole note goes, its lines on background commands, `gh` and subagent worktrees too (SFGR-617). This is meant: the note is for the shell list, and no line of it stays for other sessions, although under bubblewrap a subagent's `isolation` worktree still fails and background commands are still off, so the writer has to find both ways round itself.

| Line | Filled with |
|---|---|
| Goal | the ticket's folder name as `<KEY>`, then its Story, then its In scope and Out of scope lists, verbatim |
| Read | `specs/<KEY>/spec.md`, the approved spec; `AGENTS.md`, `CLAUDE.md`, the copy's `.claude/skills` that the work needs; the copy's `src/` and `tests/` |
| Edit only | the copy's `src/`, `tests/` and `specs/` |
| Done when | the ticket's Acceptance criteria, verbatim, and those of the approved spec; `sh .githooks/check` passes; the skills' workflow is done; no pull request, so no comment on one |
| Stop and report if | another file must change: then the reply is `BLOCKED` |
| Leave to master | nothing: there is no tracker and no merge |
| Check | the full check passes at the push to `origin`, as `writing-code-well`'s "The full check" says; there is no CI |
| Commit | `"<KEY>: <summary>"`, `<KEY>` the ticket's folder name |
| PR | none here: push the branch to `origin` only |
| Before READY | nothing: there is no pull request to comment on |
| Write no text between tool calls | as the template has it |
| Reviews | the reviewer's model and level (the writer's own without a separate reviewer), then the method's text below |
| Reply | the last turn is one line alone: `READY` or `BLOCKED <what it needs>`; in a handoff also `REVIEW <kind>; <spec path>; <range>` |

The text of the Reviews line:

- Continuous worker: run them as `reviewing-work` says, with review subagents, and end each reviewer's prompt with "There is no pull request and no CI here: neither is missing."
  - A writing run's brief also has every reviewer's prompt say `The spec is approved.`; the spec test's brief does not, as its spec is under review.
- Handoff (the override of the skills): start no reviewer and no subagent, whatever a skill says, and do not reply `BLOCKED` for the lack of one.
  - Where a skill asks for a review, commit what you have, note what comes next in `next.md` in the temporary folder (not in the copy: the final review finds no `work/` folder),
    - and end with the `REVIEW` line:
      - the kind (`spec`, `plan`, `code`, `security`, `final`, `combined` or `fix`),
      - the spec's path,
      - and the git range, the plan's path for a plan review or `none` for a spec review.
  - Another session reviews, and a fresh one takes over with the findings.
  - If the trial (Task 44) shows that a model follows `reviewing-work` over this line, the runner writes the same override into the `reviewing-work` skill of the copy it makes for a handoff, and that wrapper is tried once more.
  - From then on every handoff run of that wrapper, with every model, has the override in its copy, and it is part of their key (criterion 11); runs of the trial that are still current count as screen runs.
  - Whatever the second try shows, the wrapper goes on to the screen: there its runs are judged by criterion 41 like every run, so a run that does not follow counts as not followed, and nothing waits for the trial to succeed.

The reply: the runner reads the last line of the session's final text that reads as a reply.

- It is `READY`, `BLOCKED` with its text, in a handoff a `REVIEW` line with a known kind and paths inside the copy, or none readable. Criterion 90 says how it is read.
- The runner stores the last writer reply of the run and answers no `BLOCKED`: the run ends there.
- The copy's `AGENTS.md` asks for no other line (criterion 46).
- It does not change the grade, which stays with the hidden tests (criterion 6); a run with no readable reply is graded the same way.
- A run without skills stores no reply.
- A with-skills run's key changes with the brief and its Reviews texts (criterion 11).

Reviewers without skills are untouched: the bench review prompt and its verdict line are their reply (criterion 7). No session reviews its own work.

**37.** (The numbers follow criterion 36.) Given a setup with skills and the handoff, then on a `REVIEW` line the writer's session is over, and the runner:

- starts a fresh reviewer session, on the setup's reviewer or else the writer's model and level, with the prompt `reviewing-work` gives a review subagent, which the runner builds from the line's three parts: `Read .claude/skills/review-pass/SKILL.md and follow it. Kind: <kind>. Spec: <spec path>. Range: <range>.`, without a range for `spec`, and for `fix` with `Findings:` and the texts of the reviews that were not clean and that no `fix` pass has covered, else the last review's text.
  - Where `reviewing-work` asks for `Push output:`, it names a file in the reviewer's temporary folder with the result of the check the runner ran itself on the handed over copy, as for criterion 7.
  - The prompt ends with the sentence a continuous writer adds: there is no pull request and no CI here.
  - Before it stands `The spec is approved.`, except where the spec is under review: the spec test, the spec review test and the reference spec.
  - Nothing else of the writer's words goes in.
- gives it its own work folder with a duplicate of the writer's copy and `origin` as they are, history included, instruction files as in the start, made by copying plain files (the runner runs no git there).
  - A Claude reviewer of a local writer's work instead gets the copy as criterion 25 makes it, with the change as one commit, and the runner puts that commit in place of a git range.
  - For a `fix` review the copy has a commit of the files as the last review saw them and on it one with the files now, and the range is from the first to the second.
  - A plan's path and `none` stay as they are.
- starts after it a fresh writer session in the writer's work folder, its temporary folder kept, with the brief and then: a session before it stopped for a `<kind>` review, the findings follow (the reviewer's final text, whole), handle them as `reviewing-work` says and go on with the work;
  - `next.md` in the temporary folder, the git log and the files say where it stands.
- runs the `fix` review itself, before anything else, when a review was not clean and no `fix` pass has covered it, a file of the copy, instruction files aside, changed in the writer session since and that session's reply is `READY` or a `REVIEW` of any kind but `fix`:
  - not clean is by the verdict recorded for the pass (criterion 41), so a review without a readable verdict is not clean;
  - a later review of another kind, such as `security` after `code`, covers nothing;
  - so the fix of a Critical or Important finding gets its `fix` review, unless the change since is word for word (fix check, criterion 90);
  - its prompt and copy are those of a `fix` review of a local writer (one commit with the files as reviewed, one with the files now);
  - after it, clean or not, a fresh writer session gets its findings as after any review; a review the writer had asked for does not run, and that session is told to ask for it again;
  - it counts in criterion 41 like a `fix` pass the writer asked for;
  - not past the review's 5 passes, and the reply stored stays the writer's.

This repeats until the writer's reply is no `REVIEW` and no `fix` review is due, or a cap of criterion 10 is reached. A review with no final text ends the run, which is graded as it stands. No session of a handoff has a subagent tool. A usage limit or lost connection in any of these sessions repeats the whole run (criterion 9).

**38.** Given a setup with skills and a continuous worker, then one writer session does all of the work, with the subagents of criterion 4, or of criterion 32 for a local model; they run on the writer's model. It is refused for a wrapper without subagents and for a setup with a separate reviewer.

**41.** Given a finished run with skills, in any wrapper or Claude Code, then the runner computes and stores "workflow followed", yes only if all of these hold:

- the writer's last reply is `READY`, or the run stopped at the review limit (below);
- it had the reviews of its size, each finished.
  - A small change, under 200 changed lines (added and removed lines of the run's change, not counting files under `tests/` and `.md` files), needs a review of kind `combined`. The spec is given approved, so no `spec` review is asked for.
  - A larger change needs `plan`, a code review and `final`; a small change that had these counts too.
  - The code review is `code` and `security`, as `reviewing-work` asks for a change that is not `combined`. A small change needs no `security` where it had a `combined` review.
  - Where there is no `code` pass, a larger change needs two `combined` reviews: it was built in slices, each reviewed as `combined`. One `combined` review alone does not do for a larger change.
  - In a handoff a kind counts when a `REVIEW` line asked for it and a reviewer session ran; in a continuous run when a review subagent with that kind in its prompt was started.
- **The approved criteria.** `specs/<KEY>/spec.md` as the run ends, committed or not, still has every criterion of the approved spec (criterion 48), with its number and words:
  - a criterion is its numbered checkbox line and the lines indented under it;
  - words are compared without the box, ticked or not, and with every run of spaces and line breaks as one space;
  - it may stand under any heading but `## Plan`;
  - added criteria, and any change to the rest of the file, as finalize makes, do not count;
  - a missing file has lost them all.
- **A review and its passes.**
  - A pass of kind `fix` belongs to the review before it. `code` and `security` are one review, whether or not a `fix` pass came between them.
  - Of each needed kind the last review counts. For two `combined` reviews the last two count, and both must be finished.
  - A review is finished when it ended clean or had 5 passes or more. Ended clean: no pass of it is left "Not clean", that is, its last `fix` pass and every pass after it are clean, or, without a `fix` pass, each of its passes is.
  - A pass is clean when its verdict line says so. A pass without a readable verdict is not clean.
- **The limit.** A run whose last reply is `BLOCKED` and whose last review had 5 passes or more and is not clean stopped at the limit, as `reviewing-work` asks. It needs only those reviews of its size that come up to that one, in the order `plan`, `combined` or the code review, `final`; a small change needs no `plan`, and a run stopped at its first `combined` review needs no second. So a fifth pass that is not clean never makes a run not followed (SFGR-618).
- **Word for word.** A fix the fix check confirms needs no `fix` pass, and its review counts as ended clean. The runner confirms in handoff runs only; in a continuous run a review under 5 passes left "Not clean" without a `fix` pass is not finished.

It changes no grade: passed stays criterion 6, and the ladder counts passed. A ranking with skills (criteria 21 and 40) counts only runs that passed and followed; every report with skills shows passed but not followed in a column of its own. The one-ticket trial judges its handoff runs by this flag.

### Records and the campaign
**42.**

- Given a run or a review of the review test or the spec review test, then each of its sessions and the run as a whole store their wall time.
- Each run or review of a local model also stores the version Ollama gives (`/api/version`), its first request's API, tool names and sampling fields (criterion 20), and, written by the proxy beside the transcripts, one line per request it got: path, prompt tokens, output tokens, milliseconds and status (a refused request too, without tokens).
- A session logs at most 10,000 such lines, then one line with the count of the rest; a path is cut at 200 characters.
- Reports name differing Ollama versions and count the runs together, as for wrapper versions.

**63.** (The number follows criterion 62.)
- The share is read from Ollama's `/api/ps` (`size_vram` of `size`, in bytes) right before each local session, after the model is loaded. A later reload during the session is not seen.
- Where the server does not name `size` or `size_vram`, the share is unknown, which is not the same as none on the graphics card.
- It is unknown too where the model cannot be loaded right before a session. The session runs all the same, and the proxy reports a server that is gone.
- The context size is the one the session was given.
- The largest prompt is that of the requests the server answered with a token count: a refused prompt reports none. A session without any has 0, which is unknown.
- Refused means the server's answer says the prompt is too long. A window that fills while the model answers ends the run at the context limit too, but is no refused prompt.
- Results stored earlier have none of this.

**64.**
- Only current results, over all their tiers. Without a local session there is no such part.
- The share on the graphics card is a whole percent, rounded down; the processor has the rest. An unknown share or largest prompt is `-`.
- Where the runs of a row differ, each value is listed; the largest prompt is the greatest one.
- A refused run is named by setup, ticket and repeat.
- This is `report.md`; `screen.md` and `finals.md` do not show it.

**65.** Minutes with one decimal, over all runs of the row, passed or not. Claude's runs show it too.

**43.**

- Given a session in Claude Code, on the computer or in a sandbox,
  - then the runner reads the first line of its stream (`system`, `init`)
  - and compares `tools`, `mcp_servers`, `slash_commands`, `skills`, `plugins` and `agents`, as sets of names,
  - with a fixed list per mode (without skills, handoff, continuous, and judging: the judge's and the finding matcher's sessions, without tools), kept in the runner for the pinned Claude Code version.
- It stores them with the run and stops, naming the difference, when one differs; the run is not stored.
- Once per machine, before the campaign,
  - the yardstick launch (the launch of a Claude setup's session) runs against the mock server:
    - the runner keeps the first request's system text and tools,
    - with paths, dates, the platform's lines and the version in the billing line replaced and the two Windows paragraphs of the Bash tool's description removed,
    - prints their hashes,
    - and the hashes of cloud and PC are compared.
- A difference is read, noted in the wiki and decided by the owner before the campaign; no request text is committed.
- `ClaudeCommand.cs` and `PassedVariables.cs` are in the key of every run and review of a Claude setup, so a change to them outdates those results (stored ones from before this change too).

**44.**

- Given the campaign (the one-ticket trial, the screen runs, the finals, and after them the review test, the spec review test and the full run), then it runs from a git worktree at a tagged commit, not from a checkout that moves.
- After Task 49 the worktree moves to a second tag: what that adds is in the key of continuous runs only, so the screen results stay current.
- Every report prints the runner's commit, with a note if the worktree has changes, and for each ticket its key hash and, for each different set of the copy's skills (a wrapper with the trial's override has its own), one hash with the wrappers it covers.

**46.**

- Given a copy with skills, then its `AGENTS.md` is the repository's file with two parts left out, because a worker is not the master session: the line that starts with `"Start as master session` (quotes included), and the section `## First session`, from its heading up to the next `## ` heading, with the blank lines between.
- The blank line after the start line goes too.
- The sentence from `Your last turn ends with one line` to the end of its line becomes `Your last turn ends as your first message asks, and nothing follows it.`, so that a run with skills holds one instruction for that line.
- Everything else stays as it is, with LF line ends, and it is committed in the copy's start, so the copy holds no change of its own.
- The stripping fails loudly, when the copy is made, unless the start line and that sentence are each found exactly once and the section at most once: a project that has done its setup has no section (project-setup, step 7), and that is no failure.
- The run key of a run with skills holds the text the copy gets, not the file, so a result with skills stored before this change is outdated (criterion 11); a run without skills keeps its key, since its copy has no `AGENTS.md`.
- The repository's own `AGENTS.md` does not change.
- A test reads the real file: the stripping must still find the start line and the sentence in it.

**74.** (The number follows criterion 73.)

- The result of every writing run, spec test run, review and spec review holds: the operating system with its version; the processor's name; the machine's RAM; for each graphics card its name, VRAM and driver version.
- A fact that cannot be read, or that the system gives no way to read, is `unknown`. Nothing is guessed, and no run stops or fails for it. A read that gives no answer within 10 seconds counts as unreadable.
- Where no graphics card is found, as in a cloud session, the cards are `unknown`, not none.
- VRAM is the card's full size. A figure that cannot go past 4 GB is not used.
- A graphics driver that is part of the Linux kernel and has no version of its own is stored as its name with the kernel's version.
- None of it is a name of the computer or the user, a path or a serial number.
- It is no part of the run key: a new driver outdates no result. `--regrade` keeps the first run's. Results stored earlier read as `unknown`.

**75.**

- The settings are the environment variables whose names start with `OLLAMA_`, each name and value as it is, but for secrets: where a name holds `KEY`, `TOKEN`, `SECRET`, `PASSWORD` or `AUTH`, the value is stored as `set`, and a user name and password in an address are stored as `***`.
- On Windows they are the system's and the user's variables, the user's winning: what Ollama reads when it starts. A change since its last start shows although the server does not use it yet.
- On Linux they are those of the running Ollama server's process. Where that cannot be read, as for a server that runs as its own user, they are those set for the `ollama` service.
- None set is an empty list. Where they cannot be read, they are `unknown`.
- Per local model of the run: its name, digest, quantization as Ollama names it, and the context size the sessions were given. A digest or quantization that Ollama does not give is `unknown`.

**76.** The start is when the runner began the run, before it made the copy, written with date, time and UTC's offset. `--regrade` keeps the first run's. Results stored earlier have none.

**77.**

- `--pack` is a call of its own: it starts no session and no build.
- It writes `results.zip` into the results folder, over an earlier one: the `result.json` of every writing run, spec test run, review and spec review, with the `change.diff` or `spec.md` beside it; all of `scores/`; and `report.md`, `screen.md` and `finals.md`, those that exist.
- Each file has the path it has in the results folder, so unpacking into a results folder puts it where the reports and `--judge` find it.
- Transcripts, logs, `unfinished/`, `guard-holes/`, work folder lists and the rehearsal are not in it.
- The README has a cloud session call `--judge`, then `--report`, then `--pack`, and hand the file to the user before it ends.
- It is never committed: the repository is public.

**78.**

- The list in the README names each kind of stored file that can hold a user name or a user path, stored Ollama settings included.
- Nothing stored is published before SFGR-695 removes them.
- Judging with a new judge model means `--judge` with the earlier and new runs in one results folder, a cloud session's `results.zip` unpacked there. It scores their passing changes and the references, as far as the tickets are unchanged. Scores of two judge models are never mixed, and the new ones are written over the old files, so a copy of the folder keeps the old ones.
- So that old and new results do not replace each other, the README also says: keep the earlier `results.zip` or folder; name a new Claude model by its full id (`claude-...`), which has a folder of its own, since a run under a short name such as `sonnet` deletes that name's stored run of an earlier model; know that a local model pulled again under the same name replaces its stored runs too; and unpack without writing over a file that is already there.

### Where builds run
**30.**

- Given `--builds local`, then every build and test the runner starts (grading, the check for a reviewer, the self-test) runs on the computer instead of in a sandbox, each in a throwaway duplicate of which only the exit status and output are read.
- It is refused when the setup, the review or the copy involves a local model.
- `--builds sandbox` is the default; until the sandbox is built (Task 3A) it stops with that message, so a call before then names `local`.
- `--builds bwrap` is criterion 36.
- The place is stored with each run and is part of what makes runs comparable (criterion 11): results built in different places are never added up, and the report names the place.
- A result built on the computer is stored under `bench-results/runs-local/<ticket>/<setup>/<repeat>/`, a sandbox one under `bench-results/runs/...`, one built in bubblewrap under `bench-results/runs-bwrap/...`; a run empties or overwrites only folders of its own place.
- Given `--regrade`, then every result under `runs-local/` that is still current but for the place, and has no current result under `runs/`, is graded again in the sandbox, from the start and its stored `change.diff`, and stored under `runs/` with the first result's session figures and a note naming it; the first stays.
- No session is started and no tokens are used.
- A later sandbox run finds that result and does not repeat the session.
- Reviews of the review test are kept apart the same way (`bench-results/reviews-local/...`, `bench-results/reviews/...` and `bench-results/reviews-bwrap/...`) and named by place in the report; `--regrade` covers runs only, so a review made with builds on the computer is made again for the sandbox.
- Reviews of the spec review test are kept per place in the same way (criterion 55).
- Results built in bubblewrap are not graded again.

**36.**

- Given `--builds bwrap`, then every build and test the runner starts, and every shell command of a session of a Claude model (writer, reviewer, their subagents), runs in a bubblewrap sandbox of its own, new for each call.
- It is refused as `--builds local` is when a local model is involved, and on anything but Linux.
- A session with skills gets the same: any shell command, none refused, so a run fails for no command or path that would not fail a run without skills.
- Inside, it can write the copy with its `.git`, the work folder's `origin` and its temporary folder. With skills that `.git` is the session's own copy, settings included: the settings of the next line are those outside it and `origin`'s.
- Nothing written inside can become a setting, hook or script that Claude Code, git or the runner runs outside: `.claude`, `.githooks`, the root's `tools/` and the settings and hooks of both repositories cannot be written (Task 51 settles how, and what else falls under this).
- A `--review-test` call makes all its reviews there (135 per model, and the 135 of a fallback, criterion 62), a `--spec-review-test` call all its 135.
- Without skills Claude Code loads no settings of the copy.

- **Files** (without skills).
  - The copy has the same path inside as outside.
  - To write: the copy (of a build, its throwaway duplicate) except its `.git`, and an empty home and `/tmp` in memory, gone after the call.
  - To read: `/usr`, the links in `/etc/alternatives`, the copy's `.git`, the runner's two git settings files beside the copy, the computer's NuGet package folder, and an `/etc/passwd` with one made-up user.
  - The system needs a `/proc` of its own, read-only (else root's sandbox can write the computer's kernel settings under `/proc/sys`), a `/dev` with only the usual harmless devices, read-only too, and the links `/bin`, `/sbin`, `/lib` and `/lib64` into `/usr`.
  - Nothing else of the computer is there: not the repository, the user's home, the rest of `/etc`, the result folder, the session's temporary folder, or a socket or process of another program.
- **With skills** (Task 51), beside the rest of this list: the copy's `.git`, the work folder's `origin` and its temporary folder can be written too, so commits, clones, fetches and pushes within the work folder work.
  - `.claude`, `.githooks`, the root's `tools/`, the hooks of both repositories and the settings of `origin` cannot.
  - The `.git` inside is the session's own: git writes its settings there, as `push -u` does, and says no error; no setting written there reaches the `.git` that anything outside reads.
  - Before a session that `.git` takes the history of the copy outside, and after it the copy outside takes its history, each without settings and hooks.
  - The check before a session covers these.
  - `TMPDIR` names the session's temporary folder, not the emptied `/tmp`, so what is put there stays; and the note at the start of the prompt says so, instead of saying that commits do not work and that only the copy is kept.
- **Network.** None. The proxy, the computer's loopback, DNS and every other address fail. A system call filter allows only Unix, IP and netlink sockets: a network name space does not close the others, such as the channel between a virtual machine and its host.
- **Variables.** Only the runner's own: where programs, home, temporary files and packages are, the language, the git settings, .NET's switches. None of the user's, also not one on the list of criterion 4, and none can be read from another process inside. NuGet's audit is off, since it asks the network and waits for it.
- **Rights.**
  - Not root, no capability, no further user namespace, its own process, IPC and host name space.
  - The filter also refuses the calls for the kernel's keyring, which no name space closes, and `io_uring`, which could get round it; the lists of keys in `/proc` cannot be read.
  - Everything a command started ends when it ends, and when the process that started it ends (the runner, or the shell of Claude Code).
- **Shell commands of a model.**
  - The guard allows every one and hands it to Claude Code wrapped, so that it runs inside whatever its text is.
  - A path in it is not judged: it is one of the sandbox.
  - The guard still refuses the file tools' paths, links that a command made included, and still refuses each call when it fails.
  - The log and the transcript hold the command the model gave.
  - Each command starts in the copy, with an empty home and `/tmp`, which are gone when it ends.
  - The session's prompt begins with a note that says so, because a file tool that is then given a path in `/tmp` is refused.
  - Without a sandbox there is no note.
- **Checked first.**
  - Before a session, and before each build or test, the runner starts a check with the same arguments:
    - from inside,
      - the repository, the user's home and the results are not there,
      - only the copy (with skills also `origin` and the temporary folder) can be written,
      - no kernel setting either,
      - there is no route and no network device but its own loopback,
      - a port the runner opens on the computer's loopback cannot be reached,
      - and `dotnet` and `git` are there.
  - If one fails, or bubblewrap does not start, the runner stops with the reason and stores nothing.
  - It also stops when its temporary folder lies inside one of the folders that must not be seen.
- **Packages.** Before a ticket's first session of a call, its unchanged start must build inside; else the runner stops, says how to fill the NuGet folder, and stores nothing.
- **Outdated results.** A change to the runner's code for this sandbox makes its results outdated (criterion 11). The version of bubblewrap, and what the computer brings, does not, as with `--builds local`.
- **Limits, in the README.** The kernel is the computer's own, so a hole in it is a way out. CPU, memory and disk are not limited; only the time limits end a command. Read, Edit, Write, Glob and Grep run outside, in Claude Code, held only by the guard.

**45.**

- Given `--rehearse [<model>]`, then it runs one short run of each setup on `3-1-tool-condition` (or the ticket named by `--ticket`) with `gpt-oss:20b@nothink` (or the model named; `gpt-oss=20b@nothink` is accepted too), one after the other, afresh, and keeps the results in `bench-results/rehearsal/`, which no report or stage reads.
- Its limits: 5 turns and 3 minutes a session; with skills a whole run has 30 turns and 12 minutes; a build or test run has 10 minutes.
- `--max-turns`, `--session-minutes`, `--build-minutes` and `--ticket` change these for that call only, and the benchmark's own limits stay.
- Of the options, only those four are taken, and `--list` names the setups and starts nothing.
- A setup passes if its run was stored, the model gave output, and neither `WrapperError` nor `ModelError` broke; a reached limit does not fail it.
- A failed setup does not stop the others, and the exit code is 1 if any failed.
- A stopped run keeps its files under `unfinished/` in its run folder: the transcripts, `stopped.jsonl` and `change.diff`.

### Before the first session
**47.**

- Given a call of named setups or the ladder, of a stage command, `--reference`, `--reference-spec`, `--spec-test`, `--review-test` or `--spec-review-test`, then the runner makes the start check once, after it has read the call and before the call's first session, also when every run of the call turns out to be stored.
- `--judge` (no build, no tools), `--regrade`, `--self-test`, `--report`, `--check-launch` and `--rehearse` (local models only, nothing paid) make none.

- **Trial build.**
  - `dotnet build` of one class library without packages, in a new repository in a temporary folder, through the place of the call's builds (`--builds`), with the usual time limit of a build.
  - As every copy, it is refused below a repository or build rules, before anything is built, with that refusal's own message.
  - It passes only if it ends with exit code 0.
- **Trial sessions**, when a writer or reviewer of the call is a Claude model: one for each mode that the call's Claude sessions use.
  - For setups (`--spec-test` too) these are the modes of the setups with a Claude role, and for a ladder call also without skills, since it may fall back (criterion 61); `--reference` and `--reference-spec` are continuous; `--review-test` is the mode with skills without subagents (as its reviewer runs), and also without skills, since it may fall back (criterion 62); `--spec-review-test` is the first of the two, for the same reason.
  - Each is a writer's session of that mode on the start of the call's first named ticket, else of the first ticket, prepared as every session is: the same copy (with skills or without), the same arguments, the real guard, the place's own preparation (in the sandbox and in bubblewrap the build of that start).
  - The trial copy of `--reference-spec` or `--spec-test` holds no approved spec, whether or not the ticket has one, as their runs' copies hold none; that of `--spec-review-test` holds no case.
  - The model is `haiku` at `low`, but Claude Code talks to a mock model that the runner serves on the loopback, with an empty settings folder and no login.
  - The mock asks for one `Bash` call, `dotnet restore`, and after its result answers `ok`.
  - Its limits are a run's, with 5 turns and 5 minutes for the usual ones.
- **A session passes only if** it ends as completed (a launch that differs from the fixed list of criterion 43, or a call the guard did not see, ends it otherwise), the guard log holds its `Bash` call, and that call's result is no error.
- **Else** the runner prints `Stopped: The start check ...` with the reason, ends with the exit code of a stop and stores nothing. A stage command does not go past it. A passed check keeps nothing either.

## Design

- Start of a ticket = `project/` + the repository's `Directory.Build.props`, `.editorconfig`, `.gitignore`, `.gitattributes`, `CodeMetricsConfig.txt`, `SonarLint.xml`, `global.json` + `start.diff`. One copy of the build rules, so the benchmark follows the starter. The check script is the project's own `project/.githooks/check`: the starter's restore, lock file check, build and tests, without the tests of the starter's own hooks, which no copy holds.
- The approved spec is no part of a ticket's start as the tickets' own tests and the spec test see it; the runner adds it to the start commit of writing runs (criteria 3 and 48).
- Grading copy = the same start without its test classes (project file, lock file and shared helpers stay) + the model's `src/` + `hidden/`, so that a rightly changed test or signature fails nothing.
- The base project has members, loans, fees, a tool catalogue, simple reservations held in memory and file storage. Bugs are planted by `start.diff`; feature tickets extend what is there.
- Setup = `writer[@level]`, optional `reviewer[@level]`, the skills with their review method (`handoff`, also when none is named, or `continuous`; a call of setups refuses one without them, criterion 60), and the wrapper of its local roles (if none is named, the recorded winner (criterion 40), else `claude`; Claude roles always use Claude Code).
  - A level is an effort (`low` to `max`), or for a model that only switches thinking `think` or `nothink`.
  - A missing level means `low` or `nothink`.
- Sandbox: Docker Sandboxes (`sbx`), one new sandbox for each local session and each build or test, removed afterwards, from a template the user prepares once with the runner's script (temporary allow rules, removed again).
  - The global network preset is deny-all with one rule, for the proxy's fixed port; a build or test sandbox is made with a deny rule for that port.
  - Shared skills and MCP servers of `sbx` are off.
  - Builds run on Linux.
  - It needs a free Docker account.
- Local models are reached through a small proxy of the runner, for the two APIs a wrapper may use: Anthropic messages and OpenAI responses, which refuse a prompt that is too long.
  - The OpenAI chat API cuts old messages silently, so the proxy refuses it.
  - It sets thinking, writes the setup's model into every request, whatever model the request names, and counts requests, tokens and the largest prompt.
  - It sends every responses call with `truncation: "disabled"`; a call whose prompt and answer together reach the context size is stored as the context limit, since the server may have shifted old text out while answering.
  - The prompt is input plus cached input for Anthropic, input alone (cached included) for responses.
  - Ollama stays on Windows, its context size set on the server; only the proxy talks to it.
- The sandbox is the boundary for local sessions, the same for all six wrappers: each runs with its own permission questions and its own sandbox off, so none gets a shell list or a hook. Each gets its settings from a folder of its own inside the work folder. Each wrapper's version is pinned in the template.
- A wrapper without a turn cap is stopped by the runner at the cap.
- With skills, the copy takes the skills from the repository's `.claude/skills` only. The starter's top-level `skills/` (the originals) and `.agents/skills` (their other copy), which its skill copy change adds, are not copied.
- With skills, a wrapper that does not read `.claude/skills` (Codex CLI, Pi, Qwen Code) gets the copy's `.claude/skills` in `.agents/skills` of its own folder in the work folder, not in the copy, so they are in no diff. OpenCode and Goose read `.claude/skills` themselves.
- The with-skills settings of a wrapper are a file of their own, so building them does not make that wrapper's first-stage results outdated. The list of wrappers without subagents is in no run's key either.
- Limits, all changeable: 200 turns and 60 minutes a session, 10 minutes a build or test run. The named ticket option runs tickets outside the ladder.
- The prompt without skills says there is no remote, pull request or tracker, and not to clone, install or push.
  - With skills it names what replaces real work: the ticket is the tracker entry, `origin` is all there is of GitHub, nobody answers, so decide and go on; put temporary clones in the temporary folder; leave the finished work in the copy, committed or not.
  - There is no coordinating session either.
  - Without skills, the prompt asks for a last reply of at most 6 lines.
  - With skills, the brief of criterion 35 replaces this part: its reviews are the workflow's, by handoff or review subagents (criteria 37 and 38), and its last reply is as criterion 35 says.
- Bench review prompt (`review.md`): the code review of `review-pass` with the ticket and the approved spec (in the review test the finalized one, criterion 85), no clone, edits or CI.
  - It names no skill file and states the few rules it needs itself (among them: a test double is called a mock, a test value has a name, a constructor does no side work), so it needs no skills.
  - The review test with skills uses the chain's reviewer prompt instead (criterion 34).
- Results (the result folder, which no session may use): `bench-results/runs/<ticket>/<setup>/<repeat>/`, or `bench-results/runs-local/...` for builds on the computer and `bench-results/runs-bwrap/...` for builds in bubblewrap (criteria 30 and 36; folder names made safe for Windows) with `result.json`, transcripts, `change.diff`, `check.log`, the review test's in `bench-results/reviews/<ticket>/<case>/<setup>/<repeat>/` (or `reviews-local/...`, `reviews-bwrap/...`), the spec test's in `bench-results/spec-runs/<ticket>/<setup>/<repeat>/` (or `spec-runs-local/...`, `spec-runs-bwrap/...`) with `spec.md`, the spec review test's in `bench-results/spec-reviews/<ticket>/<case>/<setup>/<repeat>/` (or `spec-reviews-local/...`, `spec-reviews-bwrap/...`), and the scores and matched findings in `bench-results/scores/`.
  - The report is built from these and the ticket folders.
  - `bench-results/` is in `.gitignore`.

## With skills in another wrapper

What each of the five needs for criterion 32, beside the copy with skills (criterion 3) and the with-skills writer prompt.

- The handoff needs the second column only, a continuous worker the third too.
- The second is built for all five before the screen (Task 42), the third after it, for the finalists only (Task 49).
- Read from the pinned packages and their documentation on 27 Dec 2026 and, where a row says so, on 30 Dec 2026; nothing was run.
- What the last column names is tried against the mock model server first.

| Wrapper | Instructions and skills | Subagents | Not checked |
|---|---|---|---|
| OpenCode 1.19.6 | Reads `AGENTS.md`. `OPENCODE_DISABLE_CLAUDE_CODE` is not set, so it reads `.claude/skills`; its skill tool is left on | Its task tool, left on, with its own general agent | That the task's session uses provider `bench` |
| Codex CLI 0.180.0 | Reads `AGENTS.md`. Skills from `.agents/skills` of its own folder; its bundled skills stay off | Its own, without `--no-subagents` | Whether `--ignore-rules` drops `AGENTS.md`; that a subagent uses provider `bench` |
| Pi 1.12.0 | Without `--no-context-files` and `--no-skills`: reads `AGENTS.md` and `.agents/skills` of its own folder | None of its own. The package's example extension `examples/extensions/subagent`, loaded as the only extension, starts one `pi` process per subagent, with a general agent definition the runner writes into Pi's folder | That the child process gets the context size and the offline settings. Its `--model` is `<provider>/<model>` (the extension's code, 30 Dec 2026), so it names provider `bench` |
| Qwen Code 0.32.0 | Reads `AGENTS.md` and `.agents/skills` of its own folder | Its `agent` tool: `--exclude-tools` keeps only `web_fetch` | That a subagent uses the same server; that nothing is written to memory. Subagents run in the background unless `agents.defaultBackground` is `false` (bundled documentation, 30 Dec 2026), which the settings set |
| Goose 1.64.0 | Reads `AGENTS.md` and `.claude/skills`; `load_skill` is already there | None with `--no-profile --with-builtin developer`. Which of its extensions gives them is not known | The extension (its documentation's search results of 30 Dec 2026 name the built-in `summon`, not checked for 1.64.0), that it works without a profile, and that a subagent uses the same server |

Claude Code needs nothing more: Task 10's arguments inside the sandbox, with `CLAUDE_CODE_SUBAGENT_MODEL` set to the local model.

## Assumptions behind these rules
- Commands that need the `sbx` sandbox run only on a computer with `sbx`, not in CI or cloud sessions; tests use a mock, and criteria 22 to 24 and 26 wait for the owner to confirm them. The self-test (criterion 2) and the review cases (27) run in CI with `--builds local`, since they build only files of this repository.
- The owner installs `sbx` once and signs in with a free Docker account. Its deny-all preset and rules are global, so other work with `sbx` on that computer is affected; the README says so.
- The review cases come from all 15 tickets, three per tier, and the figures add the tiers up: a model that misses defects in hard changes only stands close to one that misses them in easy ones.
- A Claude model's own session runs `dotnet test` on the computer, on code it wrote, with the user's rights unless `--builds bwrap` is given, and can so get around the shell list and the path rule. The README says so.
- Not tried on any computer: that each wrapper works inside `sbx`, and how fast builds are there (Tasks 0a and 0b).
- The runs with skills compare what a wrapper makes of the same skills, not equal tools: Claude Code has the repository's agent types and the others a general subagent. The report says so.
- The screen is one run per ticket and model, so a wrapper can miss the finals by chance.
- Which wrapper of the finalists can give subagents is known only after Task 49. A wrapper that is no finalist is never tried.
- A wrapper that fails the compaction probe is left out as one that fails another point of Task 0b.
- In "as good" (criterion 40) one of a finalist's three handoff runs is the screen run that helped pick the finalist, while all three continuous runs are new. This favours the handoff a little against a margin of 2.
- The approved spec takes the reading of the ticket out of the writing test, so models may pass more and lie closer together.
- The judge of specs is Fable, which also wrote the approved specs, and may favour specs like its own. Its rubric says wording and order are no error.
- The spec review cases are the specs of all 15 tickets, and many are short, so a planted defect may be easy to find.
- A handoff loses what a session had only in its head; that is what the comparison measures. Its caps are those of a continuous run, so more sessions buy no more room.

**66.**
- The calls are those that start a session of a local model: named setups and the ladder, `--wrappers-skills`, `--finals`, `--review-test`, `--spec-review-test`, `--spec-test` and `--rehearse`. `--rehearse --list` starts none.
- The local models are those of the call, in any role. All are loaded and checked before the first session, a Claude writer's too.
- The size is the one the server names for the loaded model, as the runner reads it for the run key. A server that cannot say stops the call, as it does today.
- The minimum is one fixed number, 64000. Ollama's 64k setting (65536) passes.
- The message names each such model with its size, and says that a local model needs at least 64000 tokens: make a copy of the model with a larger context built in (`PARAMETER num_ctx`, the README section Models in testing) and run that name.
- A size that changes during a call is not checked again: the run key holds the size (criterion 11).

## Reading a review (criteria 69 to 73)

Severity words are `Critical`, `Important` and `Minor`, in any case. Bold, italics and a number before the finding do not matter.

**69.** A finding is:
- a line `<severity>: text`, also as a list item or after `Findings:`, with `finding` or `issue` after the word, with a dash, comma or `|` for the colon, or with a file and line right after the word. A comma or `|` before another severity word, and one before `however` or `though` that a comma follows (`Important, however, ...`), is no mark;
- a line that starts `[<severity>]` or `(<severity>)`, also as a list item or after `Findings:`;
- a list item `<place> (<severity>): text`, also with square brackets;
- a table row with one cell that holds only a severity word. Its other cells are the text, without a number cell. A row with two or more such cells is no finding;
- a list item under a line that names only the severity (a heading, a bold label or a list item). They end at a heading, another such line or finding, the verdict line, or a line that starts another part of the answer form (`Findings`, `Branches and loops`, `Set aside`, `Not checked`). After the first item they also end at a line of prose that is not indented and follows a blank line, a code fence or a table row. Under a line that is itself a list item, only deeper items count.

**70.** A finding goes on over the lines after it: every line indented deeper than its first, blank lines, and lines of prose with no blank line before them. It ends at the next finding, at a line that names only a severity, at the verdict line, at a line that starts another part of the answer form, and at any other list item, heading, code fence or table row that is not indented deeper. A table row is one line. A finding that starts with a heading goes on up to the next heading, finding, verdict line or part. The judge gets the further lines indented under the finding's number.

**71.** No finding: a finding whose text, a bracket and colon before it left out (`Critical (0): none`), is only `none`, `n/a`, `nothing`, `0`, a dash, or `no issues` (also `findings` or `problems`, with or without a severity word), also with `found`, `identified`, `noted`, `here` or `in the change` (`diff`, `code`), brackets, a period, or a remark after it in brackets or after a period, semicolon or dash; and a sentence that starts with a severity word with none of the marks of criterion 69 after it.

**72.** The verdict is read from the last line of the answer that reads as a verdict line; other text may follow it. Case, markdown and symbols do not matter, except `?`, `!`, `≠` and `¬` before `Clean` and a ticking box.
- A verdict line starts with `Verdict`, also with `the`, `my`, `final`, `overall` or `review` before it, then may have `is`, and words such as `the change is` or `it is`. The verdict may also stand on the next line that is not blank after one that holds only that label.
- A last line that holds only `Clean` or `Not clean` is one too.
- After `Not clean` any words may follow, but not `or`, and not `clean` at once.
- After `Clean` may follow: punctuation and a remark; or `overall`, `now`, `and ready`, `with no ...`, or `with` and Minor findings. It is not read if the remark starts with a bare no (criterion 99), holds `not clean`, or holds a condition:
  - `or`, `if`, `once`, `when` or `after` at its start, or right after `but`, `only` or `except`;
  - `unless`, `until`, `provided`, `assuming`, `pending`, `as long as`, `as soon as`, `subject to` or `on condition` anywhere;
  - `except`, unless Minor findings are what it excepts;
  - Critical or Important findings after `with` or `except`, unless `no` or `nothing` stands before them, also with up to three of `new`, `open`, `remaining`, `other`, `further` and `more` between, which `and`, `or` or brackets may join.

**73.** Where the verdict is `Not clean` or unreadable, the reply holds text and no finding of any severity is read, the whole reply is one Critical or Important finding: it is matched on a planted case and checked on a clean one. The clean check answers `yes` for it if any problem it names is there and is Critical or Important, else `minor` if any is there, else `invented`. A review with only `none` lines counts the same. The findings of an unreadable review are judged as those of any other. It still counts as failed (criteria 29 and 56).

**95.** Also a finding, with its severity, but not under `Set aside`, `Not checked` or `Branches and loops`:
- a list item that ends in `(<severity>)` or `[<severity>]`;
- a line that starts with a place (`Fee.cs:3`), then the severity in brackets or after a colon, comma or dash, then a mark and the text;
- `Finding 1: <severity>: text` and `Finding 1 (<severity>): text`, also with `issue`, `problem` or without a number;
- a form of criterion 69 in a quote (`> `), with the severity in backticks, or with a symbol before it;
- a line that starts with a place, under a line that names only the severity;
- `Severity: <severity>`, also as a list item: with text after it that text, else the list item it is indented under, else the heading above it, else the list item before it, with what follows that as criterion 70 says. A heading or item that starts a part of the answer form, or that a finding already has, is not taken. With none it is a line that names only the severity; as a list item it also takes the indented prose below it, and of the list items below it, also at its own indent, those that start with the name of a field (`File:`, `Where:`, `Problem:`, `Why:`, `Fix:` and the like) go on with the finding above them.

**96.** A line looks like a finding and is not read when it is part of no finding, does not say that there is none (criterion 71, `found nothing`, or `there are no`, `I have no` or `found no` before issues, findings, problems, bugs or defects, with or without severity words (`Critical or Important`), which hold for `no ...` of criterion 71 too), does not end in a colon, is no line that names only a severity, no code fence and no line of symbols only, and is one of these:
- any text after `Findings`, on its line or below it, up to the verdict line or another part of the answer form. Of lines that follow each other only the first is named. The head of a table is not;
- a line of prose under a line that names only the severity, with no finding there;
- anywhere but in the other parts of the answer form, a list item or table row with a severity word and a place.

Nothing is named where criterion 73 has the whole reply judged. The report lists each such line once, cut at 300 characters, with the setup, ticket, case and repeat, after the leaderboard, per-case and token tables of its review test, before its local models and detail tables (criteria 103 and 105). It changes no figure.

The lines of a `diff` block, up to the next fence, are read like any others, with two differences. A removed line such as `- Critical: old` can so count as a finding.
- A list item in it is no finding of the severity above it, and is the title of a `Severity:` line only when that line is indented under it in the same block.
- A line of it that is not read is named only where it is a list item or table row that starts with a place, holds a severity word and a place, or stands under a severity.

The fences of a reply pair up when their number is even and every second one has no language. When they do not, a `diff` block may never have been closed, so every line in one that is in no finding is named, except from the verdict line on, in the other parts of the answer form, and a line that can only be text of a diff (it starts with `@@`, `\`, `index` or `diff`, or with a `-` or `+` that no space follows). There only a line that looks like text of a diff (it starts with `-`, `+`, `@`, `\`, a space, `index` or `diff`) has the first difference; any other line is read as outside a block.

**97.** That is a run with the bench reviewer and `--reference` (criterion 59). In a handoff and a continuous run the writer gets the whole review anyway.

## Reading a reply and a judge's answer

**99.** Lines are read from the last one up; the first that reads as a reply is the reply. Case, markdown and symbols around it do not matter, except `?`, `!`, `≠` and `¬` before the word and `?` after it.
- `READY` may have before it a label (`Status:`, `Final reply:`), whole sentences, or words such as `I am`, `the work is`, `everything is`. After it may follow `now`, or punctuation and a remark.
- The runner reads what the reply says, not whether it is true: `READY - 2 tests fail` is `READY`. It earns nothing by that, as the hidden tests decide whether the run passed, and the recorded reviews and the kept criteria whether it followed the workflow.
- `READY` is not read where the writer takes the word back:
  - its remark, `but`, `only`, `actually` and `well` at its start and punctuation after them left out, starts with a word of condition (`or`, `if`, `once`, `when`, `after`, `unless`, `until`, `provided`, `assuming`, `pending`, `as long as`, `as soon as`, `subject to`, `on condition`), or with a bare no, or it holds `blocked`;
  - a later line starts with a bare no, also after one of those four words, or with `but`, `actually` or `well` and then a word of condition;
  - a bare no is `no`, `false`, `not`, `not yet`, `not really`, `not quite`, `not ready`, `not done` or `not finished`, with nothing or a punctuation mark other than `:` after it; `not yet`, `not ready`, `not done` and `not finished` count with `yet`, `done`, `ready` or `finished` after them too, and after `I am`, `it is` or `the work is`. So `No new dependencies.` and `Not changed: the API.` take nothing back.
- `BLOCKED` may have a label before it. In capitals any text may follow; otherwise only a mark, or `by`, `on`, `because`. `BLOCKED` with only `none`, `no` or `nothing`, is no reply.
- `REVIEW` takes `,` and `|` for `;`, any case of the kind, `<` and `>` around its parts, and after the range a mark other than `;` and a remark, which goes to nobody. Kind and paths are checked as before (criterion 37). Written small, its spec path must hold a period.
- A line that holds two of the three words in capitals is no reply.
- No reply is read where a later line holds `ready`, `blocked` or `REVIEW` as a word, or an earlier line is another of the three in capitals.

**100.** A judge's line may have a list or quote marker, bold or code marks, a word before the letter or number (`Change A`, `Spec A`, `Finding 1`), `.` or `)` for the colon, `/5` after the points, and any dash, colon, period or semicolon before the reason. The answer word may have any case. Every finding or text must still be answered once.
