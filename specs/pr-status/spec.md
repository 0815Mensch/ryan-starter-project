# pr-status

## Description
A session spends many calls to learn the state of the open pull requests. `dotnet run tools/pr-status/PrStatus.cs`, run inside a clone, prints it for the repository of `origin`, one line each. It reads with `gh api` and changes nothing.

## Acceptance criteria

### The line
- [x] 1. Given open pull requests, then one line each: number, "draft" if it is one, mergeable (yes, no, unknown), checks on the last commit (passed, failed, running, none), review (yes, old, no), proof (yes, old, no), title.

### Review and proof
- [x] 2. They are read from the pull request's conversation comments. A proof comment contains "Proof of testing". A review comment contains the word "review" and a table whose first column is headed "Criterion", "#" or "number". One comment can be both. Each is "yes" when such a comment names the last commit (its first 7 characters), "old" when there is one but none names it, else "no". Upper or lower case does not matter.
- [x] 3. Only comments by the owner, a member or a collaborator count: anyone can comment on a public repository.

### Title, problems and use
- [x] 4. A title is printed without control characters and cut at 80 characters.
- [x] 5. With no open pull request it says so. When `gh` or `git` fails, it prints one line with the reason and exits with 1.
- [x] 6. The reviewing-work skill says to use it, and that after a clean fix pass the review table comment is posted again, naming the new commit.

### Code shared by the tools
- [ ] 7. Finding the repository of `origin`, reading all pages of a GitHub list (with the page size and the length of a short commit) and starting a program and reading its output each exist once, in `tools/shared`. Both `pr-status` and `check-open-prs` use them, and the tests start programs with the same code. Both tools still start with `dotnet run <file>` and print and exit as before; the other tools under `tools/` build as before.
- [ ] 8. Given a change in `tools/shared`, when a tool that uses it does not carry the new hash, then a test fails and names the line to write.

## Scope
In: the repeated code of the two tools and of the test helper that starts programs. Out: `WaitJob.cs`, any change in what a tool prints.
Assumptions: the programs a tool starts may get a closed input in both tools (`git remote get-url` and `gh api` never read it; before, only `check-open-prs` closed it). A test helper closes the input only when the test asks for it, as before.

## Design
- `dotnet run <file>` on SDK 10.0.116 builds again only when the tool file, one of its `#:` lines or an implicit build file changes. It does not look at a `#:project` reference or at sources added by a targets file, so it would run a stale build after a change in them; two tools that build a shared project at the same time can also fail on its files. `#:include` does not exist in this SDK.
- So `tools/Directory.Build.targets` compiles `tools/shared/*.cs` into each tool that sets `#:property UsesSharedTools=true`, and each such tool carries `#:property SharedHash=<hash>`: changing that line makes `dotnet run` build again. The hash covers the names and contents of `tools/shared/*.cs`, with line endings made equal. A tool without `UsesSharedTools` cannot use the shared types (it does not build), so the hash test finds every user by that line.
- `tools/shared/ProgramRun.cs`: `record ProgramRun(int ExitCode, string Output, string Errors)`. `Start(ProcessStartInfo)` reads output and errors, and closes the input when the caller redirected it. `Start(program, arguments)` redirects and so closes it. The check of `check-open-prs` needs a working directory, so it uses `Start(ProcessStartInfo)` and sets `RedirectStandardInput` itself; its test lets a shell pipe a line into the tool and expects the check not to get it. `ReadOutput(program, arguments)` throws `InvalidOperationException` "<program> failed: <first error line>". The test project compiles this one file.
- `tools/shared/GitHub.cs`: `Remote`, `ShortCommitLength`, `FindRepository`, `BuildApiPath`, `Read`, `ReadList` (100 per page).
- `PrepareScript` of the tests becomes `ToolScript.Prepare`, in its own file.

## Slices
1. Move the repeated code to `tools/shared`, with the hash and its test - tests: 7 (the existing tests, expectations unchanged, and one that pins the closed input of a check), 8.
