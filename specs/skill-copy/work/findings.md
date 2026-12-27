# Findings before the plan

Tried on the cloud machine, .NET SDK 10.0.116, at spec commit e0329eb.

## Decided: one file cannot hold the tool

The owner chose way A on 27 Dec 2026. The spec says so since the commit after 7415841.

Later that day, in a review of this file, the owner asked to "just split into one file per tool". Decided: `skill-copy` stays one tool, with one folder and one command line, and each of `copy`, `check` and `update` has a file of its own. Way C stays rejected.

The spec asks for three things that do not fit together:

- The tool is a program in one file, `tools/skill-copy/SkillCopy.cs` (Description, "Decided by the user"), and its folder's `Directory.Build.props` and `Directory.Build.targets` are empty (Design, "The tool folders").
- Its code keeps the starter's build rules (criterion 2). One of them refuses a file of more than 300 lines of code (S104, build-rules criterion 10).
- The file holds `copy`, `check` and `update`: criteria 5 to 9, 11 and 14 to 28.

Tried: `PrStatus.cs` beside copies of the starter's rule files, grown to 319 lines of code, then `dotnet build`: "error S104: This file has 319 lines, which is greater than 300 authorized."

The three helpers have 222 to 232 lines each for 6 to 9 criteria and one command. This tool has 24 criteria and three commands. Counted part by part in the helpers' style, it comes to about 580 lines of code: about 280 for `copy` and `check`, about 300 for `update`.

### Ways out, for the owner

| Way | What changes in the spec | |
|---|---|---|
| A. The tool is several files in its folder. `SkillCopy.cs` stays the file that is started, so the command stays the same. The folder's own `Directory.Build.targets` adds the other files with one `Compile` line | "A program in one file" becomes "started from one file" for this tool. Its `Directory.Build.targets` is not empty. The test of criterion 2 builds all files of the folder | Recommended |
| B. The tool folders are free of the 300 line rule, or get a higher limit | A build rule of the user is loosened for the tools | No: the limit is there to keep files readable |
| C. Two tools, such as `skill-copy` (`copy`, `check`) and `skill-update` | A fifth tool folder, other commands in the criteria. `update` alone is at the limit | No |

Way A was tried: a second file added by `<Compile Include="$(MSBuildThisFileDirectory)*.cs" Exclude="$(MSBuildThisFileDirectory)Main.cs" />` in the folder's `Directory.Build.targets` is compiled by `dotnet run Main.cs`, also when started by its full path from another folder. Beside the starter's rule files, a missing brace in the second file fails the build (IDE0011), so the rules reach every file. No file differs between the repositories, so criterion 1 holds.

### What way A needs besides: a hash line

Tried on 27 Dec 2026: a tool folder with `Demo.cs` and `Second.cs`, added by the `Compile` line.

| Tried | Result |
|---|---|
| `dotnet run Demo.cs`, then a change in `Second.cs` only, then `dotnet run Demo.cs` | The old program runs: nothing is built |
| Then a new time stamp on `Demo.cs`, or a change in the folder's `Directory.Build.targets` | Built again, the new program runs |

Main has the same problem for `tools/shared` and solves it with the line `#:property SharedHash=<hash>` in each tool's file, kept by a test (pr-status criterion 8). The spec now asks the same for this tool's own files: criterion 37.

## Decided: the code the tools share since SFGR-354

The owner chose way A on 27 Dec 2026: `tools/shared` stays the one home and is copied by hand with the tool folders; SFGR-376 automates that later. The spec says so since the commit after 11f8fdd.

Found on 27 Dec 2026, with main at 0816a73 merged into this branch. The spec was accepted before that merge and does not know it.

Main now has `tools/shared/GitHub.cs` and `tools/shared/ProgramRun.cs`. pr-status and check-open-prs use them: `tools/Directory.Build.targets` adds `shared/*.cs` to a tool whose file says `#:property UsesSharedTools=true`. The pr-status spec, criterion 7, says this code exists once, in `tools/shared`.

The skill-copy spec says the opposite in four places:

- "Each tool folder holds what it takes to run under another root pin", and a helper is a program in one file (Decided by the user).
- A project copies a tool folder by hand (Out of scope, Decided by the user). The folder alone no longer builds.
- A tool folder has an empty `Directory.Build.targets` (Design, "The tool folders"). The nearest such file wins, so `tools/Directory.Build.targets` is no longer read.
- A tool folder is there when it holds a `global.json` (criterion 27). One without `tools/shared` is there and does not build.

Tried in a scratch repository whose root pins SDK 8.0.100 without roll forward and has build files that would break a tool, with main's `tools/` copied in:

| Tried | Result |
|---|---|
| pr-status with the folder files as the spec lists them, started from its folder | "error CS0103: The name 'GitHub' does not exist in the current context": the empty `Directory.Build.targets` cuts the shared code off |
| The folder's own `Directory.Build.targets` adds `../shared/*.cs`, and there is no `tools/Directory.Build.targets` | Builds and runs |
| No `Directory.Build.targets` in the folder, `tools/Directory.Build.targets` as on main | Builds and runs: it is nearer than the root's, which does not reach the tool |
| The folder's `Directory.Build.targets` imports the one in `tools/` | Builds and runs |
| A root `.editorconfig` that turns a warning in `tools/shared/GitHub.cs` into an error, the tool folder with its own `.editorconfig` | The build fails: the tool folder's file does not cover `tools/shared` |
| The same, with an `.editorconfig` with `root = true` in `tools/shared` | Still fails: the build reads only the files above the tool folder |
| The same, with `tools/.editorconfig` with `root = true`, or with the tool's `Directory.Build.targets` naming `tools/shared/.editorconfig` as `EditorConfigFiles` | Builds and runs, both |
| Way A and the shared code together: one `Directory.Build.targets` with a `Compile` line for the folder's other files and one for `../shared/*.cs` | Builds and runs, also started by its full path from another folder |

### The ways out that the owner had

| Way | What changes | |
|---|---|---|
| A. `tools/shared` stays the one home and travels with the tools. A project copies `tools/shared` together with a tool folder. Each tool folder's own `Directory.Build.targets` adds `../shared/*.cs` and names `tools/shared/.editorconfig`; `tools/Directory.Build.targets` goes | skill-copy spec: "complete in itself" becomes "its folder and `tools/shared`" in the four places above, criterion 1 and the test of criterion 2 take `tools/shared` in, and a tool folder that uses shared code is there only with `tools/shared`. pr-status criteria 7 and 8 stay. skill-copy uses the shared code for `git` and `gh` | Recommended: least to build, and what was merged today stays |
| B. `tools/shared` holds the originals, and each tool folder that uses them holds copies, which a test keeps equal | The skill-copy spec stays as it is: every folder is complete in itself. pr-status criterion 7 becomes "one original", and every change to shared code needs the copies written again | Possible. More to build and to keep |
| C. The sharing is undone: each tool has its own code again | pr-status criteria 7 and 8, merged today, go. skill-copy would be the third tool with its own program start | No |

With way A a project has to copy all tool folders that use shared code at the same starter commit, because they share one `tools/shared`. SFGR-376 brings them with the copy later.

## Tried and fine, for the plan

- A helper in a folder as the Design lists it, under a root that pins SDK 8.0.100 without roll forward and has a `Directory.Build.props` with an unknown package, a `Directory.Build.targets` that raises an error, central package versions and an `.editorconfig` with rules as errors: `(cd tools/pr-status && dotnet run PrStatus.cs)` builds and runs. `#:property RestoreLockedMode=true` may stay: no `packages.lock.json` is asked for or written.
- Criterion 2: the tool's file beside copies of the root `Directory.Build.props`, `.editorconfig`, `CodeMetricsConfig.txt`, `SonarLint.xml` and `global.json`, then `dotnet build <Name>.cs`, passes in about 2 seconds once the analyzers are restored; with a brace taken out it fails with IDE0011. `dotnet build <Name>.cs -v q -nologo` fails with MSB4025 (the file is read as a project); `--verbosity quiet --nologo` works.
- A program in one file reads its own folder with `AppContext.GetData("EntryPointFileDirectoryPath")`, whatever folder it was started from. wait-job needs it for criterion 3.
- `.githooks/test-check.sh` runs the check in a folder without `tools/`: slice 8 has to change it with `.githooks/check`.
