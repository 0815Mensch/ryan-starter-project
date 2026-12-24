# Plan: slice 1 (criteria 5-9)
1. Red: throwaway `Bad.cs` in `src/Starter.Core` and `tests/Starter.Tests` breaking 5-8, with near misses (complexity 15, `_fine`, `GoAsync`); also a good constant, static readonly field, async local function, an async event handler (must fail in `src`) and, in a throwaway exe, an async `Main`. Try `src` first and `tests` alone after it, since a failing Core stops the tests project. The build shows no IDE0011, IDE1006 or CA1502.
2. `.editorconfig`, in `[*.cs]`: IDE0011, IDE1006, CA1502 as warning (the build makes them errors), `csharp_prefer_braces = true`, naming rules in the order constants, static readonly, private fields, async methods. In `[tests/**.cs]`: async naming rule `none`.
3. New `CodeMetricsConfig.txt` (`CA1502: 15`), as `AdditionalFiles` in `Directory.Build.props`.
4. Green: each bad line is reported in both projects (async only in `src`), no near miss is; `WikiTests.cs` fails on braces until step 5. Delete `Bad.cs`.
5. `WikiTests.cs`: braces, `The_repo_wiki_is_complete`, `Every_kind_of_problem_is_found`, `recursive: true`, `FindProblems`, `IsLinked`, `FindMarkdown`, `FindLinks`, constants `GitEntry` and `Readme`. `Greeting.For` becomes `Greeting.Create`, also in its test.
6. `coding-guidelines/SKILL.md`: the bullets from the spec, without the S numbers. "make invalid states unrepresentable" stays in Few conditionals.
7. `docs/wiki/specs.md` row. `sh .githooks/check`.
8. Finalize the spec, delete `work/`.
