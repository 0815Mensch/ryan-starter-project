[Wiki home](../README.md) / [Designs](../wiki/designs.md) / Managed copies

# Managed copies: one original, two followers

## In short
- The **starter holds the original** of every shared skill and build rule.
- The mod and the app hold **exact copies**. A test catches a copy that was changed by accident.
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
- `.claude/skills`, except `project-rules`; `.claude/hooks` and `.claude/settings.json`, which turns the hooks on
- `.editorconfig`, `.gitattributes`, `CodeMetricsConfig.txt` (new in SFGR-211) and a new `Shared.props` with the common build settings
- `.githooks`, except `check`
- a new wiki page that lists the shared skills; each project's `how-we-work.md` links it instead of listing them

**Own: each project keeps its version**
- A new skill `project-rules`: tracker, word list, product rules such as hotkeys, extra test layers. If it says something else than a shared skill, `project-rules` wins, except on merging.
- `Directory.Build.props`: .NET version, analyzer level and other own settings. It loads `Shared.props` first, so it can override it.
- `src/.editorconfig` or `tests/.editorconfig`: exceptions of this project
- `.githooks/check`, CI and `install.sh`

**A change to a shared rule**
1. A pull request in the starter. You merge it.
2. A Claude session that can read the starter runs the copy command for the mod and for the app, and opens one update pull request in each. The command also notes the starter's commit and a checksum per file in `shared-files.lock`.
3. You merge the two updates.

**Staying up to date**
- Changed by accident: a test in each project compares the shared files with the checksums. It fails and says "change this in the starter".
- Too old: when the coordinating session starts, it compares the noted commit with the starter's main and opens the update if it is behind.

A good idea that comes up in the mod or the app takes the same way: first the starter, then the update.

## Steps, if you say yes
1. Starter: bring in what only the mod or the app has and all should have. That includes the app's `.githooks/install`, which keeps a pre-push hook you already have; the starter's version would overwrite it. Then make the skills point to `project-rules`.
2. Starter: `Shared.props`, the copy command and the test.
3. Mod, then app: move own rules to `project-rules`, take the first update. The mod's `build-rules.yml` also watches the new shared build files.

Each step is one or more small pull requests with their own story.

## Your decisions
1. **Managed copies as described?** I suggest yes.
2. **When do updates come?** I suggest after each merged change in the starter, collected if several come on one day.
3. **Who merges an update pull request?** I suggest you, as today. The test alone does not prove a pure copy, because the pull request also changes the checksums. If the coordinating session should merge updates one day, it must first compare every shared file with the starter itself.

## Rules for whoever builds it
- **Copying:** the command also deletes shared files that the starter deleted or renamed. If it cannot reach the starter, it stops and changes nothing.
- **Test:** it needs no network. It also fails for a missing file and for an extra file in a shared folder, except the project's own `project-rules` and `.githooks/check`. Line endings do not count, because Windows may change them. Without a `shared-files.lock` it fails too; only the starter has none and leaves the test out.
- **Reading `project-rules`:** every shared skill that has project parts names it. `review-pass` and `writing-code-well` always load it, so that reviewers check these rules too.
- **Starter:** its own `project-rules` is a short template: GitHub Issues, no product rules.
- **New project:** it starts with the starter's files, and the copy command writes its first `shared-files.lock`. Shared files never contain the name `Starter`, because the README's rename would change them.
