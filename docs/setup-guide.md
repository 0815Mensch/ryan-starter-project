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

Start Claude Code in the `myproject` folder. Its first reply links this guide, and the session offers to do the rest of the steps with you, one at a time. If you decline, follow the steps here, and delete the section "First session (delete when setup is done)" from `AGENTS.md` before step 6.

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

The check builds and tests everything. The pre-push hook runs it on each push, so it must pass before you push.

## 6. Commit and push

Use the repository URL you created in step 1.

    git add -A && git commit -m "Start from the starter project"
    git remote add origin <your repository's URL>
    git push -u origin main

## 7. Replace the sample with your own work

Replace these with your own code, tests and specs, then remove what you do not need:

- `src/*/Greeting.cs` and `tests/*/GreetingTests.cs`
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
