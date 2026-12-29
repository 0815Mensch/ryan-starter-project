# Build rules

## Description
The build or its tests refuse code with warnings, wrong format or a broken coding standard that a machine can check, so reviews do not have to look for them.

## Acceptance criteria
Criteria 1 to 24 and 27 are checked by hand: no test repeats these.

### Warnings and format
- [x] 1. Given a compiler or .NET analyzer warning in any project, `dotnet build` fails.
- [x] 2. Given C# under `src` with wrong indentation, spacing or braces (rule IDE0055), `dotnet build` fails and names the line.
- [x] 3. Given C# under `tests` with sentence test names or hand aligned columns, `dotnet build` succeeds.
- [x] 4. Given a NuGet security advisory for a package, `dotnet build` warns and succeeds.

### Coding standards
- [x] 5. Given an `if`, `else`, loop or other body without braces, also of one line, `dotnet build` fails (rule IDE0011).
- [x] 6. Given a private field that does not start with `_` and a small letter, or a constant or static readonly field that does not start with a capital letter, `dotnet build` fails (rule IDE1006).
- [x] 7. Given a method marked `async` without the suffix `Async` (event handlers too; `Main` and local functions are free), `dotnet build` fails under `src` and succeeds under `tests` (rule IDE1006).
- [x] 8. Given a method with a cyclomatic complexity of 11, `dotnet build` fails; with 10 it succeeds (rule CA1502).
- [x] 9. Given the coding-guidelines skill, it states each of these once, and no other skill repeats it: one word for one meaning, method names that say what they do, no bare true, false or null in a call, long parameter lists as a type, named arguments for records with many fields, clear results, field names, braces, the complexity limit, splitting classes with several jobs, file names, magic numbers, test names (`Assert_...`, only end-to-end tests `I_...`) and shared test helpers, the Async suffix.

### Strict C# standards
All of these hold under `src` and `tests`.

- [x] 10. Given a method of more than 30 lines between its braces, a file of more than 300 lines of code (empty and comment lines do not count), a line of more than 120 characters, or a fourth `if`, loop or `try` inside three others, `dotnet build` fails (rules MA0051, S104, S103, S134); exactly at each limit it succeeds.
- [x] 11. Given a file whose first type has another name than the file, `dotnet build` fails; a second type may have any name (rule MA0048).
- [x] 12. Given a method with 6 parameters, or a bare `true`, `false` or `null` as an argument, `dotnet build` fails (rules S107, MA0003). Free: a record with more fields, and calls where the rule knows the meaning, such as `ConfigureAwait(false)` or adding to a list.
- [x] 13. Given a `? :` inside another one, a condition with 4 `&&`, `||` or `? :`, or an assignment inside an argument or a calculation, `dotnet build` fails (rules S3358, S1067, S1121). `while ((line = Read()) != null)` is free.
- [x] 14. Given an empty `catch`, `dotnet build` fails; with a comment in it that says why, it succeeds (rule S108).
- [ ] 15. Given an unused `using`, private method, parameter of a private method or local variable, commented-out code or a `TODO`, `dotnet build` fails (rules IDE0005, S1144, S1172, S1481, S125, S1135).
- [ ] 16. Given any other rule that SonarAnalyzer 9.32 has on by default, a break fails the build too, except S3267 and S2325; a rule that [moved](../analyzer-migration/spec.md) fails it by its new id. Of Meziantou.Analyzer and Roslynator.Analyzers only the rules that replace a Sonar rule or are named here are on.
- [x] 17. Given both analyzer packages, their versions are locked, no published program contains them, and Dependabot does not update SonarAnalyzer: from version 10 on, its licence forbids using it together with AI.
- [x] 18. Given C# work, the coding-guidelines skill sends its writer and its reviewer to `clean-csharp.md`. That file says for each standard if the build or the review checks it, with a short bad and good example where review checks the rule (the build- or test-checked ones are one line with a `(build)` or `(test)` mark), and repeats no rule of the skill. Checked in review only: telling names, bools as questions, no abbreviations, units in names, one item per line, reading order, no side effects, `foreach` for actions, no tuples as results, text parsed once, one enum per state, no `!`, named neighbours, no exceptions for normal answers, no doubled code, where a comment stands, readable test data that fits the theme, no `object` or `dynamic`, waiting inside `try`.
- [x] 19. Given a kind of mistake that comes up in a second pull request, writing-code-well asks for a build rule for it.
- [x] 20. Given a method that returns a task from inside a `using` without `await`, `dotnet build` fails; with `await` it succeeds (rule MA0100).

### Capitals in names
- [x] 21. Given a type, type parameter, method or local function that starts with a small letter, or a parameter, local variable or local constant that starts with a capital letter or `_`, `dotnet build` fails under `src` and `tests`, for `async` methods too (rule IDE1006). A test name in words with underscores succeeds; a record's positional parameters are not checked.
- [x] 22. Given the coding-guidelines skill, it states once which names are `PascalCase` and which `camelCase`: types, methods, constant fields, static readonly fields and enum values are `PascalCase`; everything local, local constants too, is `camelCase`; a local function counts as a method; other private fields stay `_camelCase`. Properties and events are not part of this rule. The skill says that review, not the build, checks the first letter of enum values.

### Explicit types
- [x] 23. Given `var` under `src` or `tests` where the type has a name (a local variable, also in `for`, `foreach`, `using`, `out` or a deconstruction), `dotnet build` fails (rule IDE0008); with the type written out, or with `var` for an anonymous type, it succeeds.
- [x] 24. Given `clean-csharp.md`, it states once that a variable is declared with its type and `var` only stands where no type name can take its place: an anonymous type, or a pattern that must also match null (`{ Name: var name }`). The build checks this, except in patterns (`is var x`, `case var x`), which review checks. No other example in the file breaks the rule.

### Test names and mocks
- [x] 25. Given a test method (marked as a test for xunit) in the test project whose name starts with neither `Assert_` nor `I_`, `dotnet test` fails and names it.
- [x] 26. Given a type in the test project, or a file under `tests` outside `bin` and `obj`, whose name has the word fake, stub, dummy or stand-in (also in the plural, written in lower case, PascalCase or capitals; `standin`, `stand_in`, `StandIn` and `Stub2` too), `dotnet test` fails and names it. A word that only holds one of them, such as `Stubborn`, is free.
- [x] 27. Given the coding-guidelines skill, it marks both rules `(build: dotnet test)` and says what stays with review: whether a test name is a sentence, whether `I_` is used only by end-to-end tests, and other words for a mock in every other name, in text and in folder names.
