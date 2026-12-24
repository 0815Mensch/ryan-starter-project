# Build rules

## Description
The build refuses code with warnings, wrong format or a broken coding standard that a machine can check, so reviews do not have to look for them.

## Scope
- In: the 12 approved coding standards (S1-S12 of the readability audit, story SFGR-211) written into the coding skills, each once, and build rules for the four a built-in analyzer can check: braces, private field names, Async suffix, complexity. The starter's own code is changed to pass.
- The user's changes: braces always, one-line bodies too; existing methods above the complexity limit are changed; as few magic numbers as possible; test names may be first person where it helps debugging.
- Out: the mod and the app (they copy the wording); keeping copies in sync (SFGR-212); third-party analyzers.
- Assumption: the word list of S1 stays with each project's own words; the shared text gives one example.

## Acceptance criteria
Checked by hand: no test repeats these.

- [x] 1. Given a compiler or .NET analyzer warning in any project, `dotnet build` fails.
- [x] 2. Given C# under `src` with wrong indentation, spacing or braces (rule IDE0055), `dotnet build` fails and names the line.
- [x] 3. Given C# under `tests` with sentence test names or hand aligned columns, `dotnet build` succeeds.
- [x] 4. Given a NuGet security advisory for a package, `dotnet build` warns and succeeds.
- [ ] 5. Given an `if`, `else`, loop or other body without braces, also of one line, `dotnet build` fails (rule IDE0011).
- [ ] 6. Given a private field that is not `_camelCase`, or a constant or static readonly field that is not `PascalCase`, `dotnet build` fails (rule IDE1006).
- [ ] 7. Given a method marked `async` without the suffix `Async`, `dotnet build` fails under `src` and succeeds under `tests` (rule IDE1006).
- [ ] 8. Given a method with a cyclomatic complexity of 16, `dotnet build` fails; with 15 it succeeds (rule CA1502).

## Design
- `.editorconfig`: severities, `csharp_prefer_braces = true` and naming rules. IDE1006 needs its own `dotnet_diagnostic` line, or the build stays silent (tried).
- `CodeMetricsConfig.txt` with `CA1502: 15`, given to every project by `Directory.Build.props`.
- Skill text: all in coding-guidelines, which says how code looks; writing-code-well keeps pointing to it. Standards that extend an existing bullet are merged into it.

| Standard | Bullet in coding-guidelines | Checked by |
|---|---|---|
| S1, S2, S6, S9, S12 | Names | S6 and S12 build, rest review |
| S3, S4 | Calls | review |
| S5 | Results | review |
| S7 | Braces | build |
| S8 | Clean code | complexity build, class size review |
| S10 | Magic numbers | review |
| S11 | Tests | review |

## Slices
1. Skill text, build rules and the braces in `WikiTests.cs`, one PR as asked - tests: criteria 5 to 8 by hand with a throwaway file at and just over each limit; all existing tests.
