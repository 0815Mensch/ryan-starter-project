# local-bridge

## Description
The local model server (`tools/local-bridge`) refuses some `ask_local_llm` calls. The MCP client gets the reason, so
the assistant that asked can correct its call.

Cloud sessions never use the server, so starting a session there neither starts nor installs it.

## Acceptance criteria

### The client gets the reason
- [x] 1. Given a file that git ignores, when a client calls `ask_local_llm` with it, then the result is an error that
  holds the file's name and `not a text file of this repository`, and nothing is sent to the model.
- [x] 2. Given a skill the repository does not have, when a client asks for it, then the result is an error that holds
  `No skill <name>` and the known skills, and nothing is sent to the model.
- [x] 3. Given a prompt over the limit, when a client sends it, then the result is an error that holds its length, the
  limit and `send fewer files`, and nothing is sent to the model.

### The benchmark
- [x] 4. Given a benchmark run that is refused this way, when the benchmark scores the task, then it reports the
  refusal and goes on with the other runs.

### The start
- [x] 5. Given a cloud session (`CLAUDE_CODE_REMOTE=true`), when Claude Code starts the `local-coder` server of
  `.mcp.json`, then nothing is downloaded or installed, and the server is listed as failed to connect.
- [x] 6. Given `CLAUDE_CODE_REMOTE` unset, when Claude Code starts that server, then it runs
  `uv run --directory tools/local-bridge --locked server.py`, as before.
- [ ] 7. Given the user's PC (Windows), when Claude Code starts in the repository, then `local-coder` connects, as
  before.
- [x] 8. Given the wiki's "Level 1" of the local model, when someone reads it, then it says that cloud sessions do
  not start the server, and gives `uv run --directory tools/local-bridge --locked server.py` for assistants that do
  not expand variables in `.mcp.json`.
