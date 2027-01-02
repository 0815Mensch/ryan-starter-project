[Wiki home](../README.md) / Architecture

# Architecture

| Part | Holds |
|---|---|
| [src/Starter.Core](../../src/Starter.Core) | Logic, without UI or outside systems |
| [tests/Starter.Tests](../../tests/Starter.Tests) | Tests of the logic, the tools, the wiki and the naming rules |
| [tools](../../tools) | Small programs, each started with `dotnet run <file>` from its entry file; some compile in further files: [PR status](../../tools/pr-status/PrStatus.cs), [open PR check](../../tools/check-open-prs/CheckOpenPrs.cs), [word-for-word fix check](../../tools/fix-check/FixCheck.cs), [wait for a long job](../../tools/wait-job/WaitJob.cs), [subagent cost](../../tools/subagent-cost/SubagentCost.cs), [Jira](../../tools/jira/Jira.cs) (the `.cs` files beside it; cloud sessions only, see [setup](setup.md#jira-script-optional-cloud-sessions-only)). [local-bridge](../../tools/local-bridge) is a Python server for a local model |

[Back to wiki home](../README.md)
