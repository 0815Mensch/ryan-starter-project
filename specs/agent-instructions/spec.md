# Agent instructions

## Description
The project's instructions were in `CLAUDE.md`, which other coding tools do not read. They are in `AGENTS.md`, so they hold for any model and tool.

## Acceptance criteria
- [x] 1. Given the repo root, then `AGENTS.md` holds all instructions `CLAUDE.md` held, worded so that they hold for any model and tool.
- [x] 2. Given `CLAUDE.md`, then its whole content, apart from the final line break, is `@AGENTS.md`; otherwise `dotnet test` fails.
- [x] 3. Given a tool that does not load skills, then `AGENTS.md` says to read a skill's file before the work it covers, and links every `SKILL.md` under `.claude/skills` with when it applies; a skill without a link fails `dotnet test`.
- [x] 4. Given the skills and the wiki, then where they name the file holding the project's instructions, they name `AGENTS.md`.
- [x] 5. Given a coding tool other than Claude Code, started in the repo, then the text of `AGENTS.md` is in what it sends to its model; the pull request says what was run and what could not be.
