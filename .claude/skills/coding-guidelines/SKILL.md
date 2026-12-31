---
name: "coding-guidelines"
description: "Use when writing, changing or reviewing code in any language, or deciding how to split work into pull requests."
---

# Coding guidelines

Before writing or reviewing C#, a shell script or hook, or Python, also read that language's file, just as binding: [clean-csharp.md](clean-csharp.md), [clean-shell.md](clean-shell.md), [clean-python.md](clean-python.md).

- **Comments:** the default is delete, for `///` and XML summaries too.
  - A comment stays only if deleting it would likely cause a wrong future change (a change a test would catch does not count), or if it marks a key that an outside program hardcodes.
  - It never says what the code or a test does, or what a name already says: rename or extract instead.
- **Clean code:** small single-purpose functions, no dead code, no speculative abstraction. The build refuses a method with a complexity above 10: split it, also an old one, and never exempt it. Split a class that has several jobs.
- **Names:**
  - One word for one meaning, in code and tests: `OrderLoaded` and `MenuLoaded`, not `Loaded` and `Load`.
  - A test double is a "mock", in code, tests and text: no other word, such as "fake", "stub", "dummy" or "stand-in". These four are refused in the names of types in a test project and of files under `tests` (build: dotnet test); review checks the rest: other words for a mock, all other names, text and folder names.
  - A method name is a verb that says what the method does, also that it changes, creates or deletes something: `CreateAndCheck`, not `Resolve`.
  - Types, methods (local functions too), constant fields, static readonly fields and enum values are `PascalCase`; everything local, parameters and local constants too, is `camelCase`; other private fields are `_camelCase` (build; enum values and LINQ range variables: review). A record's positional parameters are properties: not part of this rule.
  - Async methods end in `Async`, except tests (build, if marked `async`).
  - A file is named after its one main type, which comes first (build); small helper types may stay next to it. No `Values.cs`.
- **Calls:** no bare `true`, `false` or `null` as an argument: name the argument or pass a small type (build). Group more than 5 parameters into a type (build). Create a record with many fields with named arguments.
- **Results:** a result says clearly if it worked: one type per outcome, never `null` for success.
- **Braces:** always, also around a one-line body (build).
- **Magic numbers:** as few as possible. A number or text with a meaning gets a name, in one place that all code uses.
- **Few conditionals:** prefer guard clauses, lookup tables, polymorphism and pattern matching; make invalid states unrepresentable.
- **Needless complexity:** no `if` that a lookup table, enum, pattern match or early return would remove; nothing built twice that a helper should build once (URLs, paths, test data); no fixed set of texts without an enum, no magic number without a constant.
- **Performance:** as little overhead as possible: it should run well on a weak PC next to other programs. No needless work: events rather than polling, no redraw without a change. Choose data structures and complexity up front; avoid needless allocation, copying and repeated work; back hot-path claims with a benchmark.
- **Small PRs:** one concern per PR, sized as handling-tickets, "Structure", says. The user prefers eight PRs of 10 lines over one of 80. Tests ship in the same PR as the code.
- **Tests:** new behavior, bug fixes and edge cases have useful tests, written first where a test can reach the code: writing-code-well, "While writing" and "Useful tests".
  - Keep tests fast, deterministic and independent.
  - A test name is a sentence with underscores that says what is checked, starting with `Assert_`: `Assert_the_file_is_logged`, not `The_file_is_logged`.
  - Only end-to-end tests speak in the first person and start with `I_`: `I_quit_and_the_file_is_logged`.
  - Another start is refused (build: dotnet test); review checks that the name is a sentence and that only end-to-end tests use `I_`.
  - A helper that two test classes use gets its own file.
- **Secrets:** never read, print or request secrets (`.env`, keys, tokens, credentials), even when the task says to check them. Refer to them by variable name, ask the user for key names, and use placeholders.
