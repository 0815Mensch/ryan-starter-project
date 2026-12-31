---
name: project-setup
description: Use when a session starts in a project copied from the starter (its git remote is not 0815Mensch/ryan-starter-project, or it has none) and the user accepts the setup, or asks for it. Walks the user through docs/setup-guide.md one step at a time.
---

# Project setup

The guide is [docs/setup-guide.md](../../../docs/setup-guide.md). This skill does its steps with the user, in order. Do what this session can do. Ask for the rest.

## First reply (section "First session" of AGENTS.md)

Read this when the git remote is not `0815Mensch/ryan-starter-project` (compare without case), or there is none. In the starter itself, skip it.

- In your first reply, offer the setup, unasked, and link the guide. Once the project is on GitHub, link it as a full URL: `https://github.com/<owner>/<repo>/blob/main/docs/setup-guide.md`, where `<owner>/<repo>` comes from `git remote get-url origin`. Before that (no remote, or nothing pushed yet), link the file `docs/setup-guide.md` in this repository and say that the GitHub link works after the first push.
- If the user accepts, follow the steps below.

## Rules

- One step at a time. Say what the step does, do the part you can, report the result in a line or two, then ask for the next step.
- One command at a time, for the user to run. Ask which shell they use (Linux, Git Bash or Windows PowerShell) before giving a command they run. Give a PowerShell form only when it differs.
- Before anything that pushes, overwrites a remote, or deletes a file that is not part of the rename, ask first and wait for a yes.
- Commit only after the user approves the commit.
- Do not change the user's GitHub or claude.ai settings. Explain them and let the user do them.

## Steps

1. **Language and framework.** Ask for both before you change any file. For C#, go on with step 2. For another language, propose one formatter, one linter and one test runner, each with a one-line reason, and go on only after the user confirms them.
2. **Name.** Ask for the project name: a C# identifier, such as `MyProject`, in every language, because the .NET tests of the helper scripts carry it. Confirm it back.
3. **Rename.** Run the rename from guide step 4 in this session: the `grep ... --exclude=setup-guide.md` with `sed` for the text, then the `mv` for the file and folder names. Then run `git status --short | head -40` and tell the user what changed.
4. **Restore and check.**
   - If this session has `dotnet` and `uv`, run `dotnet restore --force-evaluate` and then `sh .githooks/check`, and report the last lines of output.
   - If not, ask the user to run `./install.sh` (Linux) or to install the .NET 10 SDK and uv, then run `sh .githooks/install` and `sh .githooks/check` in Git Bash.
   - Run `sh .githooks/install` here too if `install.sh` was not run.
   - Do not go on past a failing check; find the cause first.
5. **Autocompact.** Ask whether guide step 3 (`/autocompact 200k`) is done in a Haiku session and in a Sonnet session. In a cloud session, ask whether the coordinating session started both and confirmed the 200k window with `get_session`. If not, give the instruction again; the user, or the coordinating session, does it.
6. **Sample.**
   - Ask whether to replace the sample now or later.
   - Replace it only when asked, one file at a time, with the user's content.
   - Guide step 7 lists the files.
   - For another language, ask this after step 9 instead, about the new sample and the other files on that list, and then ask to commit and push what changed, and report the result of the `build` run.
7. **Commit.** Ask to commit with the message `Start from the starter project`. On a yes, delete the section "First session (delete when setup is done)" from `AGENTS.md`, including its heading, and delete the section "First reply" from this skill's file, including its heading, then run `git add -A && git commit -m "Start from the starter project"`.
8. **Another language (skip for C#).**
   - Do the guide's section [Another language](../../../docs/setup-guide.md#another-language) in its order, with the confirmed tools.
   - Before you delete or replace files, list them and wait for a yes.
   - Offer to remove the model benchmark, and remove it only on a yes.
   - The setup counts as done only after the new check passed, it failed for each of the three broken lines, both reviews are clean and the `build` run on GitHub passed.
9. **Remote and push.**
   - For another language, push only after step 8's commit passed both reviews.
   - Ask for the repository URL.
   - If a remote already exists, show it and ask whether to keep it; if the user does not keep it, use the new URL with `git remote set-url origin <URL>`.
   - On a yes to pushing, run `git remote add origin <URL>` (if none) and `git push -u origin main`.
   - For another language, then report the result of the `build` run, or ask the user for it.
10. **Optional settings.** List the guide's step 8 items and ask which the user wants to do now. Tell them the step is theirs.
11. **Finish.** Check that `AGENTS.md` has no "First session" section and this skill's file has no "First reply" section, and remove what is left of either. Tell the user the setup is done and the guide stays in `docs/setup-guide.md`.

If the user stops partway, stop there. The section in `AGENTS.md` and the "First reply" section stay until step 7, so the next session offers to continue.

With another language, a user who stops after step 7 gets no offer any more: tell them to ask a new session to go on with the project setup.

- That session asks step 1 again, reads what is done from `git log`, the check, `git ls-remote origin` and the `build` run, and goes on at the first step not done.
- A swap that is not pushed is reviewed again, and the three broken lines are tried again.
