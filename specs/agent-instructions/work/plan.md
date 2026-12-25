# Plan
One slice, test first.
1. `tests/Starter.Tests/AgentInstructionsTests.cs`: (a) `CLAUDE.md` text, trimmed of final line break, is `@AGENTS.md` (criterion 2); (b) every `.claude/skills/*/SKILL.md` is a link target in `AGENTS.md` (3). `FindRepoRoot` moves from `WikiTests.cs` to `Repository.cs`, used by both. Run: both fail.
2. `AGENTS.md`: heading "Agent instructions"; the start line and "Local model" section moved from `CLAUDE.md` unchanged; section "Skills": read the file before the work it covers, one link per skill with when (1, 3). `CLAUDE.md` = `@AGENTS.md` (2).
3. `handling-tickets` line 8 and `spec-driven-development` step 1: `AGENTS.md` instead of `CLAUDE.md` (4). `docs/wiki/how-we-work.md` last line: link `AGENTS.md` and `CLAUDE.md`; `docs/wiki/specs.md` and the table in `docs/wiki/testing.md`: rows; README first line mentions `AGENTS.md`.
4. `dotnet test`; `codex debug prompt-input` in the repo root; `claude -p` to see the import works (5). Record both results and the missing Codex model run in the PR description.
