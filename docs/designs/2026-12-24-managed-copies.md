[Wiki home](../README.md) / [Designs](../wiki/designs.md) / Managed copies

# Managed copies: one original, two followers

## In short
- The **starter holds the original** of every shared skill and build rule.
- The mod and the app hold **exact copies**. A test refuses a copy that was changed by hand.
- What is special to a project moves to **its own files**, so the shared files can be the same everywhere.
- A rule is changed once, in the starter. Each project then gets one small update pull request.

## The problem today
All three repos hold the same skills, copied by hand. 9 of the 12 skill files already differ, for three reasons:

| Why they differ | Example | What to do |
|---|---|---|
| Other words for the same rule | "the issue tracker" and "Jira" | Use the starter's words |
| A rule only this project needs | "Our own hotkeys ship unbound" | Move it to the project's own file |
| Forgotten copy | The "Cost" part of a spec is in the mod and missing in the starter | Bring it into the starter |

## Options

| Option | Good | Bad | |
|---|---|---|---|
| Real GitHub forks | Known button, "Sync fork" | A fork follows the whole repo, sample code and README too, so updates conflict. GitHub offers no fork inside one account, and all three repos belong to the same one | No |
| Claude Code plugin | Made for sharing skills | [Cloud sessions do not add](https://code.claude.com/docs/en/plugins/loading) a plugin source that a repo names. Does not cover build rules | No |
| Git submodule | Always exact | Each clone and each CI run needs access to a second private repo | No |
| **Managed copies** | Plain files, work everywhere, also offline. Every update is a normal pull request | A small copy command and a test to maintain | **Yes** |

## How it works

**Shared: the same in all three repos**
- `.claude/skills`, except `project-rules`, and `.claude/hooks`
- `.editorconfig`, `CodeMetricsConfig.txt` (new in SFGR-211) and a new `Shared.props` with the common build settings
- `.githooks/pre-push`, `.githooks/install` and their test

**Own: each project keeps its version**
- A new skill `project-rules`: tracker and ticket keys, word list, product rules such as hotkeys. The shared skills point to it.
- `Directory.Build.props`: .NET version and other own settings; it loads `Shared.props`
- `src/.editorconfig` or `tests/.editorconfig`: exceptions of this project
- `.githooks/check`, CI and `install.sh`

**A change to a shared rule**
1. A pull request in the starter. You merge it.
2. The copy command runs in the mod and in the app, and opens one update pull request in each. It copies the shared files and notes the starter's commit and a checksum per file in `shared-files.lock`.
3. You merge the two updates.

**Staying up to date**
- By hand: a test in each project compares the shared files with the checksums. If one was changed there, it fails and says "change this in the starter".
- By age: when the coordinating session starts, it compares the noted commit with the starter's main and opens the update if it is behind.

A good idea that comes up in the mod or the app takes the same way: first the starter, then the update.

## Steps, if you say yes
1. Starter: bring in what only the mod and the app have and all should have, and make the skills point to `project-rules`.
2. Starter: `Shared.props`, the copy command and the test.
3. Mod, then app: move own rules to `project-rules`, take the first update.

Each step is one or more small pull requests with their own story.

## Your decisions
1. **Managed copies as described?** I suggest yes.
2. **When do updates come?** I suggest after each merged change in the starter, collected if several come on one day.
3. **Who merges an update pull request?** I suggest you, as today. The coordinating session could do it later, because the test proves that it is only a copy.
