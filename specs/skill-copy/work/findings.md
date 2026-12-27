# Findings before the plan

Tried on the cloud machine, .NET SDK 10.0.116, at spec commit e0329eb.

## Blocker: one file cannot hold the tool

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

## Tried and fine, for the plan

- A helper in a folder as the Design lists it, under a root that pins SDK 8.0.100 without roll forward and has a `Directory.Build.props` with an unknown package, a `Directory.Build.targets` that raises an error, central package versions and an `.editorconfig` with rules as errors: `(cd tools/pr-status && dotnet run PrStatus.cs)` builds and runs. `#:property RestoreLockedMode=true` may stay: no `packages.lock.json` is asked for or written.
- Criterion 2: the tool's file beside copies of the root `Directory.Build.props`, `.editorconfig`, `CodeMetricsConfig.txt`, `SonarLint.xml` and `global.json`, then `dotnet build <Name>.cs`, passes in about 2 seconds once the analyzers are restored; with a brace taken out it fails with IDE0011. `dotnet build <Name>.cs -v q -nologo` fails with MSB4025 (the file is read as a project); `--verbosity quiet --nologo` works.
- A program in one file reads its own folder with `AppContext.GetData("EntryPointFileDirectoryPath")`, whatever folder it was started from. wait-job needs it for criterion 3.
- `.githooks/test-check.sh` runs the check in a folder without `tools/`: slice 8 has to change it with `.githooks/check`.
