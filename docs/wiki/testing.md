[Wiki home](../README.md) / Testing

# Testing

Run the .NET tests with `dotnet test` and the Python tests with
`uv run --directory tools/local-bridge --locked python -m unittest`. CI and the pre-push hook run
[the same check](../../.githooks/check), which runs both.

A push that changes only the text of documents (`.md` files under `.claude/skills`, `docs` or `specs`, or at the top of the repository) runs only the .NET tests of [tests/Starter.Tests](../../tests/Starter.Tests), through [`.githooks/check-docs.sh`](../../.githooks/check-docs.sh), when everything else already passed the check. The pre-push hook says so when it does this.

| Check | Where |
|---|---|
| Unit tests | [tests/Starter.Tests](../../tests/Starter.Tests) |
| Python tests | [tools/local-bridge](../../tools/local-bridge), run by the check |
| Shell scripts, hooks, lock files, build, .NET and Python tests | [CI workflow](../../.github/workflows/ci.yml) |
| Wiki: no broken relative link, every `.md` file listed | [WikiTests](../../tests/Starter.Tests/WikiTests.cs), [spec](../../specs/docs-wiki/spec.md) |
| `CLAUDE.md` only imports `AGENTS.md`, which links every skill | [AgentInstructionsTests](../../tests/Starter.Tests/AgentInstructionsTests.cs), [spec](../../specs/agent-instructions/spec.md) |
| Copied superpowers skills unchanged upstream: monthly, or started by hand. GitHub turns the schedule off after 60 days without activity. After a red run, review the changes and update `reviewed` in the script | [workflow](../../.github/workflows/upstream-skills.yml), [script](../../.github/check-superpowers.sh), [spec](../../specs/upstream-skills/spec.md) |
| Shell scripts and hooks: no shellcheck finding, with the pinned version it downloads | [`.githooks/check-shell.sh`](../../.githooks/check-shell.sh), run by the check, [spec](../../specs/pre-push-hook/spec.md) |
| The pre-push hook | [`.githooks/test-pre-push.sh`](../../.githooks/test-pre-push.sh), run by the check |
| The merge guard | [`.claude/hooks/test-block-merge.sh`](../../.claude/hooks/test-block-merge.sh), run by the check |
| The check: quiet when green, fails with a message | [`.githooks/test-check.sh`](../../.githooks/test-check.sh), run by the check |

[Writing code well](../../.claude/skills/writing-code-well/SKILL.md) says which test layer a change needs.

[Back to wiki home](../README.md)
