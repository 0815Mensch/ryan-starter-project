[Wiki home](../README.md) / Testing

# Testing

Run all tests with `dotnet test`. CI and the pre-push hook run [the same check](../../.githooks/check).

| Check | Where |
|---|---|
| Unit tests | [tests/Starter.Tests](../../tests/Starter.Tests) |
| Lock files, build, tests | [CI workflow](../../.github/workflows/ci.yml) |
| Wiki: no broken relative link, every `.md` file listed | [WikiTests](../../tests/Starter.Tests/WikiTests.cs), [spec](../../specs/docs-wiki/spec.md) |
| `CLAUDE.md` only imports `AGENTS.md`, which links every skill | [AgentInstructionsTests](../../tests/Starter.Tests/AgentInstructionsTests.cs), [spec](../../specs/agent-instructions/spec.md) |
| Copied superpowers skills unchanged upstream: monthly, or started by hand. GitHub turns the schedule off after 60 days without activity. After a red run, review the changes and update `reviewed` in the script | [workflow](../../.github/workflows/upstream-skills.yml), [script](../../.github/check-superpowers.sh), [spec](../../specs/upstream-skills/spec.md) |
| The pre-push hook | `sh .githooks/test-pre-push.sh`, by hand after changing it |
| The merge guard | `sh .claude/hooks/test-block-merge.sh`, by hand after changing it |

[Writing code well](../../.claude/skills/writing-code-well/SKILL.md) says which test layer a change needs.

[Back to wiki home](../README.md)
