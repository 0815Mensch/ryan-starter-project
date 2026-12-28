---
name: project-setup
description: Use when a session starts in a project copied from the starter (its git remote is not 0815Mensch/ryan-starter-project, or it has none) and the user accepts the setup, or asks for it. Walks the user through docs/setup-guide.md one step at a time.
---

# Project setup

The guide is [docs/setup-guide.md](../../../docs/setup-guide.md). This skill does its steps with the user, in order. Do what this session can do. Ask for the rest.

## Rules

- One step at a time. Say what the step does, do the part you can, report the result in a line or two, then ask for the next step.
- One command at a time, for the user to run. Ask which shell they use (Linux, Git Bash or Windows PowerShell) before giving a command they run. Give a PowerShell form only when it differs.
- Before anything that pushes, overwrites a remote, or deletes a file that is not part of the rename, ask first and wait for a yes.
- Commit only after the user approves the commit.
- Do not change the user's GitHub or claude.ai settings. Explain them and let the user do them.

## Steps

1. **Name.** Ask for the project name: a C# identifier, such as `MyProject`. Confirm it back.
2. **Rename.** Run the rename from guide step 4 in this session: the `grep ... --exclude=setup-guide.md` with `sed` for the text, then the `mv` for the file and folder names. Then run `git status --short | head -40` and tell the user what changed.
3. **Restore and check.** If this session has `dotnet` and `uv`, run `dotnet restore --force-evaluate` and then `sh .githooks/check`, and report the last lines of output. If not, ask the user to run `./install.sh` (Linux) or to install the .NET 10 SDK and uv, then run `sh .githooks/install` and `sh .githooks/check` in Git Bash. Run `sh .githooks/install` here too if `install.sh` was not run. Do not go on past a failing check; find the cause first.
4. **Autocompact.** Ask whether guide step 3 (`/autocompact 200k`) is done in a Haiku session and in a Sonnet session. In a cloud session, ask whether the coordinating session started both and confirmed the 200k window with `get_session`. If not, give the instruction again; the user, or the coordinating session, does it.
5. **Sample.** Ask whether to replace the sample now or later. Replace it only when asked, one file at a time, with the user's content. Guide step 7 lists the files.
6. **Commit.** Ask to commit with the message `Start from the starter project`. On a yes, delete the section "First session (delete when setup is done)" from `AGENTS.md`, including its heading, then run `git add -A && git commit -m "Start from the starter project"`.
7. **Remote and push.** Ask for the repository URL. If a remote already exists, show it and ask whether to keep it; if the user does not keep it, use the new URL with `git remote set-url origin <URL>`. On a yes to pushing, run `git remote add origin <URL>` (if none) and `git push -u origin main`.
8. **Optional settings.** List the guide's step 8 items and ask which the user wants to do now. Tell them the step is theirs.
9. **Finish.** Check that `AGENTS.md` has no "First session" section, and remove it if it does. Tell the user the setup is done and the guide stays in `docs/setup-guide.md`.

If the user stops partway, stop there. The section stays in `AGENTS.md` until step 6, so the next session offers to continue.
