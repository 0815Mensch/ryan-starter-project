[Wiki home](../README.md) / Features and specs

# Features and specs

A spec holds a feature's description and acceptance criteria, in `specs/<feature>/spec.md`. A ticked box is fulfilled and tested.

| Spec | Feature |
|---|---|
| [Greeting](../../specs/greeting/spec.md) | The sample feature |
| [Project setup](../../specs/project-setup/spec.md) | The first session sets up a copied project, in C# or another language |
| [PR status](../../specs/pr-status/spec.md) | One script prints the state of every open pull request, or of those named by number |
| [Build rules](../../specs/build-rules/spec.md) | Warnings, wrong format, wrongly formed names, missing braces, `var` instead of a type, and long, complicated or leftover code fail the build |
| [Check open PRs](../../specs/check-open-prs/spec.md) | Every open pull request that is ready and not from a fork, or those named by number, is checked against current main in one call |
| [Docs wiki](../../specs/docs-wiki/spec.md) | This wiki and its check |
| [Pre-push hook](../../specs/pre-push-hook/spec.md) | A push that would fail in CI is refused locally |
| [Wait job](../../specs/wait-job/spec.md) | A long job runs without a session watching all its output |
| [Install](../../specs/install/spec.md) | One script sets up a fresh Linux machine |
| [Local bridge](../../specs/local-bridge/spec.md) | The local model server tells the client why it refuses a call |
| [Model benchmark](../../specs/model-bench/spec.md) | Which model can be trusted with which ticket, and what it costs (not built yet) |
| [Local benchmark scoring](../../specs/local-bench-scoring/spec.md) | The local model benchmark's scorers of text answers, code answers and searches refuse wrong answers |
| [Jira script](../../specs/jira/spec.md) | Search, read, create, edit, move, comment and assign Jira tickets with one command each; cloud sessions only |
| [Upstream skills](../../specs/upstream-skills/spec.md) | A monthly check says when superpowers changed a copied skill |
| [Agent instructions](../../specs/agent-instructions/spec.md) | Instructions for any coding assistant live in `AGENTS.md` |
| [Skill copy](../../specs/skill-copy/spec.md) | Not built yet: the shared skills get one original here and are copied into the projects, and the tools run under any pinned .NET SDK |
| [Analyzer migration](../../specs/analyzer-migration/spec.md) | Partly built: moving the build rules off SonarAnalyzer, compared in the [rule table](../../specs/analyzer-migration/rules.md) |

[Back to wiki home](../README.md)
