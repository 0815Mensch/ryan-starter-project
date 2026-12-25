[Wiki home](../README.md) / Setup

# Setup

- [README](../../README.md): start a project, build and test.
- [Install spec](../../specs/install/spec.md): what `install.sh` sets up.
- Claude Code needs the [superpowers](https://github.com/obra/superpowers) plugin: plans are written with its `writing-plans` skill.

[Back to wiki home](../README.md)

## Local model (optional)

For Claude Code on your own PC, to hand routine work to a model on your GPU.

1. Install [Ollama](https://ollama.com) and [uv](https://docs.astral.sh/uv/).
2. `ollama pull qwen3.5:9b`
3. `ollama pull nomic-embed-text`
4. Start Claude Code in the repository and approve the `local-coder` server.

Other models: set `LOCAL_CODER_MODEL` or `LOCAL_EMBED_MODEL`. The search index lies in `.rag/`, which Git ignores.

Test the model on your PC, about 10 minutes, in the repository folder:

    uv run --directory tools/local-bridge --locked bench.py
