# local-bridge

## Description
The local model server (`tools/local-bridge`) refuses some `ask_local_llm` calls. The MCP client gets the reason, so
the assistant that asked can correct its call.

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
