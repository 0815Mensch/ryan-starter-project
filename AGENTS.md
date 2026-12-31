# Agent instructions

For any coding assistant and model working in this repository.

"Start as master session like the project says": load the skill `coordinating-subagents` and begin with "Starting as the master session". The rules are in `.claude/skills`.

## First session (delete when setup is done)

- If the git remote is not `0815Mensch/ryan-starter-project` (compare without case), or there is none, read the section "First reply" of [project-setup](.claude/skills/project-setup/SKILL.md) before your first reply, and follow it.

## Keep calls small

- Every call re-reads the whole context, so read only the part of a file you need.
- Trim command output at the source: `tail`, `--jq`, or `git diff --stat` first.
- Combine independent commands in one call.
- Do not read again what you already know.
- Do not poll or sleep for something that will notify you.

## Models

- Every session or agent this project starts gets a named model (a session also gets an effort). A reviewer's model and effort are set as reviewing-work step 1 says; otherwise read only the "Model and effort" section of [coordinating-subagents](.claude/skills/coordinating-subagents/SKILL.md), without loading the skill. An agent whose file in `.claude/agents` already sets its model is the exception.

## Dispatched sessions

A session that a coordinating session started for one piece of work:

- Start the session's name with its PR number as soon as it has one.
- Never work around a refusal. Never force-push.
- Write no text between tool calls. The only text you write is the last line below, and, in brainstorming, its questions and design (brainstorming, "Agree").
- Send no messages to the coordinating session: no progress, no list of what was tried, no subagent reports. The Proof of testing and the review table stay as reviewing-work requires. Your last turn ends with one line, and nothing follows it: `READY <PR URL>; <what matters, such as a split or a decision, if any>` (once per PR, again after a later change), `BLOCKED <what you need, such as a question you cannot go on without>` (the answer comes by `send_message`), or `DECIDED <what the user decided>`.
- Subscribe to your PR (`subscribe_pr_activity`) when you open it, take it over or work on it again. Just before READY, unsubscribe (`unsubscribe_pr_activity`) and stay unsubscribed.
- Schedule no checks (no `send_later`): comments that come after your READY are read at the coordinating session's daily check.
- Every subagent that writes gets a worktree.

## Skills

The rules of this project are skills, one folder each in `.claude/skills`. Your tool may not find or load them by itself. Before any work a line below names, read that file and follow it; "load a skill" means the same. Files it links belong to it.

- [brainstorming](.claude/skills/brainstorming/SKILL.md) (this one, not a plugin's): a request leaves open what to build or how, before a spec.
- [coding-guidelines](.claude/skills/coding-guidelines/SKILL.md): writing, changing or reviewing code, or splitting work into pull requests.
- [coordinating-subagents](.claude/skills/coordinating-subagents/SKILL.md): acting as, or asked to start as, the coordinating (master) session.
- [debugging](.claude/skills/debugging/SKILL.md) (this one, not a plugin's): anything fails or behaves unexpectedly, before a fix.
- [handling-pr-feedback](.claude/skills/handling-pr-feedback/SKILL.md): answering review comments or watching a pull request.
- [handling-tickets](.claude/skills/handling-tickets/SKILL.md): creating, splitting, describing, updating or moving an issue.
- [project-setup](.claude/skills/project-setup/SKILL.md): a project copied from the starter, its first session, setup steps (see First session above).
- [review-pass](.claude/skills/review-pass/SKILL.md): running one review pass, as reviewing-work says.
- [reviewing-work](.claude/skills/reviewing-work/SKILL.md): anything needs a review, or before calling a pull request ready.
- [spec-driven-development](.claude/skills/spec-driven-development/SKILL.md): building, changing, fixing or refactoring code, urgent requests too.
- [writing-code-well](.claude/skills/writing-code-well/SKILL.md): before and while writing code.
- [writing-plans](.claude/skills/writing-plans/SKILL.md): writing the implementation plan for a spec, before code.
- [writing-pr-descriptions](.claude/skills/writing-pr-descriptions/SKILL.md): opening or updating a pull request, writing a commit message, or writing test steps.

## Local model (only where its tools exist)

- Where the `local-coder` tools exist (a PC with `.mcp.json` and `tools/local-bridge`), read the section "For the coding agent" of [docs/wiki/local-model.md](docs/wiki/local-model.md) at the start of the session, and follow it. Cloud sessions do not have these tools: work as usual there.
