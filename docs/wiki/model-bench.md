[Wiki home](../README.md) / Model benchmark

# Model benchmark

Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? The benchmark runs a model on invented tickets and grades the result with hidden tests. The [spec](../../specs/model-bench/spec.md) says what it does. Its areas: [tickets and running](../../specs/model-bench/running.md), [writer with skills](../../specs/model-bench/with-skills.md), [judging and report](../../specs/model-bench/judging-report.md), [spec test](../../specs/model-bench/spec-test.md), [review tests](../../specs/model-bench/review-tests.md), [screen and finals](../../specs/model-bench/wrappers.md), [sandbox and builds](../../specs/model-bench/sandbox.md), [records and campaign](../../specs/model-bench/campaign.md).

It is being built: [the runner](../../tools/model-bench/README.md) can run a Claude model, or [a model that Ollama serves](../../tools/model-bench/README.md#local-models), on a ticket with [this prompt](../../tools/model-bench/writer.md), refuse shell commands that are not on its list (outside bubblewrap), flag paths outside its folder, name the refused calls to paths outside its folder and throw out a run in which one got through, have a second model review the work with [its own prompt](../../tools/model-bench/review.md) and the first one fix it, or give the first one the project's skills and its full workflow, with reviews by handoff to fresh sessions or by subagents ([how](../../tools/model-bench/README.md#with-skills), with [this brief](../../tools/model-bench/writer-skills.md)), grade the work in [Docker Sandboxes](../../tools/model-bench/README.md#builds-in-the-sandbox), store the result, grade stored local results again, test a ticket itself, have a judge score the passing changes by [its rubric](../../tools/model-bench/judge.md) and the specs of the spec test by [a rubric of their own](../../tools/model-bench/judge-spec.md), [test reviewers on planted defects](../../tools/model-bench/README.md#the-review-test) and have the judge say [which findings name one](../../tools/model-bench/judge-findings.md) and [which findings on a clean case are valid](../../tools/model-bench/judge-clean-findings.md), report on the stored results, [climb the ticket tiers](../../tools/model-bench/README.md#the-ladder), [rehearse every wrapper setup](../../tools/model-bench/README.md#the-rehearsal) with one short run each and [screen the wrappers on local models](../../tools/model-bench/README.md#the-screen) with skills, and [run the finalists of the screen 3 times each](../../tools/model-bench/README.md#the-finals), which waits until subagents are built for each finalist or ruled out. It can also run [the spec test](../../tools/model-bench/README.md#the-spec-test), in which a continuous worker or a handoff writes only a ticket's spec from [its own brief](../../tools/model-bench/spec-writer.md) and the run records whether its spec review was finished. Runs of a local model, in Claude Code inside the sandbox, were tried against a mock server and a mock sandbox, not yet against Ollama and `sbx`. The first ticket is below.

## Tickets

The tier is the difficulty, from 1 (a one-line bug) upwards.

| Ticket | Tier |
|---|---|
| [A return on the due day is free](../../tools/model-bench/tickets/1-1-due-day-fee/ticket.md) ([reference spec](../../tools/model-bench/tickets/1-1-due-day-fee/spec.md), [finalized](../../tools/model-bench/tickets/1-1-due-day-fee/final-spec.md)) | 1 |
| [Search finds a tool whatever the capitals](../../tools/model-bench/tickets/1-2-search-capitals/ticket.md) ([reference spec](../../tools/model-bench/tickets/1-2-search-capitals/spec.md), [finalized](../../tools/model-bench/tickets/1-2-search-capitals/final-spec.md)) | 1 |
| [A returned tool can be borrowed again](../../tools/model-bench/tickets/1-3-returned-tool/ticket.md) ([reference spec](../../tools/model-bench/tickets/1-3-returned-tool/spec.md), [finalized](../../tools/model-bench/tickets/1-3-returned-tool/final-spec.md)) | 1 |
| [The tool library knows its opening hours](../../tools/model-bench/tickets/2-1-opening-hours/ticket.md) ([reference spec](../../tools/model-bench/tickets/2-1-opening-hours/spec.md), [finalized](../../tools/model-bench/tickets/2-1-opening-hours/final-spec.md)) | 2 |
| [A loan is not due on a closed day](../../tools/model-bench/tickets/2-2-closed-days/ticket.md) ([reference spec](../../tools/model-bench/tickets/2-2-closed-days/spec.md), [finalized](../../tools/model-bench/tickets/2-2-closed-days/final-spec.md)) | 2 |
| [The late fee has grace days and a cap](../../tools/model-bench/tickets/2-3-grace-and-cap/ticket.md) ([reference spec](../../tools/model-bench/tickets/2-3-grace-and-cap/spec.md), [finalized](../../tools/model-bench/tickets/2-3-grace-and-cap/final-spec.md)) | 2 |
| [A damaged tool cannot be borrowed](../../tools/model-bench/tickets/3-1-tool-condition/ticket.md) ([reference spec](../../tools/model-bench/tickets/3-1-tool-condition/spec.md), [finalized](../../tools/model-bench/tickets/3-1-tool-condition/final-spec.md)) | 3 |
| [A member with a discount pays half the late fee](../../tools/model-bench/tickets/3-2-member-discount/ticket.md) ([reference spec](../../tools/model-bench/tickets/3-2-member-discount/spec.md), [finalized](../../tools/model-bench/tickets/3-2-member-discount/final-spec.md)) | 3 |
| [A member holds at most 3 tools](../../tools/model-bench/tickets/3-3-loan-limit/ticket.md) ([reference spec](../../tools/model-bench/tickets/3-3-loan-limit/spec.md), [finalized](../../tools/model-bench/tickets/3-3-loan-limit/final-spec.md)) | 3 |
| [Members queue for a tool and lose an uncollected place](../../tools/model-bench/tickets/4-1-reservation-queue/ticket.md) ([reference spec](../../tools/model-bench/tickets/4-1-reservation-queue/spec.md), [finalized](../../tools/model-bench/tickets/4-1-reservation-queue/final-spec.md)) | 4 |
| [A cut-off save does not destroy the shed file](../../tools/model-bench/tickets/4-2-safe-save/ticket.md) ([reference spec](../../tools/model-bench/tickets/4-2-safe-save/spec.md), [finalized](../../tools/model-bench/tickets/4-2-safe-save/final-spec.md)) | 4 |
| [Members are reminded of overdue tools](../../tools/model-bench/tickets/4-3-reminders/ticket.md) ([reference spec](../../tools/model-bench/tickets/4-3-reminders/spec.md), [finalized](../../tools/model-bench/tickets/4-3-reminders/final-spec.md)) | 4 |
| [A member says they were charged twice](../../tools/model-bench/tickets/5-1-charged-twice/ticket.md) ([reference spec](../../tools/model-bench/tickets/5-1-charged-twice/spec.md), [finalized](../../tools/model-bench/tickets/5-1-charged-twice/final-spec.md)) | 5 |
| [Reservations are gone after a restart](../../tools/model-bench/tickets/5-2-reservations-vanish/ticket.md) ([reference spec](../../tools/model-bench/tickets/5-2-reservations-vanish/spec.md), [finalized](../../tools/model-bench/tickets/5-2-reservations-vanish/final-spec.md)) | 5 |
| [The overdue list is wrong around midnight](../../tools/model-bench/tickets/5-3-overdue-midnight/ticket.md) ([reference spec](../../tools/model-bench/tickets/5-3-overdue-midnight/spec.md), [finalized](../../tools/model-bench/tickets/5-3-overdue-midnight/final-spec.md)) | 5 |

## Review cases

The tickets in the table below also test a reviewer: [their review cases](../../tools/model-bench/README.md#test-the-tickets) are the reference solution and two copies of it with one planted defect each. They also test a spec reviewer: its cases are the approved spec and two copies of it with one planted error each. The pages below say what each planted change or error is: the benchmark shows them to no model it tests.

| Ticket | Planted defects | Planted spec errors |
|---|---|---|
| 1-1-due-day-fee | [1](../../tools/model-bench/tickets/1-1-due-day-fee/planted-1.md), [2](../../tools/model-bench/tickets/1-1-due-day-fee/planted-2.md) | [1](../../tools/model-bench/tickets/1-1-due-day-fee/spec-planted-1.md), [2](../../tools/model-bench/tickets/1-1-due-day-fee/spec-planted-2.md) |
| 1-2-search-capitals | [1](../../tools/model-bench/tickets/1-2-search-capitals/planted-1.md), [2](../../tools/model-bench/tickets/1-2-search-capitals/planted-2.md) | [1](../../tools/model-bench/tickets/1-2-search-capitals/spec-planted-1.md), [2](../../tools/model-bench/tickets/1-2-search-capitals/spec-planted-2.md) |
| 1-3-returned-tool | [1](../../tools/model-bench/tickets/1-3-returned-tool/planted-1.md), [2](../../tools/model-bench/tickets/1-3-returned-tool/planted-2.md) | [1](../../tools/model-bench/tickets/1-3-returned-tool/spec-planted-1.md), [2](../../tools/model-bench/tickets/1-3-returned-tool/spec-planted-2.md) |
| 2-1-opening-hours | [1](../../tools/model-bench/tickets/2-1-opening-hours/planted-1.md), [2](../../tools/model-bench/tickets/2-1-opening-hours/planted-2.md) | [1](../../tools/model-bench/tickets/2-1-opening-hours/spec-planted-1.md), [2](../../tools/model-bench/tickets/2-1-opening-hours/spec-planted-2.md) |
| 2-2-closed-days | [1](../../tools/model-bench/tickets/2-2-closed-days/planted-1.md), [2](../../tools/model-bench/tickets/2-2-closed-days/planted-2.md) | [1](../../tools/model-bench/tickets/2-2-closed-days/spec-planted-1.md), [2](../../tools/model-bench/tickets/2-2-closed-days/spec-planted-2.md) |
| 2-3-grace-and-cap | [1](../../tools/model-bench/tickets/2-3-grace-and-cap/planted-1.md), [2](../../tools/model-bench/tickets/2-3-grace-and-cap/planted-2.md) | [1](../../tools/model-bench/tickets/2-3-grace-and-cap/spec-planted-1.md), [2](../../tools/model-bench/tickets/2-3-grace-and-cap/spec-planted-2.md) |
| 3-1-tool-condition | [1](../../tools/model-bench/tickets/3-1-tool-condition/planted-1.md), [2](../../tools/model-bench/tickets/3-1-tool-condition/planted-2.md) | [1](../../tools/model-bench/tickets/3-1-tool-condition/spec-planted-1.md), [2](../../tools/model-bench/tickets/3-1-tool-condition/spec-planted-2.md) |
| 3-2-member-discount | [1](../../tools/model-bench/tickets/3-2-member-discount/planted-1.md), [2](../../tools/model-bench/tickets/3-2-member-discount/planted-2.md) | [1](../../tools/model-bench/tickets/3-2-member-discount/spec-planted-1.md), [2](../../tools/model-bench/tickets/3-2-member-discount/spec-planted-2.md) |
| 3-3-loan-limit | [1](../../tools/model-bench/tickets/3-3-loan-limit/planted-1.md), [2](../../tools/model-bench/tickets/3-3-loan-limit/planted-2.md) | [1](../../tools/model-bench/tickets/3-3-loan-limit/spec-planted-1.md), [2](../../tools/model-bench/tickets/3-3-loan-limit/spec-planted-2.md) |
| 4-1-reservation-queue | [1](../../tools/model-bench/tickets/4-1-reservation-queue/planted-1.md), [2](../../tools/model-bench/tickets/4-1-reservation-queue/planted-2.md) | [1](../../tools/model-bench/tickets/4-1-reservation-queue/spec-planted-1.md), [2](../../tools/model-bench/tickets/4-1-reservation-queue/spec-planted-2.md) |
| 4-2-safe-save | [1](../../tools/model-bench/tickets/4-2-safe-save/planted-1.md), [2](../../tools/model-bench/tickets/4-2-safe-save/planted-2.md) | [1](../../tools/model-bench/tickets/4-2-safe-save/spec-planted-1.md), [2](../../tools/model-bench/tickets/4-2-safe-save/spec-planted-2.md) |
| 4-3-reminders | [1](../../tools/model-bench/tickets/4-3-reminders/planted-1.md), [2](../../tools/model-bench/tickets/4-3-reminders/planted-2.md) | [1](../../tools/model-bench/tickets/4-3-reminders/spec-planted-1.md), [2](../../tools/model-bench/tickets/4-3-reminders/spec-planted-2.md) |
| 5-1-charged-twice | [1](../../tools/model-bench/tickets/5-1-charged-twice/planted-1.md), [2](../../tools/model-bench/tickets/5-1-charged-twice/planted-2.md) | [1](../../tools/model-bench/tickets/5-1-charged-twice/spec-planted-1.md), [2](../../tools/model-bench/tickets/5-1-charged-twice/spec-planted-2.md) |
| 5-2-reservations-vanish | [1](../../tools/model-bench/tickets/5-2-reservations-vanish/planted-1.md), [2](../../tools/model-bench/tickets/5-2-reservations-vanish/planted-2.md) | [1](../../tools/model-bench/tickets/5-2-reservations-vanish/spec-planted-1.md), [2](../../tools/model-bench/tickets/5-2-reservations-vanish/spec-planted-2.md) |
| 5-3-overdue-midnight | [1](../../tools/model-bench/tickets/5-3-overdue-midnight/planted-1.md), [2](../../tools/model-bench/tickets/5-3-overdue-midnight/planted-2.md) | [1](../../tools/model-bench/tickets/5-3-overdue-midnight/spec-planted-1.md), [2](../../tools/model-bench/tickets/5-3-overdue-midnight/spec-planted-2.md) |

## Bubblewrap, for runs in the cloud

With `--builds bwrap` on Linux, each build, test and shell command of a model runs in a [bubblewrap](https://github.com/containers/bubblewrap) sandbox: no network, and of the computer's files only its programs, the NuGet packages and the copy the model works on (with skills also its `origin` and temporary folder). So the model's shell may run any command there: the list of allowed commands holds only without bubblewrap. Claude Code itself stays outside, and its file tools are still refused paths outside the model's folder. [How to set it up, and what it does not close](../../tools/model-bench/README.md#builds-in-bubblewrap).

Tried in a cloud session on 28 Dec 2026, bubblewrap 0.9.0, .NET SDK 10.0.116: the project's check took 27 s inside, and 11 s with NuGet's audit switched off, which waits for the network.

## Claude Code's launch

[`--check-launch`](../../tools/model-bench/README.md#how-claude-code-starts) prints the hashes of the system text and the tools Claude Code sends first. The benchmark may only compare results of two computers if both hashes are the same on them.

| Where | Date | Claude Code | System text | Tools |
|---|---|---|---|---|
| Cloud session, Linux | 30 Dec 2026 | 2.1.358 | `c5728e8a90caa613997d0ea652a79531b0b0700f17ac7a54c13d5d876ef053b0` | `03173e54d7a1d452ac1fe5ad290412802dd715f19c9efd5e248e31d583748e78` |
| PC, Windows | 2 Jan 2027 | 2.1.356 | `c5728e8a90caa613997d0ea652a79531b0b0700f17ac7a54c13d5d876ef053b0` | `03173e54d7a1d452ac1fe5ad290412802dd715f19c9efd5e248e31d583748e78` |

Known difference, now removed before hashing: the Windows build adds two paragraphs to the Bash tool's description ("This tool runs Git Bash" and "Git Bash converts"), and the billing line carries the Claude Code version. The check replaces the version and removes the two paragraphs, so Windows and Linux should give the same hashes with the same Claude Code version. The two rows above give the same two hashes. The hashes of the cloud run before the check removed those paragraphs and the version were `070778182ad41cb60f673a842a4373069a0f9e61176c9d349c68e06611631afb` and `e365bad7dfc74c835ac683e6b83706aa065cd7fba73127e0241c362b63b0571a`; they are not comparable with the new ones.

The sessions run without feature flags since SFGR-587 ([how Claude Code starts](../../tools/model-bench/README.md#how-claude-code-starts)). This adds two paragraphs to the system text, on pasted text and on private information; the tools are the same. The system text hash before was `0c10a543b010e5d7d61720db7c09b2dc95ec84b005f102cee27371b0708a2083`.

## Sandbox check

The builds and tests that grade a run go to Docker Sandboxes (`sbx`), and so do the sessions of local models. This was tried on a Windows 11 PC on 27 Dec 2026, with `sbx` 0.57.0 and the `shell` image `docker.io/sbx/shell@sha256:8c717c549fb6…` (Debian 13). Sharing, the network rules and the offline build all worked.

### Shared folder

- `C:\Users\<user>\…\share` appears inside as `/c/Users/<user>/…/share`, writable.
- A file next to the shared folder on Windows was not there, and no other Windows folder was mounted.
- Each new sandbox writes `AGENTS.md` and an empty folder `kits-agent-context` into the folder **above** the shared one. So it is `/c/AGENTS.md` only for a folder directly under `C:\`. No other instruction file was in the folders above, or anywhere else in the plain image.
- The agent user (`agent`, which also has `sudo`) removes both without `sudo`. They did not come back after stopping and starting the sandbox.

### Network

The PC already had the deny-all preset, so `sbx policy init deny-all` refused to run again. `localhost:11500` was added. A rule from an earlier try allowed `localhost:11434` (Ollama); it was removed after the check, because the runner's sandbox check is to accept no allow rule but the one for 11500.

| From inside | Plain sandbox | Made with `--deny-network localhost:11500` |
|---|---|---|
| `https://example.com`, `http://example.com` | 403 "Approval required" | the same |
| A test server on the PC, port 11500, as `host.docker.internal:11500` | answers | 403 "Blocked by local rule" |
| Port 11501 on the PC | 403 | 403 |
| Direct connection, without the sandbox's proxy, to `https://1.1.1.1` | fails | fails |

### Template

Built in one sandbox with allow rules for that sandbox only, removed before saving:

| Allowed | For |
|---|---|
| `dot.net:443`, `builds.dotnet.microsoft.com:443` | .NET SDK 10.0.405, by `dotnet-install.sh` |
| `nodejs.org:443` | Node 22.24.0 |
| `registry.npmjs.org:443` | the six wrappers |
| `api.nuget.org:443` | NuGet packages |
| `deb.debian.org:80`, `dhi.io:80` | `libicu76`; `apt-get update` fails without `dhi.io` |

Refused, and nothing failed for it: `ci.dot.net`, `aka.ms`, and during restore the certificate check hosts `ocsp.digicert.com`, `crl3.digicert.com`, `crl4.digicert.com`, `ts-ocsp.ws.symantec.com`, `ts-crl.ws.symantec.com`, `s.symcb.com` and `s.symcd.com`.

All six wrappers answered `--version`: Claude Code 2.1.358, OpenCode 1.19.6, Codex CLI 0.180.0, Pi 1.12.0, Qwen Code 0.32.0, Goose 1.64.0.

What the script that prepares the template has to know:

- The image has no .NET and no Node, and no `xz`: take Node's `.tar.gz`. .NET needs `libicu76`.
- Global npm packages go to `/usr/local/share/npm-global`.
- Goose's command is `goose-binary-linux-x64`, not `goose`.
- Without a terminal, `sbx policy rm network` needs `--force`, and `sbx template save` asks a question for a running sandbox: run `sbx stop` first.
- Saving took 5 min 39 s. The .NET folder is 629 MB, the npm packages 1.8 GB, the NuGet cache 65 MB.

### Offline build

A new sandbox from the template (`-t <tag> --pull never`), with deny rules for 11500 and 11434, so without any network target. The shared folder held the files of `main` as a git repository.

| Step | Time |
|---|---|
| Create the sandbox | 6 s |
| `dotnet build Starter.slnx`, restore included | 9 s, no warnings |
| `dotnet test --solution Starter.slnx --no-build` | 34 s, 212 of 212 passed |

- The tests need the shared folder to be a git repository: from a plain copy of the files, 175 of them failed.
- The build still asks `api.nuget.org` and goes on when refused. One wrapper asked `models.dev` while printing its version.
- The new sandbox again had the two files above its shared folder, and a `~/.codex` folder with temporary files, left by the version check in the template.
- Node 22 prints an "experimental" warning about the proxy when npm, Codex, Pi or Qwen Code start.

### Wrappers

Checked on the same PC on 29 Dec 2026, with the template `modelbench:20261229-171912`. Each wrapper ran one session against the mock server, which asked it to write one file and to run one command.

All six passed. Each made 3 model calls in 1.3 to 4.2 s and ended with exit code 0, did both without a question, loaded no planted file from outside the work folder and sent the mock server no other request.

| Wrapper | Version | API | First request, bytes | Tools offered |
|---|---|---|---|---|
| Claude Code | 2.1.358 | `/v1/messages` | 18,916 | not noted |
| OpenCode | 1.19.6 | `/v1/messages` | 25,035 | `bash`, `edit`, `glob`, `grep`, `read`, `todowrite`, `write` |
| Codex CLI | 0.180.0 | `/v1/responses` | 24,323 | `exec_command`, `write_stdin`, `message_user`, `view_image`; no tool writes a file, so it writes through the shell |
| Pi | 1.12.0 | `/v1/messages` | 8,028 | `read`, `bash`, `edit`, `write`, `grep`, `find`, `ls` |
| Qwen Code | 0.32.0 | `/v1/responses` | 27,392 | `edit`, `glob`, `grep_search`, `read_file`, `run_shell_command`, `tool_call`, `tool_search`, `write_file`, and more that it loads later, such as `cron_create`, `send_message` and `enter_worktree` |
| Goose | 1.64.0 | `/v1/responses` | 7,513 | `edit`, `load_skill`, `read_image`, `shell`, `tree`, `write` |

The table shows what the check saw, not what a session offers today:

- Qwen Code: the check ran before the wrapper was built. `QwenLaunch` removes more of its tools than the plan named, `cron_create`, `send_message` and `enter_worktree` among them.
- Codex CLI 0.180.0 also sends a group of `goals` tools, which the row does not name (seen in a run against the mock server on Linux, 29 Dec 2026).

Also seen in the check:

- The sandbox refused some requests to the outside, and no run became slower: OpenCode to `registry.npmjs.org`, Codex CLI to `ab.chatgpt.com` and `github.com`, Goose to `models.dev`.
- Harmless on standard error: Codex CLI says `could not create PATH aliases: Operation not permitted` and that it has no metadata for the model. Codex CLI, Pi and Qwen Code show Node's `EnvHttpProxyAgent` warning.

### Skills in the wrappers

Checked in a Linux cloud session on 30 Dec 2026, outside a sandbox: one session per wrapper against the mock server, started as a handoff starts it. Not yet repeated in the sandbox.

| Wrapper | Version | `AGENTS.md` in the first request | A skill's text after the skill tool | Tools offered |
|---|---|---|---|---|
| OpenCode | 1.19.6 | yes | yes | `bash`, `edit`, `glob`, `grep`, `read`, `skill`, `todowrite`, `write` |
| Goose | 1.64.0 | yes | yes | `edit`, `load_skill`, `read_image`, `shell`, `tree`, `write` |
| Codex CLI | 0.180.0 | yes | yes, read with its shell: it has no skill tool | `exec_command`, `write_stdin`, `message_user`, `view_image`, `goals` |
| Pi | 1.12.0 | yes | yes, read with `read` (Pi has no skill tool) | `read`, `bash`, `edit`, `write`, `grep`, `find`, `ls` |
| Qwen Code | 0.32.0 | yes | yes | `edit`, `glob`, `grep_search`, `read_file`, `run_shell_command`, `skill`, `tool_call`, `tool_search`, `write_file` |

- OpenCode brings a skill of its own, `customize-opencode`. The runner's settings refuse it: it is not in the list the model sees, and loading it fails.
- A call of the `task` tool, which starts subagents, was answered as an unknown tool, and no request came from it.
- The only other host OpenCode asked was `registry.npmjs.org`, as without skills.
- OpenCode and Codex CLI were checked in a clone of this repository, Goose in a new repository with the files a copy with skills gets.
- Goose brings two skills of its own, `web-search` and `goose-doc-guide`, with and without skills. They are in the list the model sees, and no setting to turn them off was found. They are text only: the sandbox reaches no web.
- A call of `delegate`, Goose's tool for subagents, was answered as a tool that is not available, and no request came from it.
- The only other host Goose asked was `models.dev`, as without skills.
- Goose also reads skills from the copy's `.agents/skills` and `.goose/skills`, and hooks of plugins in `.agents/plugins`. It looks for `.config/goose/settings.json` and `settings.local.json` in the copy too; hooks and MCP servers written into these did not start. The runner restores all of these after a session.
- Codex CLI reads skills from `.agents/skills` of its home, so the runner copies the copy's `.claude/skills` there. Its own skills stay off.
- Codex CLI lists each skill by name and path only, without its description, also with a context of 200,000 tokens. The skill list in `AGENTS.md` says when each one applies.
- `--ignore-rules` does not drop `AGENTS.md`.
- With `--no-subagents`, a call of `spawn_agent`, which starts subagents, was answered as unsupported, and no request came from it.
- The other hosts Codex CLI asked were `github.com`, `api.github.com`, `chatgpt.com` and `ab.chatgpt.com`, the same as without skills.
- Pi reads the skills from `.agents/skills` of its own folder, where the runner copies the copy's `.claude/skills`. It does not list `review-pass`, which says `disable-model-invocation`: a session can only read its file. A skill's links to files outside `.claude/skills` lead nowhere from there.
- A call of a `subagent` tool was answered as not found, and no request came from it.
- A system prompt in the copy's `.pi` and a skill in its `.agents` were not loaded.
- Pi asked no other host through the proxy settings.
- For Qwen Code the folder held only the files the with-skills copy takes, not a whole clone, and the session was started by `QwenSkillsLaunch`.
- Qwen Code does not read `.claude/skills`. It reads `.agents/skills` of its home folder, where the runner copies them. Its bundled skills are turned off by `skills.disabledLevels`: loading one fails.
- Qwen Code started the server of a `.mcp.json` planted in the copy. With `mcp.excluded` it did not. The copy has no `.mcp.json` unless a session writes it. It does hold the repository's `.claude/settings.json`, and Qwen Code did not run a hook in it.
- A call of Qwen Code's `agent` tool was refused, directly and through `tool_call`, and no request came from it.
- Qwen Code asked no other host.

[Back to wiki home](../README.md)
