[Wiki home](../README.md) / Setup

# Setup

- [README](../../README.md): start a project, build and test.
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
