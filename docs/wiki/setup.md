[Wiki home](../README.md) / Setup

# Setup

- [README](../../README.md): start a project, build and test.
- [Setup guide](../setup-guide.md): the steps after copying the starter, for a new project.
- [Install spec](../../specs/install/spec.md): what `install.sh` sets up.

[Back to wiki home](../README.md)

## Local model (optional)

For Claude Code on your own PC, to hand routine work to a model on your GPU.

1. Install [Ollama](https://ollama.com) and [uv](https://docs.astral.sh/uv/).
2. Choose a model and pull it: `ollama pull <model>`. No model is recommended until it passes the benchmark in [Local model](local-model.md#what-to-hand-over).
3. `ollama pull nomic-embed-text`
4. Set the environment variable `LOCAL_CODER_MODEL` to the model's name, before you start Claude Code. There is no default: without it `ask_local_llm` refuses unless it is given a model, and says so.
5. Start Claude Code in the repository and approve the `local-coder` server.

`LOCAL_EMBED_MODEL` sets another embedding model. The search index lies in `.rag/`, which Git ignores.

Test the model on your PC before you hand it work, in the repository folder, with its name:

    uv run --directory tools/local-bridge --locked bench.py <model>

## Worker environment (optional, cloud sessions only)

For a cloud environment whose workers load fewer tools. When and why to use one: [coordinating-subagents](../../.claude/skills/coordinating-subagents/SKILL.md), "Worker environments".

In the environment's setup script, after the `install.sh` step, add this. It turns off syncing of claude.ai skills and plugins, and adds the unused tools to `permissions.deny` in `$HOME/.claude/settings.json`, keeping what is already there:

```sh
mkdir -p "$HOME/.claude"
python3 -I - <<'EOF'
import json, os, pathlib
path = pathlib.Path(os.environ["HOME"], ".claude", "settings.json")
settings = json.loads(path.read_text()) if path.exists() else {}
settings["syncClaudeAiSkills"] = False
settings["syncClaudeAiPlugins"] = False
deny = settings.setdefault("permissions", {}).setdefault("deny", [])
prefix = "mcp__claude-code-remote__"
unused = ["mcp__claude-artifacts", "mcp__Claude_Docs", "Workflow", "ScheduleWakeup", "ShowOnboardingRolePicker", "SearchPlugins", "SuggestPluginInstall", "SuggestSkills"]
unused += [prefix + name for name in ["create_trigger", "update_trigger", "delete_trigger", "fire_trigger", "list_triggers", "get_trigger", "send_later", "create_environment", "update_environment", "switch_environment", "request_credential", "request_computer_folder", "list_computer_folders", "offer_new_repository", "list_repos", "archive_session", "unarchive_session", "interrupt_session", "set_session_tags", "confirm_repository_trust", "watch_url", "unwatch_url"]]
deny += [name for name in unused if name not in deny]
path.write_text(json.dumps(settings, indent=2))
EOF
```

- The `mcp__claude-code-remote__` tools are for workers only. The coordinating session needs them (scheduling, environments, archiving), so it never runs with this list; its own list is in "Coordinating session" below.
- A worker under these settings cannot schedule checks: `send_later` and `ScheduleWakeup` are blocked. It follows its PR through `subscribe_pr_activity` events.
- Add a tracker connector's server (for example `mcp__Atlassian`) to the list only for work that never uses the tracker. A connector can also appear under an ID name, which then needs its own entry; put no real ID in the repository. No documented setting removes an MCP server's instruction text from context, so the list only removes tools.
- Verify with a new session that lists its tools: the blocked tools must be missing. Measured: a haiku "say ok" session starts with about 24,000 tokens of context with this list (24,054).

## Coordinating session (optional, cloud sessions only)

For the environment of the coordinating session, which keeps sessions, scheduled checks, artifacts editing and environments. It blocks less than the worker list, so it saves less; the saving is not measured. Put this in the setup script, after the `install.sh` step, in place of the worker block above:

```sh
mkdir -p "$HOME/.claude"
python3 -I - <<'EOF'
import json, os, pathlib
path = pathlib.Path(os.environ["HOME"], ".claude", "settings.json")
settings = json.loads(path.read_text()) if path.exists() else {}
settings["syncClaudeAiSkills"] = False
settings["syncClaudeAiPlugins"] = False
deny = settings.setdefault("permissions", {}).setdefault("deny", [])
prefix = "mcp__claude-code-remote__"
unused = ["Workflow", "ScheduleWakeup", "ShowOnboardingRolePicker", "SearchPlugins", "SuggestPluginInstall", "SuggestSkills", "mcp__Claude_Docs", "mcp__claude-artifacts__list_artifacts"]
unused += [prefix + name for name in ["request_computer_folder", "list_computer_folders", "offer_new_repository", "watch_url", "unwatch_url"]]
deny += [name for name in unused if name not in deny]
path.write_text(json.dumps(settings, indent=2))
EOF
```

- The coordinating session keeps `send_later` and the session tools it needs for checks and archiving.
- Use it for the coordinating session only; workers take the worker environment above.

## Jira script (optional, cloud sessions only)

For a project whose tickets are in Jira Cloud: [the script](../../specs/jira/spec.md) searches, moves and comments them. It needs the address of your site and a login: the e-mail address of your Atlassian account and an [API token](https://id.atlassian.com/manage-profile/security/api-tokens). Create it without scopes: a token with scopes does not work on the site's own address. Yours can do all that your account can, so let it expire soon.

**Use it only in a cloud session, never on a PC.** The login must sit in a network secret, which the network adds to each request and no session sees. On a PC it would have to be an environment variable of your user, and every program you run, Claude Code sessions too, can read those. On a PC, use the tracker's own connector instead and leave `JIRA_SITE_URL` unset.

Type the token only where the steps below say so, never into a chat, a command or a file of the repository.

**Cloud session**, once per environment:

1. In the environment's settings, set the variable `JIRA_SITE_URL` to `https://<site>.atlassian.net`. Leave `JIRA_EMAIL` and `JIRA_API_TOKEN` unset. It reaches a session at its next start.
2. Let a session ask you for the network secret, or add it in the environment's settings under Network secrets: host `<site>.atlassian.net`, type basic, the e-mail address as user name, the token as password.

The network then adds the login to each request to that host, and no session sees the token. Every session of the environment can use it, other people's too if the environment is shared.

Try it in the cloud session: `dotnet run tools/jira/Jira.cs -- search 'assignee = currentUser()'`.
