# skill-copy

## Description
Three repositories use the same skills: this starter and two projects started from it. Today each has its own adapted copy, so a rule improved in one is missing in the others, and nobody can see how far apart they are. The shared skills get one original, in the starter's `skills/`. The tool `tools/skill-copy/SkillCopy.cs` copies them, as normal committed files, into `.claude/skills` and `.agents/skills` of all three repositories, records the starter commit they came from, fails when a copy was changed by hand, and brings a project to a newer version with one command that ends in a small pull request. What only one project has lives in one file of its own, which a copy never touches. The tool and the three helper tools that the skills name run in each of the repositories, whatever .NET SDK its root pins.

## Scope

### Words
- **Starter:** this repository. **Project:** a repository that takes its shared skills from the starter; it is one because it has a lock file.
- **Original:** a file under `skills/<skill>/`. **Copy:** the same file under `.claude/skills/<skill>/` and `.agents/skills/<skill>/`. Both copy folders are meant together unless one is named.
- **Shared skill:** a skill under the starter's `skills/`, except `project-rules`. **Own skill:** a skill under this repository's `skills/`. In the starter every skill is its own; in a project only `project-rules` and skills that only this project has.
- **Lock file:** `skills.lock.json` in the root of a project.
- **Tool folder:** a folder directly under `tools/` that holds a `global.json`, the file that lets it start from inside. This spec makes four: `tools/skill-copy`, `tools/pr-status`, `tools/wait-job` and `tools/check-open-prs`. The last three are the **helpers**.
- **Shared code:** `tools/shared`, the code that more than one tool uses. It is not a tool folder: a tool that uses it needs it beside its own folder.
- **Need:** something outside the skills that a shared skill names: a tool folder, with the shared code if it uses it, or a file under `.claude/agents/`, `.claude/hooks/` or `.githooks/`.

### In scope
- The tool with its three commands `copy`, `check` and `update`, and its tests.
- The four tool folders run under any root, and the shared skills start a helper from its folder.
- Moving the starter's skills to `skills/`, with copies in `.claude/skills` and `.agents/skills`.
- `skills/project-rules/`, the one place for what only one repository has, and the line in every shared skill that sends the reader there.
- A shared skill `changing-skills` that says where a rule goes and how it gets back to the starter.
- The "Cost" section in the starter's spec template.
- The first copy into each of the two projects, as stories in those repositories.

### Out of scope
- Copying anything but skills. Tools, hooks, `.claude/settings.json`, `.claude/agents`, CI and the analyzers stay where they are. A project that lacks one a skill names lists it (criteria 27 and 28) and brings it with a story of its own. That holds for this tool's folder and the shared code too: a project copies them from the starter by hand, the first time and when they changed. Whenever it copies the shared code, it copies every tool folder it has that uses the shared code from the same starter commit: they are written for one another.
- `AGENTS.md`, apart from the line of a shared skill that is new or gone (criterion 22). Each repository keeps its own.
- A new project that wants to follow the starter. One started from a copy of the starter owns all its skills, as the starter does. How it starts to follow comes with the first such project.
- A job that notices by itself that a project is behind: `update` is run by hand.
- Checking a project's copies against the starter over the network. `check` works offline, from the lock file. Someone who changes a copy and its hash in the lock file passes it: it guards against mistakes, not intent.
- A newer format of the lock file.
- Submodules, plugins, a second shared repository: decided against by the user.

### Assumptions
- Every machine that runs a tool has the .NET 10 SDK, which a program in one file needs: the PC, the cloud session and the CI of each project.
- The projects reach the starter with `git` over https. The starter is public.
- The tool fits any repository that follows a starter, not only these three, and holds no name of a repository, a tracker or a branch. What stays fixed: a project is on GitHub, its remote is called `origin`, and `gh` is signed in there, because `update` opens the pull request with `gh api`. The starter is on GitHub too, because the description's link that compares two commits is GitHub's. The folders are the ones of the layout (Design).
- The newest version is the newest commit on the starter's default branch. There are no releases or tags.
- `update` is run on a branch made for it, as for any other change.
- A skill's files are text. Line endings do not count as a difference, so a checkout on Windows passes.
- A project that has the wiki test and the test that `AGENTS.md` links every skill has them as the starter gave them.
- Who merges changes in one way only, and that narrows it: [merging.md](../../.claude/skills/coordinating-subagents/merging.md) names the new folders and leaves a pull request from a fork or by another author to the repository's owner (criterion 31). An update that changes `AGENTS.md` is not skills only, so the user merges it.
- The starter's tracker fact stays what its skills say today, GitHub Issues, the default for a project started from it. Whether the starter's own work should name another tracker in a public file is the user's to say, and not part of this spec.

### Decided by the user
- Copies, not a submodule or a plugin. The originals are in a top-level `skills/` folder in the starter. One command updates a project, as a small pull request: `update` opens the pull request itself.
- What only one project has lives in `skills/project-rules/SKILL.md`, and it wins over the shared text.
- One project pins the .NET 8 SDK, which the program it extends needs. It keeps that for its own build and gets the .NET 10 SDK beside it, on the PC and in CI, for all shared scripts: this tool and the three helpers. Each is started from one file in its own folder, the same in all three repositories, so that the command in a shared skill is the same text everywhere. Each tool folder, with the shared code beside it, holds what it takes to run under another root pin.
- The code that the tools repeat stays in one home, `tools/shared` (SFGR-354, in main since 27 Dec 2026), and travels with the tool folders: a project copies it by hand together with them. This tool uses it too.
- This tool stays one tool, with one folder and one command line, and has a file of its own for each of its commands `copy`, `check` and `update`. `tools/skill-copy/SkillCopy.cs` stays the file that is started, with the same command. One file cannot hold the three commands, because the rule that a file has at most 300 lines of code stays.
- The command stands in parentheses, `(cd tools/<name> && dotnet run <Name>.cs)`: a Claude Code session keeps its folder between commands, and after a plain `cd` its next commands would run in the tool folder.
- A rule from anyone but the starter's owner reaches the starter only as a pull request, which only the owner merges. No coordinating session merges a pull request from a fork or by another author.
- The "Cost" section and the colour-vision and high-contrast wording are shared by all three, through the starter; for the wording that is the starter's. "Never listen for fixed keys" is not shared: it stays with the game project, and a project that has the lines today keeps them in its own `project-rules`.
- A tool or the analyzers a project lacks are listed under "Not here yet", not copied by this tool. That stays so now that every tool folder is the same in all three repositories: a project copies a tool folder, and the shared code with it, by hand. Bringing what the skills rely on with the copy too (tool folders, hooks, `.claude/settings.json`, `.claude/agents`, CI and the analyzers), so that a fix in the starter reaches the projects by itself, is a story of its own, SFGR-376. The list is meant to become empty, so that the shared skills just work: every entry has a story and its own pull request in the project, which bring the thing and remove the entry.

## Acceptance criteria

The commands of this tool are run in its folder, and work on the repository that folder is in: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- <command>)`.

### The tool folders (every repository)
- [ ] 1. Given a repository whose root `global.json` pins another SDK, such as .NET 8, or whose root `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props` or `.editorconfig` sets other packages, targets or rules, on a machine that has the .NET 10 SDK, when one of the four tools is started from its folder, `(cd tools/<name> && dotnet run <Name>.cs)`, then it builds and runs as in the starter. No file of a tool folder or of the shared code has to differ between the repositories.
- [ ] 2. Given the starter, then the code of the four tools keeps the starter's build rules, which no longer reach a tool folder: a test builds each tool with them, every code file of its folder and of the shared code it uses, and fails when one is broken.
- [ ] 3. Given wait-job, then the job runs in the root of the repository that the tool's folder is in (the folder that holds `tools/`), not in the tool's folder, so that it finds the repository's files and builds with the SDK that root pins.
- [ ] 4. Given the shared skills, `.claude/agents/check-runner.md` and the specs of the three helpers, then every command in them that starts a helper starts it from its folder, in parentheses as in criterion 1.
- [ ] 37. Given a change in a code file of `tools/skill-copy` other than `SkillCopy.cs`, when `SkillCopy.cs` does not carry the new hash of those files, then a test fails and names the line to write.

### Copies of the originals (every repository)
- [ ] 5. Given originals under `skills/<skill>/`, when `copy` runs, then `.claude/skills/<skill>/` and `.agents/skills/<skill>/` hold the same files with the same content, and no other file. Folders of skills that have no original here are left as they are.
- [ ] 6. Given copies that are all as they should be, when `check` runs, then it prints one line with the number of skills and exits with 0.
- [ ] 7. Given a copy of an original that differs from it or is missing, when `check` runs, then it names the file, says to change the original and run `copy`, and exits with 1. `check` names all problems it finds, not only the first.
- [ ] 8. Given a file under a copy folder that is neither the copy of an original nor listed in the lock file, when `check` runs, then it names the file, says to move it to `skills/` or delete it, and exits with 1.
- [ ] 9. Given two files that differ only in their line endings (CRLF or LF), then they count as the same, in `check`, in `copy` and in the hashes of the lock file.
- [ ] 10. Given the starter, then the original of every skill is under `skills/`, both copy folders hold its copies, and `sh .githooks/check` runs `check`, so the pre-push hook and CI refuse a commit that fails it.

### What only one repository has
- [ ] 11. Given a repository without `skills/project-rules/SKILL.md`, when `check` runs, then it says so and exits with 1.
- [ ] 12. Given the starter, when a `skills/<skill>/SKILL.md` other than the one of `project-rules` lacks the pointer line (Design, "Project rules") directly under its first heading, then `dotnet test` fails and names the file.
- [ ] 13. Given the starter's own `project-rules`, then its "Facts" name the tracker that the handling-tickets skill names today, GitHub Issues, and nothing private; "Not here yet" and "To the starter" are empty; and the handling-tickets skill takes the tracker from `project-rules` instead of from `AGENTS.md`.

### The lock file (a project)
- [ ] 14. Given a project after an `update`, then `skills.lock.json` holds the starter's address, the full id of the starter commit the copies came from, and the SHA-256 of every shared file by its path in the starter.
- [ ] 15. Given a file that the lock file lists and that is missing in a copy folder or does not have that hash there, when `check` runs, then it names the file, says that the change belongs in `project-rules` or in the starter and how to get the file back from git, and exits with 1.

### Update (a project)
- [ ] 16. Given a project without a lock file, when `update <ticket> --from <https address of the starter>` runs, then both copy folders of every shared skill hold the files that skill has at the newest commit of the starter's default branch, and no other file, whatever was there before. Without `--from` it says that it needs one, and changes nothing. Given a lock file, the address is read from it and `--from` is refused: a starter that moved is a change to `source` in the lock file by hand.
- [ ] 17. Given a project with a lock file and a starter whose shared files changed since the recorded commit, when `update <ticket>` runs, then both copy folders hold the starter's shared files, the files and the shared skills that the starter no longer has are gone from them, and the lock file names the new commit.
- [ ] 18. Given any `update`, then the starter's `project-rules` is neither copied nor listed in the lock file, and nothing under the project's `skills/` is written or deleted.
- [ ] 19. Given a starter in which neither a shared file nor the needs (criterion 26) changed since the recorded commit, then `update` prints one line that says so, changes nothing and exits with 0.
- [ ] 20. Given an `update` that wrote files, then they are one commit on the current branch, the branch is pushed with `git push -u origin HEAD`, which works on a branch that was never pushed and lets the pre-push hook run, and a pull request to the default branch of `origin` is opened, whatever its name. Commit and pull request are titled `<ticket> Update the shared skills to <first 7 characters of the starter commit>`. `<ticket>` is what the project's tracker gives: a key such as `ABC-12`, or an issue number, which the title shows as `#12`. The number may be given without its `#`, which a shell would take for the start of a comment.
- [ ] 21. The pull request's description follows the writing-pr-descriptions template and names: the starter commits it goes from and to, with a link that compares them; every skill that is new or gone; the literal result of `check`, as its proof; and the entries the project has under "To the starter". A first copy has no commit to go from: it names the commit it goes to, with a link to it, and every shared skill as new. The lines a tool cannot know start as "Nothing to test by hand" with the diff to look at, "Review: not yet" and "Merge: user". The session that ran `update` is the pull request's author: after its review it sets these lines as writing-pr-descriptions says for any pull request, "Merge: coordinating session may" only where merging.md allows it.
- [ ] 22. Given a shared skill whose `SKILL.md` the project's `AGENTS.md` does not link, then `update` adds its line there: the list line of the starter's `AGENTS.md` that links it, put after the last line that links a skill, or at the end if there is none. Given a shared skill that the update removes, then the line that links it is removed. No other line of `AGENTS.md` changes.
- [ ] 23. Given no ticket, the default branch as the current branch, an uncommitted change or an untracked file, a project with a lock file in which `check` fails (a copy changed by hand is one case), or a starter that cannot be fetched, then `update` gives the reason, for `check` its output, changes nothing and exits with 1.
- [ ] 24. Given a starter address that does not start with `https://`, or that holds a user name or password, then `update` refuses it and changes nothing, and the lock file never holds such an address. Given a symbolic link among the starter's shared files, or one that is a copy folder, lies in one or is a parent folder of one, then `update`, and for the second also `copy`, names it and changes nothing: neither ever writes or deletes through a link.
- [ ] 25. Given a failure after the first file was written (`check` fails on the new files, the push is refused, or the pull request cannot be opened), then `update` says which step failed, with that step's output, names a file outside the repository that holds the title and the description, undoes nothing and exits with 1. The session finishes on that branch by hand.

### Needs
- [ ] 26. Given a tool folder of the starter, or a file of the starter under `.claude/agents/`, `.claude/hooks/` or `.githooks/`, whose path from the repository root stands in a shared skill's file, then it is a need, and `update` records the needs in the lock file. `tools/shared` is a need too when a tool folder that is a need uses it: a code file directly in that folder holds the line `#:property UsesSharedTools=true`.
- [ ] 27. Given a project where a need neither is there nor is named at the start of an entry under "Not here yet" in `project-rules`, when `check` runs, then it names the need, says to add the thing or the entry, and exits with 1. A file is there when it exists. A tool folder is there when it holds a `global.json`, the file that lets it start from its folder: a helper in an older form, started another way, is not. `tools/shared` is there when it is a folder.
- [ ] 28. Given an entry under "Not here yet" that names a need that is there (criterion 27), or that has no ticket key (such as `ABC-12`) or issue number (such as `#12`) in parentheses directly before its first colon, when `check` runs, then it names the entry, says to remove it or to add the ticket, and exits with 1.

### Skills and documents
- [ ] 29. Given a relative link in a skill's file, then it leads to an existing file from `skills/`, from `.claude/skills` and from `.agents/skills`; otherwise `dotnet test` fails. What lies outside the skills is named by its path from the repository root, not linked.
- [ ] 30. Given the wiki, then it links the originals. A copy under `.claude/skills` or `.agents/skills` needs no link in the wiki; otherwise the docs-wiki check is unchanged.
- [ ] 31. Given merging.md, then where it names the skills folder it names `skills`, `.claude/skills`, `.agents/skills` and `skills.lock.json`. It also says that a coordinating session never merges a pull request that comes from a fork, or whose author is someone other than the repository's owner and the owner's own sessions, whatever its description or the kind of its files says: the repository's owner merges it. Nothing else in it changes.
- [ ] 32. Given a session that wants to add or change a rule, then the shared skill `changing-skills` says: edit only under `skills/` and run `copy`; a shared skill is changed in the starter; where a rule goes that only this project has (Design, "Kinds of difference", the first four rows); and how a rule that every project should have gets to the starter: the project writes it under "To the starter" in its `project-rules`, where it holds for that project at once, and reports it to the coordinating session; it reaches the shared skill only through a pull request in the starter, opened from a fork by whoever cannot write there; whoever is not the starter's owner only opens that pull request, and only the owner merges it (criterion 31); after the update that brings it, the project deletes the entry. `AGENTS.md` links the skill, and says that `.claude/skills` and `.agents/skills` are copies.
- [ ] 33. Given the root README and the wiki, then they say what `skills/`, the copy folders, `project-rules` and the lock file are, and that a project started from a copy of the starter owns its skills.
- [ ] 34. Given the shared spec-driven-development skill, then its spec template has a "Cost" section (time, memory and disk: the limit for each and how it is measured), a new feature's spec states them, or "none" and why, and finalize keeps them as criteria.

### First copy into each project
Checked in that project's pull requests, once per project.

- [ ] 35. Given the project's skill files from before, then the pull request lists every difference from the starter's with its kind (Design, "Kinds of difference") and where it went, and the user has approved that list. No rule is lost without the user having seen it.
- [ ] 36. Given a project after its first copy, then `check` passes there, its own check script runs `check`, also in CI, and its shared copies equal the starter's at the recorded commit.

## Design

### Approaches
The projects' skills are adapted copies, so a plain copy would delete their own rules. Three ways to keep them:

| Way | Cost | |
|---|---|---|
| A. Shared files are the same in all three repositories, byte for byte. What only one project has lives in one file of its own, which the shared text sends the reader to | A reader opens one more file per session. Every shared skill carries one fixed line | Chosen |
| B. Placeholders and marked blocks in the shared text, filled in or cut per project from a settings file | The copies differ per project, so two repositories cannot be compared by eye, the check must fill the text in again, and the tool grows a template language | No |
| C. One patch file per project, applied after the copy | Breaks whenever the starter changes text near a patch | No |

A wins because parity is then something anyone can see: the same files with the same hashes. It also makes the check a comparison of hashes.

### Layout, the same in all three repositories

```
skills/<skill>/…            originals this repository owns: edit here, nowhere else
.claude/skills/<skill>/…    copies, written by the tool
.agents/skills/<skill>/…    copies, written by the tool
skills.lock.json            a project only: what came from the starter
tools/<name>/               the four tool folders, the same files everywhere
tools/shared/               the code that more than one tool uses, the same files everywhere
AGENTS.md                   each repository's own; links every skill by its copy in .claude/skills
```

In the starter, `skills/` holds every shared skill and its own `project-rules`. In a project, `skills/` holds its `project-rules` and any skill only it has; the shared skills exist there only as copies. So one rule holds everywhere: what is in `skills/` here is ours to edit, everything else is changed in the starter.

A project cannot have an own skill with the name of a shared one: its copy would have to equal both the original and the hash in the lock file, so `check` fails (criterion 7 or 15) until one of them is renamed.

### The tool folders
Today the helpers are started from the repository root and take the root's `global.json` and build files. Tried on a scratch repository whose root pins .NET 8 and sets its own packages, with the SDKs 8.0.134 and 10.0.116 side by side, and the starter's three helpers copied in:

| Tried | Result |
|---|---|
| A helper started from the root, as today | "Couldn't find a project to run": the pinned SDK does not know a program in one file |
| From its folder, with its own `global.json` only | Runs on .NET 10, but the root's `Directory.Build.props` still reaches it: the build is refused |
| With its own empty `Directory.Build.props`, `Directory.Build.targets` and `Directory.Packages.props` | The helper's `packages.lock.json` is refused, because it lists the root's analyzers. Without that file it builds and runs. The first build took 2 seconds, a later start 0.3 |
| A root `.editorconfig` that turns an analyzer rule into an error | The helper's build fails. With an `.editorconfig` of its own that says `root = true` it passes |
| pr-status from its folder, with a mocked `gh` | Works unchanged: `git` finds the repository from any folder in it |
| check-open-prs from its folder, with two pull requests on a local `origin` | Works unchanged. Its worktree lies outside the tool folder, so the project's check ran there on the pinned SDK, 8.0.134 |
| wait-job from its folder, the job `sh .githooks/check` | The job starts in the tool folder: the check is not found, and `dotnet` there is the tool's 10.0.116, not the project's. Started in the root, the same check built and ran on 8.0.134 |
| A helper's file beside a copy of the starter's rule files | Builds clean. With a brace taken out, the build fails (IDE0011) |
| pr-status as main has it since SFGR-354, with code from `tools/shared`, in a folder with an empty `Directory.Build.targets` | "The name 'GitHub' does not exist in the current context": the empty file is the nearest, so `tools/Directory.Build.targets`, which adds the shared code, is no longer read |
| The folder's own `Directory.Build.targets` adds `../shared/*.cs` | Builds and runs, also together with the line for a second file of the folder |
| A root `.editorconfig` that turns a warning in a file of `tools/shared` into an error | The build fails, also with an `.editorconfig` in `tools/shared`: the build reads only those above the tool folder. With `tools/shared/.editorconfig` named as `EditorConfigFiles` in the tool's `Directory.Build.targets` it passes |
| A second code file in a tool folder, added by one `Compile` line in the folder's `Directory.Build.targets` | `dotnet run <Name>.cs` compiles it too, also when started by its full path from another folder. Beside the rule files, a brace taken out of the second file fails the build (IDE0011) |

Not tried: Windows, the real project and its game.

So every tool folder, with the shared code beside it, is complete and is started from inside:

```
tools/<name>/<Name>.cs
tools/<name>/global.json               asks for the .NET 10 SDK; the nearest one wins when started here
tools/<name>/Directory.Build.props     empty; the nearest one wins, so the root's does not reach the tool
tools/<name>/Directory.Build.targets   the same, unless the tool uses the shared code or has more code files
tools/<name>/Directory.Packages.props  the same
tools/<name>/.editorconfig             root = true, so the root's rules do not reach the tool
tools/shared/*.cs                      the shared code
tools/shared/.editorconfig             root = true; a tool that uses the shared code names this file
```

A tool uses no package, so its folder has no `packages.lock.json`.

pr-status, check-open-prs and skill-copy use the shared code: for starting a program, and for the repository of `origin`. The `Directory.Build.targets` of such a tool has one `Compile` line that adds `../shared/*.cs`, and one line that names `tools/shared/.editorconfig` as `EditorConfigFiles`. `tools/Directory.Build.targets`, which adds the shared code on main today, goes with the second of the two helpers: no tool reads it then. Each tool that uses the shared code keeps the line `#:property UsesSharedTools=true` in the file that is started: the build no longer reads it, but it is how criterion 26 and the test of the hash line know such a tool. The hash line that makes a tool build again after a change in the shared code stays as it is (pr-status, criterion 8).

`tools/skill-copy` holds more code files than `SkillCopy.cs`, the one that is started, because one file would have more than 300 lines of code. `SkillCopy.cs` reads the command line, calls the command and gives its exit code. Each command has its file, `CopyCommand.cs`, `CheckCommand.cs` and `UpdateCommand.cs`. What two commands use is in another file, not in the file of one of them; `update` runs `check` by calling the command itself. A job of its own inside a command, such as fetching the starter or opening the pull request, has its own file too. The folder's `Directory.Build.targets` is therefore not empty: one `Compile` line adds the folder's other code files to the program. The root's file still does not reach the tool, and no file of the folder differs between the repositories.

`dotnet run SkillCopy.cs` builds again only when `SkillCopy.cs` or a build file changed. Tried: after a change in a second file alone, it ran the old program. So `SkillCopy.cs` carries a hash of the folder's other code files in a `#:property` line, as the helpers do for `tools/shared`, and a test keeps it (criterion 37). Without it a machine that built the tool once would go on running the old one after a newer folder was copied in.

What starting from the folder changes for each helper: nothing for pr-status and check-open-prs. wait-job starts its job in the repository root (criterion 3); it knows its own folder, the root is two above. The helpers' other tests go on starting a helper by its full path from a temporary folder, which has no pin.

The starter's build rules no longer reach the tools' code by themselves. A test keeps them (criterion 2). The rows "A helper's file beside a copy of the starter's rule files" and "A second code file in a tool folder" are how: the test builds the tool's code files and those of the shared code it uses beside copies of the root's rule files. It does not take `tools/shared/.editorconfig` along: that file says `root = true` and would keep the starter's rules from the shared code. The rest is for the plan.

A project that has a helper as a project file of its own, as the one that pins .NET 8 has today, replaces it with the starter's folder in that helper's story there. Until then the shared skill's command does not work there, so the helper counts as not there and is listed (criteria 27 and 28).

### Project rules
`skills/project-rules/SKILL.md` exists in every repository and is never copied between them. It is the only place for what one repository has and the others do not.

```markdown
---
name: project-rules
description: Use with every other skill of this project - the facts and the rules that only this project has.
---
# Project rules

## Facts
| Fact | Here |
|---|---|
| Tracker | <its name, with the project key if it has one> |
| <one row for each value a shared skill asks for> | |

## Not here yet
- `<path of a need>` (<ticket>): <what to do instead>
- <something that is not one path, such as the analyzers> (<ticket>): <what to do instead>

## To the starter
- <a rule every project should have, in full, until the starter has it>

## <name of a shared skill>
<rules that add to that skill. One that replaces a shared rule starts with "Instead of" and names it.>
```

A long part may go into another file of that folder, linked from its section.

Every shared `SKILL.md` has this pointer line, directly under its first heading, the same in every skill:

```markdown
**This project:** [project-rules](../project-rules/SKILL.md) is part of this skill. Read its "Facts", "Not here yet" and "To the starter", and its section named like this skill. Where it differs from this file, it wins.
```

The file always exists (criterion 11), so the link works in all three places and the reader never has to probe for it.

### Kinds of difference

| Kind | Examples | What happens |
|---|---|---|
| A name or value | tracker and project key, repository names, names of build artifacts | The shared text says it in general words; the value is a row under "Facts" |
| A rule only this project needs | the mod framework, game hooks only read and pass through, never listen for fixed keys, cost per frame; component and visual tests of one UI framework | The section of `project-rules` named like the skill it adds to. A whole topic of its own becomes an own skill in the project's `skills/` |
| A project switches a shared rule off or replaces it | one tool assumed off | The same section, starting with "Instead of". It loosens a rule, so the user merges it |
| A rule every project should have, only in a project today | a "Cost" section in the spec template (criterion 34 brings this one before the first copy) | "To the starter" in that project until the starter has it, then deleted there (criterion 32) |
| The same rule in other words | colour-vision and high-contrast wording | One wording for all: the starter's, or the project's goes to the starter as the row above. Never both. For colour-vision and high-contrast it is the starter's |
| The starter is ahead | the "Model and effort" table, the brainstorming and debugging skills | Arrives with the copy. Nothing to do |
| The starter is ahead and the rule needs something the project lacks | the reviewer agent type, `tools/pr-status`, `tools/wait-job`, rules marked "(build)" that need the analyzers | The text arrives unchanged. The project names what it lacks under "Not here yet" with its ticket and what to do instead, such as "review checks every rule marked (build)". The entry goes when the project has the thing |

Which kind a difference is gets decided once, in the first copy (criterion 35), and by `changing-skills` for every later change.

### The lock file

```json
{
  "source": "https://github.com/<owner>/<starter>",
  "commit": "<40 hex characters>",
  "files": {
    "skills/reviewing-work/SKILL.md": "<SHA-256>"
  },
  "needs": ["tools/pr-status", ".claude/agents/reviewer.md"]
}
```

A path under `files` stands for both copies. A hash is taken over the file's bytes with every CRLF read as LF. The starter has no lock file: all its copies are checked against its originals.

A path stands in a skill's file when it is there as a whole: no letter, digit, `-` or `_` follows it. So `tools/pr-status/PrStatus.cs` in a text names the need `tools/pr-status`. An entry under "Not here yet" names a need when it starts with that path in backticks.

### Commands
- `copy`: for each skill under `skills/`, makes both copy folders of that skill equal to it. Offline.
- `check`: criteria 6 to 9, 11, 15, 27 and 28. Offline, read only. It hashes about sixty small files, so it costs well under a second once the tool is built.
- `update <ticket> [--from <address>]`, in this order:
  1. Stops for criterion 23, before anything is fetched.
  2. Fetches the starter's default branch into a temporary folder with `git`, and stops for criteria 19 and 24. Up to here nothing in the checkout has changed.
  3. Writes the shared files into both copy folders, the lines in `AGENTS.md` and the lock file.
  4. Runs its own `check`, commits, pushes with `git push -u origin HEAD` and opens the pull request with `gh api`. A failure from step 3 on leaves everything as it is (criterion 25).

  The session that ran it then finishes the pull request like any other: review and proof.

  The tool asks git for what differs between repositories: the starter's address comes from `--from` and then from the lock file, the project's owner and name from the address of `origin`, and both default branches from the remotes.

The first copy has no lock file, so `check` is not asked in step 1 and nothing counts as changed by hand: the adapted files of a shared skill are replaced (criterion 16). They stay in git's history and show in the pull request.

A need that is new in the starter and that the project neither has nor lists makes `check` fail in step 4. The session adds the entry and its ticket on that branch and finishes by hand, or adds the entry first in a pull request of its own and runs `update` again.

### First copy into a project
Two pull requests per project, by a session in that project:

1. **Its own rules.** Compare each of its skill files with the starter's (`git diff --no-index`). Sort every difference into a kind, in a table in the pull request for the user to approve (criterion 35). Copy the tool's folder and `tools/shared` from the starter by hand, and with them, from the same starter commit, every other tool folder the project has that uses the shared code. Write `skills/project-rules/` with facts, sections, "Not here yet" and "To the starter", move skills only this project has to `skills/`, run `copy`, and add the line for `project-rules` to `AGENTS.md`. Make ready what the second pull request needs: the .NET 10 SDK on the machine and in CI, and, if the project has the wiki test, the change of criterion 30 in it. The old adapted files stay for now, and `check` is not yet part of the project's check.
2. **The copy.** `update <ticket> --from <starter>`, then in the same pull request: run `check` from the project's check script (criterion 36).

Rules found for "To the starter" become tickets for the starter. Each entry under "Not here yet" gets its story in the project's tracker.

### What else changes in the starter
- The specs of pr-status, wait-job and check-open-prs name the new command; wait-job's gets criterion 3.
- docs-wiki spec and its test: copies need no wiki link (criterion 30). The test goes on checking the links in all three folders, which proves criterion 29.
- reviewing-work, writing-code-well and handling-tickets: their links to files under `.claude/agents/` leave the skills folder and become paths.
- handling-tickets, merging.md, `AGENTS.md`, the root README, `docs/wiki/how-we-work.md`: criteria 13 and 31 to 33.

### Security
The starter is public and its text steers every session in the projects, so nothing arrives unseen: an update is a pull request that shows each changed line. `update` brings only files of skills, writes them only into the two copy folders, and runs nothing it fetched. Code, this tool's too, reaches a project only through that project's own pull requests. Addresses and names are passed to `git` and `gh` as arguments, never through a shell, and after `--`. The lock file holds only an https address without a user name or password (criterion 24).

### Tests
In `tests/Starter.Tests`, as for the helpers: the program is run on temporary git repositories, one as the starter and one as `origin`, with `gh` mocked. The tool takes only https addresses, so a test points an https address at its local starter with git's own `url.<folder>.insteadOf` setting, given through the environment.

For criterion 1 a test copies the tool folder and the shared code into a temporary repository whose root pins an SDK the machine does not have and whose root build files would break the tool, and starts it from its folder. It needs no .NET 8 SDK. For criterion 3 the job prints its folder.

The projects carry no tests of the tools.

## Slices
One pull request and one story each; the coordinating session makes the stories. Slice 1 comes first: it brings what the tests of slices 2 to 4 use and the `.editorconfig` of the shared code. Slice 2 follows it, because it removes `tools/Directory.Build.targets`. Slices 3 and 4 need only slice 1. The projects' stories for the helpers can start after slices 1 to 3.

1. pr-status runs from its folder under any root - tests: 1, 2 and 4 for pr-status
2. check-open-prs runs from its folder under any root - tests: 1, 2 and 4 for check-open-prs
3. wait-job runs from its folder under any root and starts its job in the root - tests: 3, and 1, 2 and 4 for wait-job
4. `copy`, in a tool folder that starts under any root - tests: 5, 37, and 1 and 2 for skill-copy
5. `check` for originals and their copies - tests: 6, 7
6. `check` names a file that belongs to no original - tests: 8 without a lock file
7. Line endings do not count - tests: 9 without a lock file
8. The originals move to `skills/`, with copies in both folders, `check` in `.githooks/check`, the wiki and the links. One pull request, because the starter's check fails with any part missing - tests: 10, 29, 30
9. merging.md names the new folders and leaves a pull request from a fork or by another author to the owner - tests: 31
10. `project-rules` in the starter, and `check` asks for the file - tests: 11, 13
11. The pointer line in every shared skill - tests: 12
12. The `changing-skills` skill - tests: 32
13. "Cost" in the starter's spec template - tests: 34
14. README and wiki - tests: 33
15. `check` with a lock file - tests: 15, and 8 and 9 with a lock file
16. `update --from` writes the shared files and the lock file of a first copy - tests: 14, 16
17. `update` from a lock file: changed and removed files and skills - tests: 17, 18
18. `update` with nothing new - tests: 19
19. `update` stops before it changes anything - tests: 23
20. `update` refuses an unsafe address, and with `copy` a symbolic link - tests: 24
21. `update` adds and removes lines in `AGENTS.md` - tests: 22
22. `update` commits, pushes and opens the pull request - tests: 20
23. The pull request's description - tests: 21
24. `update` fails after it wrote files - tests: 25
25. `update` records the needs, the shared code among them - tests: 26, and 19 for a need that is new or gone
26. `check` asks for every need - tests: 27
27. `check` asks every "Not here yet" entry for its ticket and for a missing thing - tests: 28
28. First copy into the first project, two pull requests there - tests: 35, 36
29. First copy into the second project, two pull requests there - tests: 35, 36
