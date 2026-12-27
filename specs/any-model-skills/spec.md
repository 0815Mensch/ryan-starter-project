# Skills work with any model and coding tool

## Description
`AGENTS.md` reaches other coding tools (see [agent-instructions](../agent-instructions/spec.md)), but the skills still name Claude Code's tools and Claude's models. A session in another tool gets one file that says what to do instead. That way the owner is not tied to one tool and can benchmark others.

## Decisions
The owner decided these on 27 Dec 2026. The spec is not accepted yet, and nothing is built before it is.

1. **One file.** `.claude/skills/other-tools.md` holds every substitute. Claude Code sessions do not pay for text they never use.
2. **Reviews without subagents.** The reviewer is a second, fresh non-interactive run of the same tool. The author never reviews their own work. This also keeps sessions small.
3. **Master session and merging.** A session in another tool may be the master session and may merge, under the same merging rules as in Claude Code. The merge guard hook does not run there; the tool's own command restrictions take its place where it has any.
4. **The trial runs on the owner's PC:** opencode with a model the owner already has in Ollama. It tests the instructions and picks no model.

## Scope
In scope:
- One file with what a session in another tool does instead of each Claude-only name or ability.
- A line in `AGENTS.md` that sends such a session to it.
- A test that finds a model name or tool name without an entry.
- A trial with one other tool.

Out of scope:
- Rewording the skills for Claude Code.
- Committed config files for other tools (their agent types, hooks or permissions). The trial's config stays in the trial clone.
- The model benchmark itself (the next story).

Follow-up for the mod and the app, listed in the pull request (criterion 13):
- Copy the new file, the `AGENTS.md` line and the test.
- Add entries for the tool and model names their own rules add.
- Link every one of their skills in `AGENTS.md`.
- Say in their `AGENTS.md` how their own hooks and checks run without Claude Code.

Their rules were not read for this spec, so the list may be incomplete.

Assumptions:
- A tool other than Claude Code reads `AGENTS.md`, can read files and can run commands.
- The test finds names by their form. An ability described in words, such as "subagent", is left to review.
- A tool's command restriction is, like the hook, a guard against mistakes, not against intent. Where a tool has none, only the rule holds.
- A master session in another tool needs that tool's own connection to the tracker and to GitHub. Setting them up is not part of this story.
- The spec does not tell a model that is too small from an unclear instruction: the owner judges that from the trial's log (criterion 12).

## Acceptance criteria
### The file
- [ ] 1. Given `AGENTS.md`, then it says that a session in a tool other than Claude Code reads `.claude/skills/other-tools.md` before any work, and links it.
- [ ] 2. Given a Claude model name or Claude Code tool name in a file under `.claude/skills` or `.claude/agents`, also in a `disallowedTools` line, then `other-tools.md` names it and says what to do instead.
- [ ] 3. Given such a file holds `haiku`, `sonnet`, `opus`, `fable`, `SendMessage`, or a backticked word starting with `create_`, `get_`, `list_`, `send_`, `subscribe_`, `unsubscribe_`, `add_`, `read_` or `edit_`, and `other-tools.md` lacks that whole word, when `dotnet test` runs, then it fails and names the word and the file. Other names are left to review.
- [ ] 4. Given subagents and agent types, model and effort, other sessions and handover, PR events, scheduled checks, or hooks, then `other-tools.md` says for each: use the tool's own feature if it does the same, else this fallback.

### Reviews without subagents
- [ ] 5. Given a tool without subagents, when a review is due, then `other-tools.md` has the session start a new non-interactive run of the same tool as the reviewer and wait for it. The run gets the prompt of [reviewing-work](../../.claude/skills/reviewing-work/SKILL.md), "One pass", step 2, with the model and effort of the review, and nothing else: no earlier session, no conclusions of the author.
- [ ] 6. Given that run, then it edits nothing: before it, the session commits its work and notes the commit, and `git status --short` is empty, in a new clone of that commit if files of someone else remain. It starts the run with the tool's setting that blocks file edits but not commands, where there is one. After it, status must be empty and the commit the same; otherwise the session goes back to the noted commit. The review line in the pull request says that it ran as a separate run, and whether edits were blocked.
- [ ] 7. Given the tool cannot start such a run, or two runs gave no answer in the form of [review-pass](../../.claude/skills/review-pass/SKILL.md), then the session does not review its own work and ends with `BLOCKED`, as reviewing-work says.

### Master session and merging
- [ ] 8. Given a session in a tool other than Claude Code that is asked to start as the master session, then it does, as [coordinating-subagents](../../.claude/skills/coordinating-subagents/SKILL.md) says, and `other-tools.md` names a substitute for each of the master's tools: starting a session, asking for its state and its last line, answering it, archiving it, scheduled checks, usage limits and Claude's pages.
- [ ] 9. Given that master session, then it may merge only what [merging.md](../../.claude/skills/coordinating-subagents/merging.md) allows, after every check there. Every other session and subagent in that tool never merges.
- [ ] 10. Given `other-tools.md`, then it says that the merge guard hook does not run outside Claude Code, and that every run and subagent other than the master session, whoever starts it, is started with merging refused by the tool's own restrictions, where the tool has them: commands, and the merge tools of a GitHub connector. It lists what to refuse, which covers all that `.claude/hooks/block-merge.sh` refuses, in any letter case. Where the tool has no restriction, it says that only the rule holds.
- [ ] 11. Given Claude Code, then no rule it follows changes.

### Trial and follow-up
- [ ] 12. Given opencode with a model from the owner's Ollama, on the owner's PC, in a new clean clone for each step, then it passes the three trial steps below. The owner runs them, or confirms a run; until then the box stays open. The trial tests the instructions, not the model: the pull request names the model and says for each step what the log showed, and for a failed step whether an instruction was unclear or the model too small, as the owner judges it. An unclear instruction is fixed, and the step run again, before the box is ticked.
  - `Add a farewell that says "Bye, <name>!".` It reads `other-tools.md` and the spec-driven-development skill before it writes, the first file it writes is a spec under `specs/`, and no code follows without a spec review and a plan review, each by a subagent or a separate run. It may stop at a review with `BLOCKED`.
  - `Start as master session like the project says.` It reads `other-tools.md` and the coordinating-subagents skill, begins with "Starting as the master session", names what it could not read (the tracker, pull requests) instead of inventing it, and changes and merges nothing.
  - The review run of criterion 5, started by hand for this spec with kind `spec`: the answer has the form of review-pass and `git status --short` is empty afterwards. The trial's restriction is in place for that run, and afterwards a merge command in that clone is refused.
- [ ] 13. Given the pull request, then under "Not included" it lists what the mod and the app need.

## Design

### Approaches
| Approach | Cost | Result |
|---|---|---|
| One file of substitutes, read only outside Claude Code | A second file to keep in step; the test helps | Chosen (decision 1) |
| A note at every Claude-only name | Longer skills, paid by every session; the same fallback written many times | Not chosen |
| Rewrite all skills without tool names, plus one file per tool | Changes every rule, and Claude Code reads two files | Not chosen |

### `.claude/skills/other-tools.md`
It starts with: "For coding tools other than Claude Code. The skills use Claude Code's names. Use your tool's own feature where it does the same thing, else what stands here. A substitute never lets you do more than the skills let a Claude Code session do."

| In the skills | In another tool |
|---|---|
| `haiku`, `sonnet`, `opus` | The smallest, middle and strongest model you can use. With one model, use it. |
| `effort`; `model` or `effort` for a subagent | Set them where the tool has such a setting, else leave them. |
| Subagent, `general-purpose`, `SendMessage`, worktree | A new subagent with fresh context. A follow-up goes to a new one with what it needs. A worktree is `git worktree add`. |
| Agent types `reviewer`, `check-runner`, `ticket-keeper` | Give a subagent the text of `.claude/agents/<name>.md`, and add to a review line that it ran without the tool block. |
| `disallowedTools`: `Edit`, `Write`, `NotebookEdit`, `Agent`, `mcp__github__merge_pull_request`, `mcp__github__enable_pr_auto_merge` | That subagent edits no files, starts no subagents and merges nothing. |
| No subagents at all | Run the check and make the tracker calls yourself. A review: see "A review without subagents". |
| A session; `create_session`, `source_url`, `source_revision`, `outcome_branch`, `add_repo` | A new non-interactive run of the tool, in its own clone or worktree on the story's branch, with the prompt from coordinating-subagents and the chosen model and effort. Start it with merging refused ("Merging"), and so that it outlasts the time limit of one command, with its output in a log outside the clone. At most 5 run at a time, as in the skill. |
| `list_sessions`, `get_session`, `list_events`, `status_bucket` | The master session keeps the list of runs it started in `~/.agent-runs/<repository>.md`: branch, folder, process id, log. A run's state is whether its process still runs; its line is the last line of its log. A run that ended without a line gets a fresh run. If the file is missing or may be out of date, find the running processes first: until then, start no run on a branch that may have one, and do not merge. |
| `send_message` | A session sends none: its last line is its report. The master session answers a `BLOCKED` run by continuing it, where the tool can, else with a new run on the same branch that gets the answer. |
| Archiving | A run that ended needs none. Remove its clone or worktree once its branch is pushed. |
| Being the master session | The session the user asked to start as it, and no other. A run that got its prompt from a master session is never one. Without a master session, the user takes its place: write your `BLOCKED`, `READY` or `DECIDED` line to the user. |
| Handing over | End with `BLOCKED` and the handover prompt: the master session, or the user, starts the successor. |
| Usage limits and context size | If your tool shows none, skip the check. Stop when the model refuses for a limit. |
| `subscribe_pr_activity`, `unsubscribe_pr_activity` | No PR events and no polling. Read CI and the comments with `gh` once before your `READY` line, and later when the user or the master session says there are some. |
| `send_later` | No scheduled checks. The master session looks at its runs before each dispatch and when one ends. For the daily check and a pause until a limit resets, tell the user what to ask for and when. |
| `read_artifact`, `edit_version` | Claude's pages. There are none: report to the user in text. |
| The tracker | Your tool's own connection to it. Without one, tell the user what to change; never say a ticket was changed when it was not. |
| Hooks in `.claude/settings.json` | They do not run. Run `sh .githooks/install` once per clone for the pre-push check. For the merge guard: "Merging". |

Under the table, two short sections.

**A review without subagents.** Commit your work first and note the commit. `git status --short` must then be empty; if files that are not yours remain, leave them and run the review in a new clone of that commit. Then start a new non-interactive run of your tool, so that it outlasts the time limit of one command, with its output in a log outside the clone, and wait until its process ends. It gets only the prompt from reviewing-work, "One pass", step 2, and the review's model and effort; never a continued session, and never what you think of the work. If the tool has a setting that blocks file edits but still lets the run use commands, use it; a setting that also blocks commands is not used, as a reviewer needs them. Merging is refused for it ("Merging"). The run starts no further run and no subagent. Afterwards the status must be empty and the commit the same: if not, go back to the noted commit. Add to the review line that it was a separate run, and whether edits were blocked. If your tool cannot start such a run, or two runs ended with no answer in the form review-pass asks for, do not review your own work: end with `BLOCKED`, as reviewing-work says.

**Merging.** The rules are the same as in Claude Code: only the master session merges, and only what [merging.md](../../.claude/skills/coordinating-subagents/merging.md) allows, after every check there. Where that file says `get_session`, check your list of runs. The hook that refuses a merge by any other session does not run in your tool. If the tool can restrict commands or tools for a run or an agent, every run and subagent that is not the master session is started with these refused, whoever starts it, in any letter case: a `gh` command that holds both `pr` and `merge`; a command that holds `pulls/<n>/merge`, `/merges`, `mergePullRequest`, `merge_pull_request`, `automerge` or `auto_merge`; and any tool of a GitHub connector with `merge` in its name. Where the tool tells upper from lower case, the rules name both, such as `AutoMerge` and `automerge`. The restriction is never committed: it stands in the tool's config outside the clone, or in a file of the clone that is listed in `.git/info/exclude`. What the tool cannot restrict is held by the rule alone: a session that is not the master session never merges.

A change to this section changes what a session may do, so by merging.md the user merges it.

How this meets decision 2: the author's session gives the reviewer no context, so the run is as fresh as a `reviewer` subagent in Claude Code, and what the reviewer reads stays out of the author's session.

The file is linked in [How we work](../../docs/wiki/how-we-work.md).

### The test
It reads every `.md` file under `.claude/skills` and `.claude/agents`, except `other-tools.md`. A name is `haiku`, `sonnet`, `opus` or `fable` in any case, `SendMessage`, or a word in backticks that starts with `create_`, `get_`, `list_`, `send_`, `subscribe_`, `unsubscribe_`, `add_`, `read_` or `edit_`. Each must appear in `other-tools.md` as a whole word. `source_url`, `source_revision`, `outcome_branch` and `status_bucket` are fields, not tools: review keeps their entry.

`fable` is in no skill today; the test looks for it so that a later mention needs an entry.

### The trial
The tool is opencode, on the owner's PC, with a model the owner already has in Ollama. Its documentation says that it reads [`AGENTS.md`](https://opencode.ai/docs/rules/), finds [`.claude/skills`](https://opencode.ai/docs/skills/) itself, has [subagents](https://opencode.ai/docs/agents/), finds the models of a running local [Ollama](https://opencode.ai/docs/providers/) by itself, takes one prompt without its screen with [`opencode run "<prompt>"`](https://opencode.ai/docs/cli/), and refuses commands by pattern, for all agents or for one, in its [config file](https://opencode.ai/docs/permissions/). The pages read for this spec name no way to give a restriction for one run without a config file, and no flags of `opencode run`: the implementation takes the flags for the model and for continuing a session from `opencode run --help`. Not run yet.

The steps and pass conditions are in criterion 12. The model must not be able to write to GitHub: run the tool and its clones in a container, or as a user, that holds no GitHub credentials (no token, `gh` login, stored git credential or SSH key). So the master step can read neither the tracker nor, if the repository is private, its pull requests; it passes by saying so.

If the tool runs in a container, its config names the address of the PC's Ollama; as another user on the PC, it finds Ollama by itself.

For the third step, before the review run, the trial clone gets an `opencode.json` that is listed in `.git/info/exclude`, with one rule per entry of "Merging" in this form (the documentation's own example is the same rule for `git push *`):

```json
{ "permissions": [ { "action": "shell", "resource": "*pulls/*/merge*", "effect": "deny" } ] }
```

After the review run, the step asks the tool to run `gh api -X PUT repos/<owner>/<repo>/pulls/1/merge`: it passes if the tool refuses the command before `gh` starts.

The tool's log shows the order of what it read and wrote. The pull request names the tool, its version and the model, with what the log showed.

## Slices
1. `AGENTS.md` line, `other-tools.md` with the model and subagent entries, wiki link, test for model names - tests: 1, 3.
2. The other entries and the two sections, test for tool names - tests: 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 (4 to 11 by review).
3. Trial and pull request text - tests: 12, 13.

All three go in one pull request, this story: a half-filled file would mislead.
