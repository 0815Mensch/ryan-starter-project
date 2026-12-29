# Worker environments

Part of coordinating-subagents: which tools a worker may lack, and how a new worker environment is proposed.

- A cloud environment can block tools that a kind of work does not need (setup: [docs/wiki/setup.md](../../../docs/wiki/setup.md), "Worker environment"). Blocking is per kind of work, not all or nothing: several environments are fine, one for each set of tools.
- Start a worker in the environment that blocks the tools its work does not use. Work that uses a tool stays in an environment that has it.
- When a kind of work could drop another set of tools, the coordinating session tells the user which tools and proposes an environment for it. The user approves it; nothing is created or changed without that approval.
- The tools blocked in a worker environment are for workers only; the coordinating session keeps all of its tools. A worker in such an environment cannot schedule checks, so it follows its PR through its subscription and never asks for a `send_later` check.
