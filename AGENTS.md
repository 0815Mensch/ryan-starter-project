# Agent instructions

For any coding assistant and model working in this repository.

"Start as master session like the project says": load the skill `coordinating-subagents` and begin with "Starting as the master session". The rules are in `.claude/skills`.

## First session (delete when setup is done)

This applies only when the git remote of this repository is not `0815Mensch/ryan-starter-project` (compare without case), or when there is no remote. In the starter itself, skip this section.

- In your first reply, offer the setup, unasked, and link the guide. Once the project is on GitHub, link it as a full URL: `https://github.com/<owner>/<repo>/blob/main/docs/setup-guide.md`, where `<owner>/<repo>` comes from `git remote get-url origin`. Before that (no remote, or nothing pushed yet), link the file `docs/setup-guide.md` in this repository and say that the GitHub link works after the first push.
- If the user accepts, load the project-setup skill and follow it.
- The project-setup skill deletes this section before the first commit of the project, so the pushed project no longer offers setup.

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

A session on a PC with the `local-coder` server (`.mcp.json`, `tools/local-bridge`) has these tools. Cloud sessions do not: there, work as usual.

- Before reading whole files, look with `search_codebase`. Run `index_codebase` first, and again after files changed.
- Search with `paths_only` when the place is enough.
- Hand routine work to `ask_local_llm`: file summaries, log reading, boilerplate, small isolated functions. Name files in `files` (with `repo_path`); pasting their text costs what delegating should save.
- The model knows nothing of this project. For code, pass `skills=["coding-guidelines"]`, so the server attaches the rules.
- Delegate: finding something in a log or a long file, summaries, a first look for simple bugs, plain records and other boilerplate.
- Do not delegate: working out what code does when run, parsers and other logic, code that has to follow the project rules. Which work a model may take is decided by its benchmark, `docs/wiki/local-model.md`.
- Leave thinking off: it makes answers much slower.
- Its output is a draft from a small model. Check it against the code before using it; it never replaces a review, a test or a decision.
- Never put secrets into a prompt.
- At the end of a coding session, or when asked to free video memory, call `unload_local_llm`.
