# Agent instructions

## Description
The project's instructions are in `CLAUDE.md`, which other coding tools do not read. They move to `AGENTS.md`, so they hold for any model and tool.

## Scope
In: `AGENTS.md`, `CLAUDE.md`, the places that name `CLAUDE.md` as the home of instructions, a test.
Out: making the skills' Claude-specific steps (subagents, forked review) work elsewhere, copying skills to other folders, other projects.
Assumption: "tested with another tool" means that tool really loads the instructions; if no model can be reached from the build machine, the loaded prompt is the proof and the missing model run is stated.

## Acceptance criteria
- [ ] 1. Given the repo root, then `AGENTS.md` holds all instructions `CLAUDE.md` held, worded so that they hold for any model and tool.
- [ ] 2. Given `CLAUDE.md`, then its whole content, apart from the final line break, is `@AGENTS.md`; otherwise `dotnet test` fails.
- [ ] 3. Given a tool that does not load skills, then `AGENTS.md` says to read a skill's file before the work it covers, and links every `SKILL.md` under `.claude/skills` with when it applies; a skill without a link fails `dotnet test`.
- [ ] 4. Given the skills and the wiki, then where they name the file holding the project's instructions, they name `AGENTS.md`.
- [ ] 5. Given a coding tool other than Claude Code, started in the repo, then the text of `AGENTS.md` is in what it sends to its model; the pull request says what was run and what could not be.

## Design
`CLAUDE.md` is one import line, which Claude Code resolves. `AGENTS.md`: a neutral title, the start line and local model section as they are (the Skills part says what loading a skill means), plus a short "Skills" list. Two facts in `WikiTests`-style tests in a new `AgentInstructionsTests.cs`.
Other tool: Codex CLI, `codex debug prompt-input`, needs no account.

## Slices
1. `AGENTS.md`, `CLAUDE.md`, test, references, wiki rows - tests: criteria 1-5.
