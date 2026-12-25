# Instructions for Claude

"Start as master session like the project says": load the skill `coordinating-subagents` and begin with "Starting as the master session". The rules are in `.claude/skills`.

## Local model (only where its tools exist)

A session on a PC with the `local-coder` server (`.mcp.json`, `tools/local-bridge`) has these tools. Cloud sessions do not: there, work as usual.

- Before reading whole files, look with `search_codebase`. Run `index_codebase` first, and again after files changed.
- Search with `paths_only` when the place is enough.
- Hand routine work to `ask_local_llm`: file summaries, log reading, boilerplate, small isolated functions. Name files in `files` (with `repo_path`); pasting their text costs what delegating should save.
- The model knows nothing of this project. For code, pass `skills=["coding-guidelines"]`, so the server attaches the rules.
- Delegate only kinds of work that `tools/local-bridge/bench.py` shows the model does well.
- Its output is a draft from a small model. Check it against the code before using it; it never replaces a review, a test or a decision.
- Never put secrets into a prompt.
- At the end of a coding session, or when asked to free video memory, call `unload_local_llm`.
