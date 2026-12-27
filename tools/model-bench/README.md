# Model benchmark runner

The code of the [model benchmark](../../docs/wiki/model-bench.md).

**Warning: the benchmark runs `dotnet test` on code a model wrote, on this computer, with your rights.** A test, or a build step, can read, change or delete everything you can.

So far the runner can build the folder a model works in and start a session in it, but it has no command yet that does so. It needs `git` 2.34 or newer.

## The folder a model works in

| Part | Holds |
|---|---|
| `copy/` | A new git repository with one commit: `project/`, the repository's build rules and the ticket's start change. No ticket, hidden test, reference solution or history |
| `tmp/` | Temporary files of the run |

It is made under the temporary folder of your computer, in `modelbench/`. The runner refuses to make it inside a repository or below build rules, which git or .NET would take over.

## What a session gets from your environment

Only the variables listed in [PassedVariables.cs](ModelBench/Sessions/PassedVariables.cs) are handed to a model's session and to what it builds: where programs and your home are, .NET's folders, the proxy and its certificates. Every other one is left out, such as `GH_TOKEN`, `GITHUB_TOKEN`, `AWS_*` and `CLOUDSDK_*`.

- A login to Claude Code that depends on another variable, such as `ANTHROPIC_API_KEY`, does not work in the benchmark.
- A password inside a proxy address is handed over with it.
- The session has your rights: it can still read logins kept in files, and the environment of your other programs.

## Its tests

    dotnet test --project tools/model-bench/ModelBench.Tests

They run no model and no code a model wrote.
