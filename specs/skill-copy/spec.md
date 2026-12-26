# skill-copy

## Description
Three repositories use the same skills: this starter and two projects started from it. Today each has its own adapted copy, so a rule improved in one is missing in the others, and nobody can see how far they are apart. The shared skills get one original, here in `skills/`. `dotnet run tools/skill-copy/SkillCopy.cs` copies them, as normal committed files, into `.claude/skills` and `.agents/skills` of all three repositories, records the starter commit they came from, fails when a copy was changed by hand, and brings a project to a newer version with one command that opens a small pull request. What only one project has lives in one file of its own, which a copy never touches.

## Scope

### Words
- **Starter:** this repository. **Project:** a repository that takes its shared skills from the starter; it is one because it has a lock file.
- **Original:** a file under `skills/<skill>/`. **Copy:** the same file under `.claude/skills/<skill>/` and `.agents/skills/<skill>/`. Both copy folders are meant together unless one is named.
- **Shared skill:** a skill whose original is in the starter and that the projects get. **Own skill:** a skill whose original is in this repository's `skills/`. In the starter every skill is its own; in a project only `project-rules` and skills that only this project has.
- **Lock file:** `skills.lock.json` in the root of a project.
- **Need:** a file outside the skills that a shared skill names, such as a tool.

### In scope
- The tool with its three commands `copy`, `check` and `update`, and its tests.
- Moving the starter's skills to `skills/`, with copies in `.claude/skills` and `.agents/skills`.
- `skills/project-rules/`, the one place for what only one repository has, and the line in every shared skill that sends the reader there.
- A shared skill `changing-skills` that says where a rule goes and how it gets back to the starter.
- The first copy into each of the two projects, as stories in those repositories.

### Out of scope
- Hooks, `.claude/settings.json`, `.claude/agents`, `AGENTS.md`, CI and the tools other than this one: they stay where they are and are not copied. A project that lacks one a skill names says so (criteria 24 to 26).
- A job that notices by itself that a project is behind.
- Checking a project's copies against the starter over the network. `check` works offline, from the lock file. Someone who changes a copy and its entry in the lock file passes it: it guards against mistakes, not intent.
- A newer format of the lock file.
- Submodules, plugins, a second shared repository: decided against by the user.

### Assumptions
- Both projects build with the .NET 10 SDK, which a program in one file needs, and reach the starter with `git` over https. The starter is public.
- A project lists its skills in its own `AGENTS.md`. A new shared skill needs a line there, written by hand in the update's pull request; the description of that pull request names each new skill.
- Who merges does not change: [merging.md](../../.claude/skills/coordinating-subagents/merging.md) only names the new folders. An update that brings the tool's own files is not skills only, so the user merges it.
- The newest version is the newest commit on the starter's `main`. There are no releases or tags.
- A skill's files are text. Line endings do not count as a difference, so a checkout on Windows passes.

### Open questions for the user
Each has the default this spec uses until answered.

1. Is one file per repository, `skills/project-rules/SKILL.md`, the right home for everything only that project has, and may it win over the shared text? Default: yes.
2. When a project lacks a tool or the analyzers a shared skill names, is it enough to list that under "Not here yet" with what to do instead, or must the project get the tool before it gets the skill? Default: listing is enough, and the list is meant to become empty.
3. The spec template's "Cost" section, the colour-vision and high-contrast wording, and "never listen for fixed keys": shared by all three, or only in the project that has them? Default: Cost and the wording become shared through the starter, the key rule stays with the game project.
4. Is running `update` by hand enough, or should a project find out by itself that it is behind? Default: by hand.

## Acceptance criteria

The commands are run as `dotnet run tools/skill-copy/SkillCopy.cs -- <command>` in the root of a clone.

### Copies of the originals (every repository)
- [ ] 1. Given originals under `skills/<skill>/`, when `copy` runs, then `.claude/skills/<skill>/` and `.agents/skills/<skill>/` hold the same files with the same content, and no other file. Folders of skills that have no original here are left as they are.
- [ ] 2. Given copies that are all as they should be, when `check` runs, then it prints one line with the number of skills and exits with 0.
- [ ] 3. Given a copy of an original that differs from it or is missing, when `check` runs, then it names the file, says to change the original and run `copy`, and exits with 1. All problems are named, not only the first.
- [ ] 4. Given a file under a copy folder that is neither the copy of an original nor listed in the lock file, when `check` runs, then it names the file, says to move it to `skills/` or delete it, and exits with 1. `copy` and `update` never delete such a file outside the skill folders they write.
- [ ] 5. Given two files that differ only in their line endings (CRLF or LF), then they count as the same, in `check`, `copy` and the lock file.
- [ ] 6. Given the starter, then `sh .githooks/check` runs `check`, so the pre-push hook and CI refuse a commit that fails it.

### What only one repository has
- [ ] 7. Given a repository without `skills/project-rules/SKILL.md`, when `check` runs, then it fails and says so.
- [ ] 8. Given `skills/project-rules/SKILL.md` with a `##` heading that is not "Facts", "Not here yet", "To the starter" or the name of a shared skill, when `check` runs, then it fails and names the heading. Shared skills are the ones in the lock file, or in the starter all other skills under `skills/`.
- [ ] 9. Given the starter, when a `skills/<skill>/SKILL.md` other than the one of `project-rules` lacks the pointer line (Design, "Project rules"), then `check` fails and names the file.
- [ ] 10. Given the starter's own `project-rules`, then it holds the starter's facts (tracker: GitHub Issues), "Not here yet" and "To the starter" are empty, and the handling-tickets skill takes the tracker from it instead of from `AGENTS.md`.
- [ ] 11. Given any `update`, then it never copies or lists the starter's `project-rules`, and never writes or deletes the project's.
- [ ] 12. Given a project whose `skills/` holds a skill with the name of a shared skill, when `check` runs, then it fails and names it: a project adds to a shared skill in `project-rules`, it does not replace it.

### The lock file (a project)
- [ ] 13. Given a project after an `update`, then `skills.lock.json` holds the starter's address, the full id of the starter commit the copies came from, the SHA-256 of every shared file by its path in the starter, and the needs.
- [ ] 14. Given a copy of a shared file that is missing or does not have the hash in the lock file, when `check` runs, then it names the file, says that the change belongs in `project-rules` or in the starter and how to get the file back from git, and exits with 1.
- [ ] 15. Given a project, then the tool's own files under `tools/skill-copy/` are in the lock file and are checked and updated like a shared skill's files, at the same path.

### Update (a project)
- [ ] 16. Given a starter whose shared files changed since the recorded commit, when `update <ticket key>` runs, then a branch from the current `origin/main` holds one commit in which both copy folders have the starter's shared files, files the starter no longer has are gone, and the lock file names the new commit; the branch is pushed and a pull request to `main` is opened, titled `<ticket key> Update the shared skills to <first 7 characters of the commit>`. The branch is `skills-update-<those 7 characters>` unless `--branch <name>` gives another.
- [ ] 17. The checkout, its branches and its uncommitted files stay unchanged: the work is done in a temporary worktree, which is removed, also after a failure.
- [ ] 18. The pull request's description follows the writing-pr-descriptions template and names: the starter commits it goes from and to, with a link that compares them; every shared file added, changed or removed; every new skill, as it needs a line in `AGENTS.md`; the literal result of `check`; and the entries the project still has under "To the starter".
- [ ] 19. Given no shared file and no need changed since the recorded commit, then it prints one line that says so, exits with 0, and creates no branch or pull request.
- [ ] 20. Given a copy on `origin/main` that the lock file lists and that is missing or does not have its hash (changed by hand), then `update` names the file, changes nothing and exits with 1, with `--replace` too.
- [ ] 21. Given a file in a place the update would write or remove that the lock file does not list and that differs from what the starter has (the first copy, or a file added by hand to a shared skill's folder), then `update` names each such file, changes nothing and exits with 1. With `--replace` it writes or removes them.
- [ ] 22. Given a project without a lock file, then `update` needs `--from <https address or local folder of the starter>` and says so without it. With a lock file, the address is read from it and `--from` replaces it.
- [ ] 23. Given no ticket key, a starter that cannot be fetched, a branch of that name that already exists here or on `origin`, or a `git` or `gh` that fails, then one line gives the reason and it exits with 1. If it fails before the push, no branch or commit is left. If the push or the pull request fails, the branch is kept and named.

### Needs
- [ ] 24. Given a file the starter has under `tools/`, `.claude/agents/`, `.claude/hooks/` or `.githooks/` whose path from the repository root stands in a shared skill's file, then it is a need and `update` records it in the lock file. The tool's own files are not needs.
- [ ] 25. Given a project where a need is neither a file nor named at the start of an entry under "Not here yet" in `project-rules`, when `check` runs, then it fails and says to add the file or the entry. Given an entry that names a file the project has, then it fails and says to remove the entry.
- [ ] 26. Given a newer starter with a need the project neither has nor lists, then `update` names it, changes nothing and exits with 1.

### Safety
- [ ] 27. Given a starter address that is neither an `https://` address nor an existing local folder, then `update` refuses it. Given a symbolic link among the starter's shared files, then `update` refuses and names it. Nothing fetched from the starter is run: the tool that runs is the one in the project.

### Skills and documents
- [ ] 28. Given a relative link in a shared skill's file, then it leads to an existing file from `skills/`, from `.claude/skills` and from `.agents/skills`; otherwise `dotnet test` fails. What lies outside the skills is named by its path from the repository root, not linked.
- [ ] 29. Given the wiki, then it links the originals. A copy under `.claude/skills` or `.agents/skills` needs no link in the wiki; otherwise the docs-wiki check is unchanged.
- [ ] 30. Given a session that wants to add or change a rule, then the shared skill `changing-skills` says: edit only under `skills/` and run `copy`; a shared skill is changed in the starter; and for each kind of difference in Design, "Kinds of difference", where it goes. `AGENTS.md` links it, and says that `.claude/skills` and `.agents/skills` are copies.
- [ ] 31. Given a rule that every project should have and only a project has today, then `changing-skills` says how it gets back: the project writes it under "To the starter" in its `project-rules`, where it holds for that project, and reports it to the coordinating session; a pull request in the starter adds it to the shared skill; after the update that brings it, the project deletes the entry.
- [ ] 32. Given merging.md, then where it names the skills folder it names `skills`, `.claude/skills`, `.agents/skills` and `skills.lock.json`, and nothing else in it changes.
- [ ] 33. Given the root README and the wiki, then they say how a new project follows the starter (keep `skills/project-rules`, remove the other originals, run `update --from`) and what `skills/`, the copy folders and the lock file are.

### First copy into each project
Checked in that project's pull requests, once per project.

- [ ] 34. Given a project after its first copy, then `check` passes there, its own check script runs `check`, and its shared copies equal the starter's at the recorded commit.
- [ ] 35. Given the project's skill files from before, then the pull request lists every difference from the starter's with its kind (Design, "Kinds of difference") and where it went, and the user has approved that list. No rule is lost without the user having seen it.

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
tools/skill-copy/           the tool; in a project a checked copy of the starter's
```

In the starter, `skills/` holds every shared skill and its own `project-rules`. In a project, `skills/` holds its `project-rules` and any skill only it has; the shared skills exist there only as copies. So one rule holds everywhere: what is in `skills/` here is ours to edit, everything else is changed in the starter.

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
| Tracker | <GitHub Issues, or Jira with its project key> |
| Repositories | <owner/name of each> |
| Build artifact | <name, or none> |

## Not here yet
- `<path of a tool>`: <what to do instead>
- <something that is not one file, such as the analyzers>: <what to do instead>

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

The file always exists, so the link works in all three copy places and the reader never has to probe for it.

### Kinds of difference

| Kind | Examples | What happens |
|---|---|---|
| A name or value | tracker and project key, repository names, names of build artifacts | The shared text says it in general words; the value is a row under "Facts" |
| A rule only this project needs | the mod framework, game hooks only read and pass through, cost per frame; component and visual tests of one UI framework | The section of `project-rules` named like the skill it adds to. A whole topic of its own becomes an own skill in the project's `skills/` |
| A project switches a shared rule off or replaces it | one tool assumed off | The same section, starting with "Instead of". It loosens a rule, so the user merges it |
| A rule every project should have, only in a project today | a "Cost" section in the spec template | "To the starter" in that project until the starter has it, then deleted there (criterion 31) |
| The same rule in other words | colour-vision and high-contrast wording | One wording for all: the starter's, or the project's goes back to the starter as the row above. Never both |
| The starter is ahead | the "Model and effort" table, the brainstorming and debugging skills | Arrives with the copy. Nothing to do |
| The starter is ahead and the rule needs something the project lacks | the reviewer agent type, `tools/pr-status`, `tools/wait-job`, rules marked "(build)" that need the analyzers | The text arrives unchanged. The project names what it lacks under "Not here yet" with what to do instead, such as "review checks every rule marked (build)". A missing file is found by the tool (criteria 24 to 26); the entry goes when the project has it |

Which kind a difference is gets decided once, in the first copy (criterion 35), and by `changing-skills` for every later change.

### The lock file

```json
{
  "source": "https://github.com/<owner>/<starter>",
  "commit": "<40 hex characters>",
  "files": {
    "skills/reviewing-work/SKILL.md": "<SHA-256>",
    "tools/skill-copy/SkillCopy.cs": "<SHA-256>"
  },
  "needs": ["tools/pr-status/PrStatus.cs"]
}
```

A path under `skills/` stands for both copies; a path under `tools/skill-copy/` for the file at that path. A hash is taken over the file's bytes with every CRLF read as LF. The starter has no lock file: its copies are checked against its originals.

### Commands
- `copy`: for each skill under `skills/`, makes both copy folders of that skill equal to it. Offline, no git.
- `check`: everything in criteria 2 to 5, 7 to 9, 12, 14, 15 and 25. Offline, read only. It hashes about a hundred small files, so it costs well under a second once the tool is built.
- `update <ticket key> [--from <address>] [--branch <name>] [--replace]`: fetches the starter's `main` into a temporary folder with `git`, stops for criteria 20, 21, 26 and 27, then works in a temporary worktree of `origin/main` as check-open-prs does: writes the shared files and the lock file, runs `check`, commits, pushes with plain `git push` so that the pre-push hook runs, and opens the pull request with `gh api`. The session that ran it then finishes the pull request like any other: review, proof, the `AGENTS.md` line for a new skill.

### Back to the starter
A session in a project cannot change a shared skill there: it has no original. It writes the rule under "To the starter", where it is binding for that project at once, and reports it. The coordinating session opens a ticket for the starter; the pull request there changes the original and runs `copy`. Each project's next `update` brings the rule, its description lists what is still under "To the starter", and the session deletes the entry that arrived.

### First copy into a project
Two pull requests per project, by a session in that project:

1. **Its own rules.** Compare each of its skill files with the starter's (`git diff --no-index`). Sort every difference into a kind, in a table in the pull request for the user to approve. Add the tool's two files by hand, write `skills/project-rules/` with facts, sections, "Not here yet" and "To the starter", move skills only this project has to `skills/`, and run `copy`. The old adapted files stay for now.
2. **The copy.** `update <ticket key> --from <starter> --replace`, then in the same pull request: run `check` from the project's check script and add the missing lines to `AGENTS.md`.

Rules found for "To the starter" become tickets for the starter.

### What else changes in the starter
- docs-wiki spec and its test: copies need no wiki link (criterion 29); the link check now also proves criterion 28.
- reviewing-work: its link to `reviewer.md` leaves the skills folder and becomes the path `.claude/agents/reviewer.md`.
- handling-tickets, merging.md, `AGENTS.md`, the root README, `docs/wiki/how-we-work.md`: criteria 10, 30, 32 and 33.

### Security
The starter is public and its text steers every session in the projects, so nothing arrives unseen: an update is a pull request that shows each changed line. The tool copies files and runs none of them (criterion 27). Addresses and names are passed to `git` and `gh` as arguments, never through a shell, and after `--`.

### Tests
In `tests/Starter.Tests`, as for the other tools: the program is run on temporary git repositories, one as the starter and one as `origin`, with `gh` mocked. The projects carry no tests of the tool: its files there are checked copies.

## Slices
One pull request and one story each; the coordinating session makes the stories.

1. `copy` and `check` for originals and their copies - tests: 1, 2, 3, 4, 5
2. Originals move to `skills/`, copies in both folders, `check` in `.githooks/check`, wiki and links - tests: 6, 28, 29, 32
3. `project-rules`, the pointer line and their checks - tests: 7, 8, 9, 10
4. The `changing-skills` skill - tests: 30, 31
5. `check` with a lock file - tests: 12, 14, 15
6. `update` up to the commit on its branch - tests: 11, 13, 17, 19, 20, 21, 22, 27
7. `update` pushes and opens the pull request - tests: 16, 18, 23
8. Needs - tests: 24, 25, 26
9. README and wiki - tests: 33
10. First copy into the first project, two pull requests there - tests: 34, 35
11. First copy into the second project, two pull requests there - tests: 34, 35
