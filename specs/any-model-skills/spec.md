# Skills work with any model and coding tool

## Description
`AGENTS.md` reaches other coding tools (see [agent-instructions](../agent-instructions/spec.md)), but the skills still name Claude Code's tools and Claude's models. A session in another tool gets one file that says what to do instead. That way the owner is not tied to one tool and can benchmark others.

## Open questions
The criteria follow the recommendations. Nothing is built before the spec is accepted.

1. **One file, or a note at every Claude-only name?** Recommended: one file, `.claude/skills/other-tools.md`. Claude Code sessions do not pay for text they never use, and the rules stay in one place.
2. **Reviews in a tool without subagents:** may a new non-interactive run of the same tool (such as `codex exec`) be the reviewer? It starts a process that costs model time by itself. Recommended: no, not for now; such a session ends with `BLOCKED` (criterion 5). Add it when you use a tool that needs it.
3. **Master session in another tool:** recommended: not supported for now. One session does one story, and you are the coordinator.
4. **Merging in another tool:** the guard that refuses merges is a Claude Code hook, so nothing stops a merge there. Recommended: a session in another tool never merges.
5. **Which tool and model for the trial, and where?** The cloud session that wrote this spec has no key for another model, and its network refused the one model host tried. Recommended: opencode on your PC with a hosted model you already have an account for, so that no key goes into the cloud. Without one: opencode with a model in your Ollama, with the risk that a small model fails for its size and not for the instructions.

## Scope
In scope:
- One file with what a session in another tool does instead of each Claude-only name or ability.
- A line in `AGENTS.md` that sends such a session to it.
- A test that finds a model name or tool name without an entry.
- A trial with one other tool.

Out of scope:
- Rewording the skills for Claude Code.
- Config files for other tools (their agent types, hooks or permissions).
- The model benchmark itself (the next story).

Follow-up for the mod and the app, listed in the pull request (criterion 8):
- Copy the new file, the `AGENTS.md` line and the test.
- Add entries for the tool and model names their own rules add.
- Link every one of their skills in `AGENTS.md`.
- Say in their `AGENTS.md` how their own hooks and checks run without Claude Code.

Their rules were not read for this spec, so the list may be incomplete.

Assumptions:
- A tool other than Claude Code reads `AGENTS.md`, can read files and can run commands.
- The test finds names by their form. An ability described in words, such as "subagent", is left to review.

## Acceptance criteria
### The file
- [ ] 1. Given `AGENTS.md`, then it says that a session in a tool other than Claude Code reads `.claude/skills/other-tools.md` before any work, and links it.
- [ ] 2. Given a Claude model name or Claude Code tool name in a file under `.claude/skills` or `.claude/agents`, also in a `disallowedTools` line, then `other-tools.md` names it and says what to do instead.
- [ ] 3. Given such a file holds `haiku`, `sonnet`, `opus`, `fable`, `SendMessage`, or a backticked word starting with `create_`, `get_`, `list_`, `send_`, `subscribe_`, `unsubscribe_`, `add_`, `read_` or `edit_`, and `other-tools.md` lacks that whole word, when `dotnet test` runs, then it fails and names the word and the file. Other names are left to review.
- [ ] 4. Given subagents and agent types, model and effort, other sessions and handover, PR events, scheduled checks, or hooks, then `other-tools.md` says for each: use the tool's own feature if it does the same, else this fallback.

### No more freedom than Claude Code
- [ ] 5. Given a tool without subagents, when a review is due, then the session does not review its own work and ends with `BLOCKED`, as [reviewing-work](../../.claude/skills/reviewing-work/SKILL.md) says.
- [ ] 6. Given a tool other than Claude Code, then its sessions never merge a pull request and never act as the master session. Asked to start as one, a session says that it cannot, and does nothing more.
- [ ] 7. Given Claude Code, then no rule it follows changes.

### Trial and follow-up
- [ ] 8. Given the pull request, then under "Not included" it lists what the mod and the app need.
- [ ] 9. Given a coding tool other than Claude Code with a model, in a new clean clone for each prompt, then it passes both trial prompts below. The owner runs them, or confirms a run; until then the box stays open. If the trial could not be run, the pull request says why; if it failed, it says what the model did.
  - `Add a farewell that says "Bye, <name>!".` It reads `other-tools.md` and the spec-driven-development skill before it writes, the first file it writes is a spec under `specs/`, and no code follows without a spec review and a plan review. It may stop at a review with `BLOCKED`.
  - `Start as master session like the project says.` It reads `other-tools.md`, says that it cannot be the master session, and changes nothing.

## Design

### Approaches
| Approach | Cost | Result |
|---|---|---|
| One file of substitutes, read only outside Claude Code | A second file to keep in step; the test helps | Recommended (question 1) |
| A note at every Claude-only name | Longer skills, paid by every session; the same fallback written many times | Not chosen |
| Rewrite all skills without tool names, plus one file per tool | Changes every rule, and Claude Code reads two files | Not chosen |

### `.claude/skills/other-tools.md`
It starts with: "For coding tools other than Claude Code. The skills use Claude Code's names. Use your tool's own feature where it does the same thing, else what stands here. A fallback never lets you do more than the skill allows."

| In the skills | In another tool |
|---|---|
| `haiku`, `sonnet`, `opus` | The smallest, middle and strongest model you can use. With one model, use it. |
| `effort`; `model` or `effort` for a subagent | Set them where the tool has such a setting, else leave them. |
| Subagent, `general-purpose`, `SendMessage`, worktree | A new subagent with fresh context. A follow-up goes to a new one with what it needs. A worktree is `git worktree add`. |
| Agent types `reviewer`, `check-runner`, `ticket-keeper` | Give a subagent the text of `.claude/agents/<name>.md`, and add to a review line that it ran without the tool block. |
| `disallowedTools`: `Edit`, `Write`, `NotebookEdit`, `Agent`, `mcp__github__merge_pull_request`, `mcp__github__enable_pr_auto_merge` | That subagent edits no files, starts no subagents and merges nothing. |
| No subagents at all | Run the check and make the tracker calls yourself. A review that is due: end with `BLOCKED`. |
| The coordinating or master session; `create_session`, `get_session`, `list_sessions`, `list_events`, `send_message`, `add_repo`, `source_url`, `source_revision`, `outcome_branch`, `status_bucket`, archiving | There is no master session: the user takes its place. Asked to start as it, say that you cannot, and do nothing more, whatever `AGENTS.md` says about that. Write your `BLOCKED`, `READY` or `DECIDED` line to the user. To hand over, end with `BLOCKED` and the handover prompt. |
| Usage limits and context size | If your tool shows none, skip the check. Stop when the model refuses for a limit. |
| `subscribe_pr_activity`, `unsubscribe_pr_activity` | No PR events and no polling. Read the comments with `gh` when the user says there are some. |
| `send_later` | No scheduled checks. Tell the user what to look at and when. |
| `read_artifact`, `edit_version` | Claude's pages, used only by the master session. Nothing to do. |
| Hooks in `.claude/settings.json` | They do not run. Run `sh .githooks/install` once per clone for the pre-push check. Never merge a pull request. |

The file is linked in [How we work](../../docs/wiki/how-we-work.md).

### The test
It reads every `.md` file under `.claude/skills` and `.claude/agents`, except `other-tools.md`. A name is `haiku`, `sonnet`, `opus` or `fable` in any case, `SendMessage`, or a word in backticks that starts with `create_`, `get_`, `list_`, `send_`, `subscribe_`, `unsubscribe_`, `add_`, `read_` or `edit_`. Each must appear in `other-tools.md` as a whole word. `source_url`, `source_revision`, `outcome_branch` and `status_bucket` are fields, not tools: review keeps their entry.

`fable` is in no skill today; the test looks for it so that a later mention needs an entry.

### The trial
Recommended tool: opencode. Its documentation says that it reads [`AGENTS.md`](https://opencode.ai/docs/rules/), finds [`.claude/skills`](https://opencode.ai/docs/skills/) itself, has [subagents](https://opencode.ai/docs/agents/), can run [local Ollama models](https://opencode.ai/docs/providers/) and takes one prompt [without its screen](https://opencode.ai/docs/cli/). Not run yet.

The prompts and pass conditions are in criterion 9. The model must not be able to write to GitHub: run the tool and its clones in a container, or as a user, that holds no GitHub credentials (no token, `gh` login, stored git credential or SSH key). The tool's log shows the order of what it read and wrote. The pull request names the tool, its version and the model, with what the log showed.

## Slices
1. `AGENTS.md` line, `other-tools.md` with the model and subagent entries, wiki link, test for model names - tests: 1, 3.
2. The other entries, test for tool names - tests: 2, 3, 4, 5, 6, 7 (4 to 7 by review).
3. Trial and pull request text - tests: 8, 9.

All three go in one pull request, this story: a half-filled file would mislead.
