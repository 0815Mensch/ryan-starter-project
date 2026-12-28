[Wiki home](../README.md) / Local model

# Local model

Routine work goes to a model on your own GPU, so the paid model spends fewer tokens. Nothing here depends on a certain paid model or coding assistant.

## Roles

| Role | What it is | What it does |
|---|---|---|
| Coordinator | The assistant session you talk to, anywhere | Gives out jobs, decides, reports to you |
| Worker | An assistant session on your PC | Runs jobs on the local model and checks the results |
| Local model | A model served by [Ollama](https://ollama.com) | Answers questions and drafts small things |

## Level 1: the model as a helper

The server in `tools/local-bridge` speaks [MCP](https://modelcontextprotocol.io), so any assistant with an MCP client can use it. It runs where the assistant runs, so this works in sessions on your PC, not in cloud sessions.

| Tool | Use |
|---|---|
| `index_codebase` | Build the search index of a repository |
| `search_codebase` | Find places by meaning, without reading whole files |
| `ask_local_llm` | Ask about named files, logs or a small piece of code |
| `unload_local_llm` | Free the video memory |

Set it up as in [Setup](setup.md#local-model-optional), including `LOCAL_CODER_MODEL`: the server has no default model. `.mcp.json` registers it for assistants that read that file; in others, add the same command. To have it in every repository on your PC, register it once for your user account.

## Level 2: whole jobs for the local model

Not tried yet. The coordinator gives a job to the worker, the worker runs it on the local model in a separate copy of the repository, checks the result and sends the coordinator one line. You pass nothing on.

- Connect the PC to the coordinator (in Claude Code: `claude remote-control`).
- Keep one worker and reuse it: starting a session costs tokens by itself.
- The local model pushes nothing. The worker checks its work as it would check a stranger's.

## What to hand over

No model is recommended until it passes the benchmark. Test each model before you trust it: `bench.py` in `tools/local-bridge` takes model names and writes one report per model, `bench-report-<model>.md`. A kind of work is handed over only if all its tasks pass.

    uv run --directory tools/local-bridge --locked bench.py <model>

Warning: to judge the code tasks, the benchmark builds and runs the code the model wrote on your PC, with your rights and without a sandbox.

The kinds of work are in [AGENTS.md](../../AGENTS.md#local-model-only-where-its-tools-exist).

## Traps

- Use `127.0.0.1`, not `localhost`: on Windows the latter cost about 2 seconds per request.
- A model knows nothing of the project. Name files and skills, so that the server attaches them.
- Ollama cuts long prompts silently; the server refuses them instead.
