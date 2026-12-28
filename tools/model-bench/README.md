# Model benchmark runner

The code of the [model benchmark](../../docs/wiki/model-bench.md).

**Warning: the model works on this computer, with your rights.** Its shell commands, and the builds and tests it starts, can read, change or delete everything you can. Nothing limits them to its folder yet.

The runner gives one ticket to a Claude model, in a `claude` session without your settings, and stores what came out. It does not grade the work yet, so no run counts as passed. There are no tickets yet either, so for now every call stops. It needs `git` 2.41 or newer and a logged-in `claude`.

## Run it

From the repository root:

    dotnet run --project tools/model-bench/ModelBench -- haiku@low --ticket <name> --repeats 1

| Part | Meaning | If left out |
|---|---|---|
| `<setup>...` | One or more of `model[@level]`, such as `haiku@low`. Reviewers, skills and local models are refused until they are built | Refused; a missing level means `low` |
| `--ticket <name>` | A folder of `tools/model-bench/tickets/` | Refused, with the names there are |
| `--repeats <n>` | Runs of each setup | 3 |
| `--max-turns <n>` | Turns of a session | 200 |
| `--session-minutes <n>` | Time of a session | 60 |
| `--build-minutes <n>` | Time of a build or test run. Not used yet: nothing is built | 10 |
| `--results <folder>` | Where results are kept. Only a folder named `bench-results` is accepted, because the runner empties folders in it and refuses to empty any other | `bench-results/` of the repository |

A run that is already stored is run again. The new result replaces the old one only when it is stored: a stop keeps the old one.

## How a run ends

| End | What happens |
|---|---|
| The session ends by itself | Stored, not graded yet |
| The model reaches the turn cap, the time cap or its context limit | Stored as failed with that reason |
| Usage limit | Nothing is stored and the runner stops. It says when the limit resets |
| Failed login or connection, no answer from the model in time, no whole result, any other error | Nothing is stored and the runner stops with the reason |

The exit code is 0 when all runs were stored, 1 after a stop and 2 for a wrong call.

## What is stored

In `bench-results/runs-local/<ticket>/<setup>/<repeat>/`:

| File | Holds |
|---|---|
| `result.json` | Reason, turns, tokens per role and model, and the version of Claude Code |
| `change.diff` | What the model changed |
| `transcript-1.jsonl` | The standard output of the session |
| `stopped.jsonl` | The same of a session that stopped the runner. The next stored result removes it |

Tokens of a session that was cut off are counted from the messages it sent. They are too low then, and `IsCostComplete` is `false`.

[writer.md](writer.md) is the prompt the model gets. The ticket follows it.

## The folder a model works in

| Part | Holds |
|---|---|
| `copy/` | A new git repository with one commit: `project/`, the repository's build rules and the ticket's start change. No ticket, hidden test, reference solution or history |
| `tmp/` | Temporary files of the run |

It is made under the temporary folder of your computer, in `modelbench/`. The runner refuses to make it inside a repository or below build rules, which git or .NET would take over.

## What a session gets from your environment

Only the variables listed in [PassedVariables.cs](ModelBench/Sessions/PassedVariables.cs) are handed to a model's session and to what it builds: where programs and your home are, .NET's folders, the proxy and its certificates. Every other one is left out, such as `GH_TOKEN`, `GITHUB_TOKEN`, `AWS_*` and `CLOUDSDK_*`.

- A login to Claude Code that depends on another variable, such as `ANTHROPIC_API_KEY`, does not work in the benchmark.
- A password inside the proxy address (`HTTP_PROXY`, `HTTPS_PROXY`, `ALL_PROXY`) is passed on to the model's session.
- The session has your rights: it can still read logins kept in files, and the environment of your other programs.

## Its tests

    dotnet test --project tools/model-bench/ModelBench.Tests

They run no model and no code a model wrote.
