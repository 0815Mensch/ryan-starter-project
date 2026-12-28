# Starter project

A starting point for C#/.NET projects worked on with a coding assistant: instructions in [AGENTS.md](AGENTS.md), skills, hooks, a pre-push check, CI, a docs wiki, specs and a small sample solution. The hooks are for Claude Code.

All documents: [wiki](docs/README.md).

## Start a project from it

The commands are for Linux or Git Bash.

1. Create an empty private repository, then copy this one into it without its history:

       git clone <this repository's URL> myproject
       cd myproject
       rm -rf .git
       git init -b main

2. Rename the sample from `Starter` to your name (a C# identifier, here `MyProject`):

       grep -rIl Starter . | xargs sed -i 's/Starter/MyProject/g'
       for f in $(find . -depth -name '*Starter*'); do mv "$f" "$(dirname "$f")/$(basename "$f" | sed 's/Starter/MyProject/')"; done
       dotnet restore --force-evaluate   # the lock file names the projects

3. Set up and check, then push (run `./install.sh` before step 2 on a machine without .NET or uv):

       ./install.sh
       sh .githooks/check
       git add -A && git commit -m "Start from the starter project"
       git remote add origin <your repository's URL>
       git push -u origin main

4. Optional, on GitHub and claude.ai:
   - Require the `build` check on `main` and delete branches on merge.
   - For cloud sessions, set the environment's setup script to run `install.sh`.
   - To let one Claude session merge pull requests (see the coordinating-subagents skill), set `MERGE_COORDINATOR_SESSION` to its session ID. Without it, the hook refuses every merge.

5. Replace the sample with your own work: `src/*/Greeting.cs`, `tests/*/GreetingTests.cs`, `specs/greeting/` and its row in `docs/wiki/specs.md`, `docs/wiki/overview.md`, and this README (keep its link to the wiki; `docs/wiki/setup.md` points here). Add your own licence and keep the notice from this `LICENSE`.

## Build

Needs the .NET 10 SDK and [uv](https://docs.astral.sh/uv/). On Ubuntu 24.04, `./install.sh` sets up both.
It also installs a pre-push hook that builds and tests each pushed commit with `origin/main` merged in (`sh .githooks/install` alone elsewhere).
The check (`sh .githooks/check`) also runs [shellcheck](https://www.shellcheck.net) over every shell script and hook. It downloads a pinned version on first use, with `curl`; there is one for Linux x86_64 and for Git Bash on Windows, and on other systems the check fails.

    dotnet build
    dotnet test

Optional: [hand routine work to a model on your own GPU](docs/wiki/local-model.md).

## Licence

[Do what you want, and buy me an iced tea if we meet](LICENSE). Borrowed parts keep their own licence: the writing-plans, debugging and brainstorming skills and part of the review-pass skill come from superpowers ([MIT](.claude/skills/review-pass/LICENSE-superpowers)).
