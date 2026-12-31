# Setup guide

Follow this once, after you copy the starter project into a repository of your own. The first Claude Code session in the copy offers to walk you through these steps; you can also follow them alone. Each step says where it runs. The commands are for Linux or Git Bash, unless a step says PowerShell. Joining a project that already exists is covered in [its own section](#joining-a-project-that-already-exists) at the end.

- [README](../README.md): the project and its build
- [Wiki setup page](wiki/setup.md): the optional local model

## 1. Copy the starter

Create an empty private repository on GitHub, then in a terminal:

    git clone <the starter's URL> myproject
    cd myproject
    rm -rf .git
    git init -b main

PowerShell:

    git clone <the starter's URL> myproject
    cd myproject
    Remove-Item -Recurse -Force .git
    git init -b main

## 2. Open the project in Claude Code

Start Claude Code in the `myproject` folder. Its first reply links this guide, and the session offers to do the rest of the steps with you, one at a time. It first asks for your language and framework; for another language than C#, see [Another language](#another-language). If you decline, follow the steps here, delete the section "First session (delete when setup is done)" from `AGENTS.md`, and the section "First reply" from `.claude/skills/project-setup/SKILL.md`, before step 6.

## 3. One-time step: autocompact

Do this once for each model you use with this project. The setting is for your Claude Code, not for the repository, so nothing is committed.

1. Start a session with Haiku and type `/autocompact 200k` in it.
2. Start a session with Sonnet and type `/autocompact 200k` in it.

In cloud sessions, have the coordinating session start the Haiku and Sonnet sessions and type the command in each of them. In our observation, the command had no effect when typed in a session you started yourself, and took effect when the coordinating session started the session. Then have the coordinating session check that a newly started session of each model shows the 200k window: `get_session`, with `external_metadata.autocompact_state.source` equal to `"settings"`. Without a coordinating session (a local Claude Code), typing it once is all.

Opus and Fable stay at the default: do nothing for them.

## 4. Rename the sample

The sample is called `Starter`. Rename it to your project's name, a C# identifier such as `MyProject`. The Claude session can do this for you.

By hand, on Linux or Git Bash:

    grep -rIl --exclude=setup-guide.md Starter . | xargs sed -i 's/Starter/MyProject/g'
    for f in $(find . -depth -name '*Starter*'); do mv "$f" "$(dirname "$f")/$(basename "$f" | sed 's/Starter/MyProject/')"; done
    dotnet restore --force-evaluate   # the lock file names the projects

On Windows PowerShell, use your editor's find and replace for `Starter` in all files, then rename the files and folders whose names contain `Starter`. Then run the restore command above.

## 5. Install and check

Needs the .NET 10 SDK and [uv](https://docs.astral.sh/uv/). On Ubuntu 24.04, `./install.sh` sets up both:

    ./install.sh
    sh .githooks/check

On Windows, install the .NET 10 SDK and uv yourself, then run these in Git Bash:

    sh .githooks/install
    sh .githooks/check

The check builds everything and runs the tests; it skips those of a tool or hook when no file they read differs from `origin/main` (see [testing](wiki/testing.md)). The pre-push hook runs it on each push, so it must pass before you push (a push of only document text is the exception, see the next sentence). A push that changes only the text of documents runs a shorter check instead, when everything else already passed: only the .NET tests of `tests/Starter.Tests` and the test of the coordinating skill's text, through `.githooks/check-docs.sh` (see [testing](wiki/testing.md)).

## 6. Commit and push

Use the repository URL you created in step 1.

    git add -A && git commit -m "Start from the starter project"

Then push. For another language than C#, do not push yet: [Another language](#another-language) ends with these two commands.

    git remote add origin <your repository's URL>
    git push -u origin main

## Another language

For C#, skip this section. For another language, do it after the commit of step 6 and before you push. The starter's helper scripts stay in C#, so the .NET 10 SDK and uv stay needed.

1. **Tools.** Choose a formatter, a linter and a test runner for your language and framework. A Claude session proposes them and waits for your yes before it changes any file.
2. **Keep in the new check**, `.githooks/check`: the shell check, the choice of tests (`.githooks/select-tests.sh`), the four tests of the hooks, the check and that choice, the .NET lines (restore, lock files, build and tests of the helper scripts) and the Python tests. **Keep in the new `install.sh`**: .NET, uv and the hook install.
3. **Replace**, with pinned versions:
   - `.githooks/check`: it also installs your language's dependencies from their lock file, then runs formatter (check only), linter (warnings fail) and tests. It runs in a fresh checkout before every push, so it needs nothing that is not committed. A command that only reports success must print nothing, as the lines in it do. Put these lines before the .NET ones, so that a mistake fails fast.
   - `install.sh`: it also installs your language's toolchain.
   - `.github/workflows/ci.yml`: keep the job `part`, which runs `./install.sh` and then one part of the check in each of its runs, and the job `build`, which passes only if all of them passed. Add your language's entry to `.github/dependabot.yml` and keep the two that are there.
   - The coding guidelines in `.claude/skills/coding-guidelines`: add `clean-<language>.md`, point `SKILL.md` to it and link it in `docs/wiki/how-we-work.md`: the wiki test fails for a document that no wiki page links. Change the lines of `SKILL.md` that are only true for C#, such as the casing rules and what the build refuses. Keep `clean-csharp.md`, now for the helper scripts only.
   - The line of the writing-code-well skill that says all code is C#, and the line of `clean-shell.md` that hands code to C#.
   - The sample: remove `src/*.Core`, `GreetingTests.cs`, the project's line in the `.slnx` file and the reference to it in the tests' `.csproj`. Write a sample in your language that does what `specs/greeting/spec.md` says, with tests.
   - The documents that describe the C# sample or check: the first paragraph and the build part of `README.md`, and `overview.md`, `architecture.md` and `testing.md` in `docs/wiki`.
4. **So that it keeps working:**
   - Keep `global.json`: the pre-push hook lets a commit without it through unchecked.
   - Add your language's dependency and build folders to `.gitignore` before you install anything. The wiki test and the shell check read every file that Git does not ignore.
   - `.githooks/test-check.sh` runs the check with mocked programs. Add an empty mock, like the one for `uv`, for each new program the check calls.
   - `tools/local-bridge/bench.py` and `test_bench.py` name the sample's source file: name the new one, also in `.githooks/select-tests.sh` and `test-select-tests.sh`. Add your language's extension to `CODE_EXTENSIONS` in `server.py` if it is missing.
   - Removing the C# sample changes a lock file: run `dotnet restore --force-evaluate`, then `git add -A`, before the check.
5. **Model benchmark (optional).** It works with C# only. To remove it, delete `tools/model-bench`, `specs/model-bench` and `docs/wiki/model-bench.md`, their rows in `docs/README.md` and `docs/wiki/specs.md`, its projects in the `.slnx` file and its entries in `.editorconfig` and `.gitattributes`.
6. **Check it.** Run `./install.sh` (on Windows, install the toolchain yourself), `git add -A` and `sh .githooks/check`: it must pass. Then break one line of the new sample three times, once with a wrong format, once with a lint finding and once with a failing test. Each time the check must fail. Undo the line.
7. **Commit, review, push.** Commit with the message `Replace the C# sample and check`. Have a fresh reviewer do a code review and a security review of that commit, as the reviewing-work skill says, with this section as the spec. Fix what they find until both are clean. Then push, and see that the `build` run on GitHub passes.

## 7. Replace the sample with your own work

Replace these with your own code, tests and specs, then remove what you do not need:

- `src/*/Greeting.cs` and `tests/*/GreetingTests.cs`; for another language, the sample and tests you wrote for it
- `specs/greeting/` and its row in `docs/wiki/specs.md`
- `docs/wiki/overview.md`
- `README.md`, keeping its link to the wiki
- the licence: add your own and keep the notice from `LICENSE`

## 8. Optional: GitHub and claude.ai settings

- On GitHub, require the `build` check on `main` and delete branches on merge.
- For cloud sessions on claude.ai, set the environment's setup script to run `install.sh`.
- To let one Claude session merge pull requests (see its coordinating-subagents skill), set `MERGE_COORDINATOR_SESSION` to that session's ID. Without it, the hook refuses every merge.
- For a project whose tickets are in Jira, see the [Jira script](../specs/jira/spec.md).
- To hand routine work to a model on your own GPU, see the [local model](wiki/local-model.md#what-to-hand-over) page and the [setup page](wiki/setup.md#local-model-optional).

## Joining a project that already exists

Use this when a project is already on GitHub and someone added you, instead of copying the starter. Clone the repository; do not remove its `.git` folder, and skip steps 1, 2, 4, 6 and 7 above (copying, the setup offer, renaming, the first commit and replacing the sample).

1. **Repository access.** Ask the project's owner for access with write permission, so you can push branches and open pull requests. Then clone it and switch to `main`:

       git clone <the project's repository URL> myproject
       cd myproject
       git switch main

2. **GitHub.** Connect your GitHub account to Claude in the claude.ai settings, and install the Claude GitHub App on the repository. If the repository belongs to an organization and you cannot install it, ask an owner of the organization.
3. **Issue tracker.** The project uses GitHub Issues unless its `AGENTS.md` names another tracker. Only if it does, connect that tracker to your Claude account in the same settings.
4. **Autocompact.** Type `/autocompact 200k` once in a Haiku session and once in a Sonnet session. In cloud sessions, the command had no effect when typed in a session you started yourself, and took effect in a session a coordinating session started (see step 3 above). If you are not the coordinator, you may have no way to set it in cloud sessions; then leave it at the default, and do not start a coordinating session just to do this.
5. **Local check.** On Ubuntu 24.04, run `./install.sh` once, which installs the .NET 10 SDK and uv. On Windows, install the .NET 10 SDK and uv yourself (step 5 above), then run `sh .githooks/install` in Git Bash once. Then the pre-push hook runs `sh .githooks/check` on each push.
6. **Starting as the coordinating session.** Only the one session that coordinates the project does this. Start it in the project and tell it to start as the master session. It loads the `coordinating-subagents` skill, reads the open tickets, the open pull requests and the running sessions, checks the usage limits, and says in one line what is next. Workers do not start this way.

Two things do not carry over between people:

- **Memories and personal pages.** Your Claude memory and any pages or artifacts you made stay private unless you share them, and they do not pass to the next person. Put what the project needs to know in its files (`AGENTS.md`, the docs and the skills), so that every session reads it.
- **Settings of your own Claude Code**, such as the autocompact setting in step 4. Each person sets them.

Two coordinating sessions on one project can collide. Both dispatch the same story, open competing pull requests and try to merge the same ones. You cannot see other people's sessions from your account. Before you start a coordinating session, ask the project's owner whether someone is already coordinating it, and start one only if no one is. Only one session should hold the merge permission (`MERGE_COORDINATOR_SESSION` in step 8).
