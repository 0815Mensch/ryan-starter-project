# Build rules

## Description
The build refuses code with warnings, wrong format or a broken coding standard that a machine can check, so reviews do not have to look for them.

## Acceptance criteria
Checked by hand: no test repeats these.

### Warnings and format
- [x] 1. Given a compiler or .NET analyzer warning in any project, `dotnet build` fails.
- [x] 2. Given C# under `src` with wrong indentation, spacing or braces (rule IDE0055), `dotnet build` fails and names the line.
- [x] 3. Given C# under `tests` with sentence test names or hand aligned columns, `dotnet build` succeeds.
- [x] 4. Given a NuGet security advisory for a package, `dotnet build` warns and succeeds.

### Coding standards
- [x] 5. Given an `if`, `else`, loop or other body without braces, also of one line, `dotnet build` fails (rule IDE0011).
- [x] 6. Given a private field that does not start with `_` and a small letter, or a constant or static readonly field that does not start with a capital letter, `dotnet build` fails (rule IDE1006).
- [x] 7. Given a method marked `async` without the suffix `Async` (event handlers too; `Main` and local functions are free), `dotnet build` fails under `src` and succeeds under `tests` (rule IDE1006).
- [x] 8. Given a method with a cyclomatic complexity of 13, `dotnet build` fails; with 12 it succeeds (rule CA1502).
- [x] 9. Given the coding-guidelines skill, it states each of these once, and no other skill repeats it: one word for one meaning, method names that say what they do, no bare true, false or null in a call, long parameter lists as a type, named arguments for records with many fields, clear results, field names, braces, the complexity limit, splitting classes with several jobs, file names, magic numbers, test names and shared test helpers, the Async suffix.
