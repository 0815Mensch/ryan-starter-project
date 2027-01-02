# Plan: run keys and the stop line of the briefs (SFGR-261)

Design: The key drops the IDs behind `opus`, `sonnet` and `haiku`: every subagent runs on its session's model (`CLAUDE_CODE_SUBAGENT_MODEL_FORCE`, a local role's proxy), whose ID the key already holds, so `SubagentIds` goes. The key reads every file with CR LF as LF, as `Workspace.CopyWithLf` copies it, in `RunKey.cs` (`Copies/Workspace.cs` is changed by PR 337). The two briefs lose the ambiguous design as a reason to stop. Every stored run's key changes once, so stored results count as outdated.

Slices:
1. Only the models a run uses are in its key - tests: 11
2. The key ignores the checkout's line endings - tests: 11
3. The briefs' stop line - tests: 35, 50

Files: `ModelBench/Running/RunKey.cs`, `ModelBench/Running/RunKeys.cs`, `spec-writer.md`, `writer-skills.md`, `ModelBench.Tests/` (`RunKeyTests.cs`, `LocalRunKeyTests.cs`, `ReferenceKeyTests.cs`, `LaunchSurfaceTests.cs` and the brief tests). `README.md` line 38 ("subagent models" as a part of the key) is left to PR 337: the PR description names the change it needs.

Steps:
- [ ] Slice 1
- [ ] Slice 2
- [ ] Slice 3
