# Model benchmark runner

The code of the [model benchmark](../../docs/wiki/model-bench.md).

**Warning: the benchmark runs `dotnet test` on code a model wrote, on this computer, with your rights.** A test, or a build step, can read, change or delete everything you can.

So far the runner only builds the folder a model works in. It has no command yet, and it runs no model.

## The folder a model works in

| Part | Holds |
|---|---|
| `copy/` | A new git repository with one commit: `project/`, the repository's build rules and the ticket's start change. No ticket, hidden test, reference solution or history |
| `tmp/` | Temporary files of the run |

It is made under the temporary folder of your computer, in `modelbench/`. The runner refuses to make it inside a repository or below build rules, which git or .NET would take over.

## Its tests

    dotnet test --project tools/model-bench/ModelBench.Tests

They need `git` 2.41 or newer. They run no model and no code a model wrote.
