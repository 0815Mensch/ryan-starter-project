# Build rules

## Description
The build refuses code with warnings, wrong format or a broken coding standard that a machine can check, so reviews do not have to look for them.

## Scope
- In: the 12 approved coding standards (S1-S12 of the readability audit, story SFGR-211) written into the coding skills, each once, and build rules for the four a built-in analyzer can check: braces, private field names, Async suffix, complexity. The starter's own code is changed to follow all 12, where it breaks one.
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
- [ ] 6. Given a private field that does not start with `_` and a small letter, or a constant or static readonly field that does not start with a capital letter, `dotnet build` fails (rule IDE1006).
- [ ] 7. Given a method marked `async` without the suffix `Async` (event handlers too; `Main` and local functions are free), `dotnet build` fails under `src` and succeeds under `tests` (rule IDE1006).
- [ ] 8. Given a method with a cyclomatic complexity of 16, `dotnet build` fails; with 15 it succeeds (rule CA1502).
- [ ] 9. Given the coding-guidelines skill, it states each of these once, and no other skill repeats it: one word for one meaning, method names that say what they do, no bare true, false or null in a call, long parameter lists as a type, named arguments for records with many fields, clear results, field names, braces, the complexity limit, splitting classes with several jobs, file names, magic numbers, test names and shared test helpers, the Async suffix.

## Design
- `.editorconfig`: severities, `csharp_prefer_braces = true` and naming rules. IDE1006 needs its own `dotnet_diagnostic` line, or the build stays silent (tried).
- `CodeMetricsConfig.txt` with `CA1502: 15`, given to every project by `Directory.Build.props`.
- Skill text, all in coding-guidelines, which says how code looks; writing-code-well points to it. "(build)" marks what the build checks. New or changed bullets:

> - **Clean code:** small single-purpose functions, no dead code, no speculative abstraction. The build refuses a method with a complexity above 15: split it, also an old one, and never exempt it. Split a class that has several jobs. *(S8)*
> - **Names:**
>   - One word for one meaning, in code, tests and simulators: `LevelLoaded` and `SavestateLoaded`, not `Loaded` and `Load`. *(S1)*
>   - A method name is a verb that says what the method does, also that it changes, creates or deletes something: `CreateAndCheck`, not `Resolve`. *(S2)*
>   - Private fields are `_camelCase`, constants and static readonly fields `PascalCase` (build). *(S6)*
>   - Async methods end in `Async`, except tests (build, if marked `async`). *(S12)*
>   - A file is named after its one main type; small helper types may stay next to it. No `Values.cs`. *(S9)*
> - **Calls:** no bare `true`, `false` or `null` as an argument: name the argument or pass a small type. Group more than 5 parameters into a type. Create a record with many fields with named arguments. *(S3, S4)*
> - **Results:** a result says clearly if it worked: one type per outcome, never `null` for success. *(S5)*
> - **Braces:** always, also around a one-line body (build). *(S7)*
> - **Magic numbers:** as few as possible. A number or text with a meaning gets a name, in one place that all code uses. *(S10)*
> - **Tests:** (added) Test names are sentences with underscores, `The_file_is_logged`, in the first person where that helps debugging: `I_quit_and_the_file_is_logged`. Rename old ones when you touch their file. A helper that two test classes use gets its own file. *(S11)*

## Slices
1. Skill text; build rules; `WikiTests.cs` (braces, test names, one bare `true`, verbs for method names, names for the repeated `.git` and `README.md`); `Greeting.For` becomes `Greeting.Create`; the row in `docs/wiki/specs.md`. One PR, as asked - tests: criteria 5 to 8 by hand with a throwaway file at and just over each limit, 9 by reading; all existing tests.
