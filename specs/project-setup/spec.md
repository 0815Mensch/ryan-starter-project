# Project setup

## Description
The first session of a project copied from the starter walks the user through its setup. The setup asks for language and framework first. The starter is written for C#; for another language, the setup swaps the C# parts for that language's formatter, linter, test runner and sample.

## Acceptance criteria

### Asking first
- [ ] 1. Given the setup starts, then the session asks for language and framework before it changes any file.
- [ ] 2. Given C#, then the setup goes on with the same steps as before.
- [ ] 3. Given another language, then before any file changes the session proposes a formatter, a linter and a test runner, and goes on only after the user confirms them.

### Swapping to another language
- [ ] 4. Given confirmed tools, then the session replaces the check script, the CI file, the install script, the coding guidelines, the lines of the skills that say all code is C#, the sample, and the documents that describe the C# sample or check. The skills, hooks and review process otherwise stay, and .NET stays installed. It adds a Dependabot entry for the new language and keeps the existing entries.
- [x] 11. Given another language, then the project is still renamed to a name that is a C# identifier, and the helper scripts, their .NET tests and the C# guideline stay.
- [ ] 5. Given another language, then the session offers to remove the model benchmark (`tools/model-bench`, not the local model's benchmark), and removes it only on a yes.

### Done
- [ ] 6. Given another language, then the setup counts as done only after the new check ran the formatter, the linter and the tests and passed, the check failed once for each of the three on a deliberately broken line (wrong format, a lint finding, a failing test), and reviewers passed the changes in a code and a security review against the guide's section, and CI passed on the pushed commit.
- [ ] 7. Given another language, then the session pushes nothing of the setup before the swap is committed and both reviews passed. After the push it reports the CI result.
- [ ] 8. Given a setup that stopped before it counts as done, when the user asks a new session to go on, then it asks for language and tools again and goes on at the first step not done.

### Guide
- [x] 9. Given a person who sets up without a session, then the setup guide gives the same steps for another language, and the README says that C# is the default.
- [x] 10. Given the guide's steps followed for one other language, then `sh .githooks/check` passes, and fails once for each of a wrong format, a lint finding and a failing test, with the benchmark removed and with it kept.
