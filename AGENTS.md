# Agent instructions

For any coding assistant and model working in this repository.

"Start as master session like the project says": load the skill `coordinating-subagents` and begin with "Starting as the master session". The rules are in `.claude/skills`.

## First session (delete when setup is done)

- If the git remote is not `0815Mensch/ryan-starter-project` (or there is none), read [docs/first-session.md](docs/first-session.md) before your first reply, and follow it.

## Keep calls small

- Every call re-reads the whole context, so read only the part of a file you need.
- Trim command output at the source: `tail`, `--jq`, or `git diff --stat` first.
- Combine independent commands in one call.
- Do not read again what you already know.
- Do not poll or sleep for something that will notify you.

## Skills

The rules of this project are skills, one folder each in `.claude/skills`. Your tool may not find or load them by itself. Before any work a line below names, read that file and follow it; "load a skill" means the same. Files it links belong to it.

- [brainstorming](.claude/skills/brainstorming/SKILL.md) (this one, not a plugin's): a request leaves open what to build or how, before a spec.
- [coding-guidelines](.claude/skills/coding-guidelines/SKILL.md): writing, changing or reviewing code, or splitting work into pull requests.
- [coordinating-subagents](.claude/skills/coordinating-subagents/SKILL.md): acting as, or asked to start as, the coordinating (master) session.
- [debugging](.claude/skills/debugging/SKILL.md) (this one, not a plugin's): anything fails or behaves unexpectedly, before a fix.
- [handling-pr-feedback](.claude/skills/handling-pr-feedback/SKILL.md): answering review comments or watching a pull request.
- [handling-tickets](.claude/skills/handling-tickets/SKILL.md): creating, updating or moving an issue.
- [project-setup](.claude/skills/project-setup/SKILL.md): a project copied from the starter, its first session, setup steps (see First session above).
- [review-pass](.claude/skills/review-pass/SKILL.md): running one review pass, as reviewing-work says.
- [reviewing-work](.claude/skills/reviewing-work/SKILL.md): anything needs a review, or before calling a pull request ready.
- [spec-driven-development](.claude/skills/spec-driven-development/SKILL.md): building, changing or fixing code, urgent requests too.
- [writing-code-well](.claude/skills/writing-code-well/SKILL.md): before and while writing code.
- [writing-plans](.claude/skills/writing-plans/SKILL.md): writing the implementation plan for a spec, before code.
- [writing-pr-descriptions](.claude/skills/writing-pr-descriptions/SKILL.md): opening or updating a pull request, or writing test steps.

## Local model (only where its tools exist)

- Where the `local-coder` tools exist (a PC with `.mcp.json` and `tools/local-bridge`), read the section "For the coding agent" of [docs/wiki/local-model.md](docs/wiki/local-model.md) before your first call, and follow it. Cloud sessions do not have these tools: work as usual there.
