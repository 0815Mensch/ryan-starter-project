# Starter project

A starting point for projects worked on with a coding assistant, set up for C#/.NET (the setup can [switch it to another language](docs/setup-guide.md#another-language)): instructions in [AGENTS.md](AGENTS.md), skills, hooks, a pre-push check, CI, a docs wiki, specs and a small sample solution. The hooks are for Claude Code.

All documents: [wiki](docs/README.md).

## Start a project from it

1. Create an empty private repository, then copy this one into it without its history. The commands are for Linux or Git Bash:

       git clone <this repository's URL> myproject
       cd myproject
       rm -rf .git
       git init -b main

2. Follow the [setup guide](docs/setup-guide.md). The first Claude Code session in the copy offers to walk you through it, one step at a time: renaming the sample, checking, committing and the optional settings.

## Join a project that already exists

If the project is already on GitHub and you were added to it, clone it instead and follow [Joining a project that already exists](docs/setup-guide.md#joining-a-project-that-already-exists) in the setup guide.

## Build

Needs the .NET 10 SDK and [uv](https://docs.astral.sh/uv/). On Ubuntu 24.04, `./install.sh` sets up both.
It also installs a pre-push hook that builds and tests each pushed commit with `origin/main` merged in (`sh .githooks/install` alone elsewhere). Files that already passed the check with that `main` are not checked again. A push that changes only the text of documents (`.md` files under `.claude/skills`, `docs` or `specs`, or at the top level) runs only the .NET tests in `tests/Starter.Tests` and the test of the coordinating skill's text (`.githooks/check-docs.sh`), when everything else already passed the check.
The check (`sh .githooks/check`) also runs [shellcheck](https://www.shellcheck.net) over every shell script and hook. It downloads a pinned version on first use, with `curl`; there is one for Linux x86_64 and for Git Bash on Windows, and on other systems the check fails.
It skips the tests of a tool or hook when no file they read differs from `origin/main`; `CHECK_ALL_TESTS=yes sh .githooks/check` runs every test (see [testing](docs/wiki/testing.md)).

    dotnet build
    dotnet test

Optional: [hand routine work to a model on your own GPU](docs/wiki/local-model.md).

## Licence

[Do what you want, and buy me an iced tea if we meet](LICENSE). Borrowed parts keep their own licence: the writing-plans, debugging and brainstorming skills and part of the review-pass skill come from superpowers ([MIT](.claude/skills/review-pass/LICENSE-superpowers)).
