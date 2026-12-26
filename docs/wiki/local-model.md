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

Set it up as in [Setup](setup.md#local-model-optional). `.mcp.json` registers it for assistants that read that file; in others, add the same command. To have it in every repository on your PC, register it once for your user account.

## Level 2: whole jobs for the local model

Not tried yet. The coordinator gives a job to the worker, the worker runs it on the local model in a separate copy of the repository, checks the result and sends the coordinator one line. You pass nothing on.

- Connect the PC to the coordinator (in Claude Code: `claude remote-control`).
- Keep one worker and reuse it: starting a session costs tokens by itself.
- The local model pushes nothing. The worker checks its work as it would check a stranger's.

## What to hand over

Test before you trust a model: `bench.py` in `tools/local-bridge` takes model names and writes one report per model. A kind of work is handed over only if all its tasks pass.

With `qwen3.5:9b` on a 16 GB card (2026-12-25), about 2 seconds an answer:

| Passed | Failed |
|---|---|
| Finding things in logs and long files, simple bugs, summaries, plain records | Working out what code does, a parser, following the coding rules |

Thinking fixed the code tracing but took up to 200 seconds.

## Settings for a 16 GB card

From the [Ollama context length docs](https://docs.ollama.com/context-length), not measured here:

- Below 24 GiB of video memory Ollama defaults to a 4k context. Set `OLLAMA_CONTEXT_LENGTH` to at least 64000 for agent work.
- Check with `ollama ps` that the model shows 100% GPU.
- `OLLAMA_KV_CACHE_TYPE=q8_0` roughly halves the memory for the context cache.
- `gpt-oss:20b` has a 128k context and thinking levels low, medium (default) and high. Its size and these settings are not measured here.

## Haiku and Sonnet

Price, from the [Anthropic pricing page](https://platform.claude.com/docs/en/about-claude/pricing), not measured here: Haiku 5.5 costs $0.10 per million input tokens and $0.50 per million output tokens for prompts up to 100k tokens, and five times that above 100k.

Vendor figure, from the [Haiku page](https://www.anthropic.com/claude/haiku), not measured here: on Terminal-Bench 4.0, Haiku 5.5 scores 39.2% and Sonnet 5.5 70.6%.

## Open

Not yet measured, so not written as fact here:

- The limit of Haiku: which jobs it fails, on real tasks of rising difficulty.
- The limit of Sonnet before a stronger model is needed.
- Which effort or reasoning level to use for each job, tested at more than one level.
- Whether the limits above hold: the settings, prices and the 2-second figure in the first table are not yet checked on the worker.
- The full setup used on the worker: the exact Ollama settings, run script and page file on an SSD.
- Level 2 (whole jobs) and its cost, retries included.

## Traps

- Use `127.0.0.1`, not `localhost`: on Windows the latter cost about 2 seconds per request.
- A model knows nothing of the project. Name files and skills, so that the server attaches them.
- Ollama cuts long prompts silently; the server refuses them instead.
