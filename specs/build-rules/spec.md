# Build rules

## Description
The build refuses code with warnings or wrong format, so reviews do not have to look for them.

## Acceptance criteria
Checked by hand: no test repeats these.

- [x] 1. Given a compiler or .NET analyzer warning in any project, `dotnet build` fails.
- [x] 2. Given C# under `src` with wrong indentation, spacing or braces (rule IDE0055), `dotnet build` fails and names the line.
- [x] 3. Given C# under `tests` with sentence test names or hand aligned columns, `dotnet build` succeeds.
- [x] 4. Given a NuGet security advisory for a package, `dotnet build` warns and succeeds.
