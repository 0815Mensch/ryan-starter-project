# skill-copy Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One original of every shared skill in the starter's `skills/`, copied by `tools/skill-copy` into `.claude/skills` and `.agents/skills` of every repository, checked, and brought to a project with one command that ends in a pull request; and all four tool folders run under any root.

**Architecture:** `tools/skill-copy/SkillCopy.cs` is the file that is started; the folder's other `.cs` files hold one job each and are added by the folder's `Directory.Build.targets`. The tool works on the repository its current folder is in (the nearest folder at or above it with a `.git` entry), so the command of the spec, started in `tools/skill-copy`, works on the repository that folder is in, and a test starts the starter's tool by its full path with a temporary repository as its folder. `copy` and `check` only read and write files; `update` starts `git` and `gh` and reuses `check` in the same process.

**Tech Stack:** C# on the .NET 10 SDK as a program started from a file (`dotnet run SkillCopy.cs`), no packages; `git` and `gh api`; xunit v3 in `tests/Starter.Tests`; `sh` for `.githooks/check` and its test.

**Spec:** [specs/skill-copy/spec.md](../spec.md). What was tried: [findings.md](findings.md).

## Global Constraints

- Every machine has the .NET 10 SDK. A tool uses no package, so its folder has no `packages.lock.json`.
- One tool, one folder, one command line, and one file for each command: `CopyCommand.cs`, `CheckCommand.cs`, `UpdateCommand.cs`. Code that two commands use is in a file of neither. `update` runs `check` by calling `CheckCommand.Check`.
- The command is `(cd tools/skill-copy && dotnet run SkillCopy.cs -- <command>)`, the same text in every repository. No file of a tool folder or of the shared code (`tools/shared`) differs between the repositories.
- Exit code 0 when all is well or nothing is to do, 1 for every refusal and failure. Every message is one line on standard output, in plain English, with paths from the repository root and `/` between folders on every system.
- The tool holds no name of a repository, a tracker or a branch. The remote is `origin`. The pull request is opened with `gh api`.
- Addresses and names reach `git` and `gh` as arguments, never through a shell, and after `--` where the program takes one.
- `update` writes only into `.claude/skills`, `.agents/skills`, `AGENTS.md` and `skills.lock.json`, and runs nothing it fetched.
- Line endings never count: a file is compared and hashed with every CRLF read as LF. A hash is SHA-256 over those bytes, 64 lower-case hex characters.
- Build rules hold for every code file of a tool (criterion 2): at most 300 lines of code in a file, 30 lines in a method, 120 characters in a line, complexity 12; the file is named after its first type; no `var` where the type has a name; braces always; no bare `true`, `false` or `null` as an argument.
- coding-guidelines and `clean-csharp.md` hold: comments are deleted by default, a test double is a "mock", a test name starts with `Assert_` and is a sentence.
- All test classes that start `tools/skill-copy/SkillCopy.cs` carry `[Collection("skill-copy")]`, so that two of them never build the tool at the same time.
- After a change to a code file of `tools/skill-copy` other than `SkillCopy.cs`, write the new `#:property OwnFilesHash=` line that the test of criterion 37 names (Task 4).
- The test code in this plan is not wrapped: break every line over 120 characters, and give each test class its fields, constructor and `Dispose` as the classes beside it have them.
- One task is one slice, one story and one pull request. `<KEY>` in a commit message is the key of that story, which the coordinating session gives.
- From Task 8 on, a skill is edited under `skills/` only, and `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy)` is run before the commit.

## Review Focus

1. A `skills.lock.json` that is not JSON, or lacks `source`, `commit` or `files`: `check` and `update` say so in one line and exit with 1, without a stack trace. Test in Task 15.
2. A path in `skills.lock.json` that does not start with `skills/` or holds a `..` part: refused before a file is read, written or deleted, because `update` deletes by these paths (spec, "Security": it writes only into the two copy folders). Test in Task 15.
3. A file name with a space or a letter outside ASCII in a skill: copied, hashed, listed in the lock file and checked like any other. Tests in Tasks 4 and 16.
4. An `AGENTS.md` with Windows line endings, or without a line break at its end: a line that `update` adds stands on a line of its own and the other lines keep their endings (criterion 22: no other line changes). Test in Task 21.
5. A `project-rules` file without the heading "Not here yet" or "To the starter": read as a section without entries, not as a failure. Tests in Tasks 23 and 26.

---

## File Structure

```
tools/skill-copy/
  SkillCopy.cs           the file that is started: reads the command, prints, gives the exit code
  Layout.cs              names of the folders and files, and the repository root
  SkillFolder.cs         lists the files below a folder and makes one folder equal to another
  CopyCommand.cs         copy
  FileText.cs            line endings and hashes
  CheckCommand.cs        check: gathers the problems of every part
  LockFile.cs            reads and writes skills.lock.json
  ProjectRules.cs        the entries under a heading of skills/project-rules/SKILL.md
  Needs.cs               finds the needs in a starter, and says if one is there
  UpdateRequest.cs       ticket, --from and the rules for an address
  StarterCheckout.cs     fetches the starter and lists its shared files
  UpdateCommand.cs       the order of update
  AgentInstructions.cs   the lines of AGENTS.md that link a skill
  Checkout.cs            the project's git state: branch, changes, commit, push
  PullRequest.cs         title, description, and opening it
  global.json, Directory.Build.props, Directory.Build.targets, Directory.Packages.props, .editorconfig
tests/Starter.Tests/
  ForeignRepository.cs   a temporary repository whose root would break a tool (Tasks 1 to 4)
  ToolFolderTests.cs     criteria 1 and 2 for the four tools
  SkillRepository.cs     a temporary repository with skills, and the start of the tool in it
  UpdateSetup.cs         a starter, an origin and a project for the tests of update
  SkillCopy*Tests.cs     one class per command part, named in each task
  SkillTextTests.cs      the pointer line (criterion 12)
skills/                  the originals (Task 8); .claude/skills and .agents/skills hold the copies
```

All code of the tool is `namespace Tools;` and `internal static` unless a task says otherwise.

## Tasks 1 to 4: the four tool folders

Task 1 comes first: it creates `ForeignRepository.cs`, `ToolFolderTests.cs` and `tools/shared/.editorconfig`. Task 2 comes after Task 1, because it removes `tools/Directory.Build.targets`, which nothing reads once both tools that share code have a file of their own. Tasks 3 and 4 need only Task 1.

The commit commands of Tasks 1 to 3 name `.claude/skills`. When Task 8 is in main, name `skills .claude/skills .agents/skills` instead: the skill is edited under `skills/` then, and `copy` writes the other two.

The files of a tool folder, the same text in all four unless a task says otherwise:

| File | Content |
|---|---|
| `global.json` | `{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }` |
| `Directory.Build.props` | `<Project />` |
| `Directory.Packages.props` | `<Project />` |
| `Directory.Build.targets` | `<Project />` |
| `.editorconfig` | `root = true` |

`Directory.Build.targets` of a tool that uses `tools/shared` (pr-status, check-open-prs, skill-copy):

```xml
<Project>
  <ItemGroup>
    <Compile Include="$(MSBuildThisFileDirectory)../shared/*.cs" />
    <EditorConfigFiles Include="$(MSBuildThisFileDirectory)../shared/.editorconfig" />
  </ItemGroup>
</Project>
```

The line `#:property UsesSharedTools=true` stays in the tool's file: `SharedCodeHashTests` finds the tools that share code by it.

### Task 1: pr-status runs from its folder under any root

**Files:**
- Create: `tools/pr-status/global.json`, `tools/pr-status/Directory.Build.props`, `tools/pr-status/Directory.Packages.props`, `tools/pr-status/Directory.Build.targets` (the one for shared code), `tools/pr-status/.editorconfig`, `tools/shared/.editorconfig` (`root = true`)
- Delete: `tools/pr-status/packages.lock.json`
- Modify: `specs/pr-status/spec.md` (Description and criterion 7 name the new command), the reviewing-work and coordinating-subagents skills (the two commands that start pr-status)
- Test: `tests/Starter.Tests/ForeignRepository.cs`, `tests/Starter.Tests/ToolFolderTests.cs`

**Interfaces:**
- Consumes: `ToolLauncher`, `MockGh`, `Repository.FindRoot()`, `ProgramRun` (all exist).
- Produces, for Tasks 2 to 4:
  - `internal sealed class ForeignRepository : IDisposable` in `ForeignRepository.cs`. `ForeignRepository(string toolFolder)` makes a temporary folder with `git init -q`, the remote `origin` set to `git@github.com:acme/menu.git`, and copies of the starter's `tools/<toolFolder>` and `tools/shared` at the same places. Its root holds: `global.json` with `{ "sdk": { "version": "8.0.100", "rollForward": "disable" } }`; `Directory.Build.props` with a `PackageReference` to `No.Such.Package` version `1.0.0`; `Directory.Build.targets` with a target before `Build` that raises `<Error Text="The root reached the tool." />`; `Directory.Packages.props` with `ManagePackageVersionsCentrally` set to `true`; `.editorconfig` with `root = true` and, for `[*.cs]`, `dotnet_diagnostic.CA2007.severity = error` and `dotnet_diagnostic.CA2000.severity = error`. Tried: under this root wait-job fails without its own `.editorconfig` and passes with it; pr-status and check-open-prs break no rule that a root file can turn on today, so their file guards later code.
  - `string Root { get; }`
  - `ProcessStartInfo PrepareStartInToolFolder(string toolFile, params string[] arguments)`: `dotnet run <toolFile> -- <arguments>` with `tools/<toolFolder>` as the working folder.
  - In `ToolFolderTests`: `private static ProgramRun BuildWithTheStarterRules(string toolFolder, string toolFile, string? brokenFile)`. It copies into a temporary folder the root's `Directory.Build.props`, `.editorconfig`, `CodeMetricsConfig.txt`, `SonarLint.xml` and `global.json`, every `.cs` file of `tools/<toolFolder>`, every `.cs` file of `tools/shared` when the tool's file holds the line `#:property UsesSharedTools=true`, and a `Directory.Build.targets` with `<Compile Include="$(MSBuildThisFileDirectory)*.cs" Exclude="$(MSBuildThisFileDirectory)<toolFile>" />`; with `brokenFile`, also a file of that name with a class whose one method has an `if` without braces. It does not take `tools/shared/.editorconfig` along, which would keep the starter's rules from the shared code. It runs `dotnet build <toolFile> --verbosity quiet --nologo` there (`-v q -nologo` fails with MSB4025) and deletes the folder.

- [ ] **Step 1: Write the failing tests** in `ToolFolderTests` (the class skips on Windows: the mock `gh` is a shell script)

```csharp
[Fact]
public void Assert_pr_status_starts_from_its_folder_under_a_root_that_would_break_it()
{
    using ForeignRepository repository = new ForeignRepository("pr-status");
    MockGh gh = new MockGh(Path.Combine(repository.Root, "bin"));
    gh.CreateFolderAndWriteScript();
    gh.Answer("repos/acme/menu/pulls?state=open&per_page=100&page=1", "[]");
    ProcessStartInfo start = repository.PrepareStartInToolFolder("PrStatus.cs");
    gh.PutFirstOnPath(start);

    ProgramRun run = ProgramRun.Start(start);

    Assert.Equal("No open pull request in acme/menu.\n", run.Output);
    Assert.Equal(0, run.ExitCode);
}

[Theory]
[InlineData("pr-status", "PrStatus.cs")]
public void Assert_a_tool_keeps_the_build_rules_of_the_starter(string toolFolder, string toolFile)
{
    ProgramRun build = BuildWithTheStarterRules(toolFolder, toolFile, brokenFile: null);

    Assert.True(build.ExitCode == 0, build.Output);
}

[Fact]
public void Assert_a_broken_rule_in_a_second_file_fails_the_build_of_a_tool()
{
    ProgramRun build = BuildWithTheStarterRules("pr-status", "PrStatus.cs", brokenFile: "Broken.cs");

    Assert.NotEqual(0, build.ExitCode);
    Assert.Contains("IDE0011", build.Output);
}

[Theory]
[InlineData("pr-status")]
public void Assert_every_document_starts_a_helper_from_its_folder(string toolFolder)
```

The last one reads every `.md` file under `skills`, `.claude/skills` and `.agents/skills` (those that exist), `.claude/agents/check-runner.md` and `specs/<toolFolder>/spec.md`, and asserts that none holds `dotnet run tools/<toolFolder>/`; the failure message names the files that do.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test`
Expected: the first fails with "Couldn't find a project to run" in `run.Errors` and an empty output; the last names the three files. The two build tests pass already: the root's rules still reach the tool.

- [ ] **Step 3: Add the folder files and delete `tools/pr-status/packages.lock.json`**

- [ ] **Step 4: Change the command in the documents** to `(cd tools/pr-status && dotnet run PrStatus.cs)`: the reviewing-work skill ("Before calling a PR ready"), the coordinating-subagents skill ("The daily check"), and `specs/pr-status/spec.md` (Description; in criterion 7, "Both tools still start with `dotnet run <file>`" becomes "Both tools start from their folders"). Edit a skill under `skills/` and run `copy` if Task 8 is in main, else under `.claude/skills/`.

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test`
Expected: PASS, the tests of `PrStatusTests` and `SharedCodeHashTests` too.

- [ ] **Step 6: Run the check and commit**

Run: `sh .githooks/check`
Expected: `all pass` three times and nothing else, and no `tools/pr-status/packages.lock.json` afterwards.

```bash
git add tools/pr-status tools/shared/.editorconfig tests/Starter.Tests specs/pr-status .claude/skills
git commit -m "<KEY>: pr-status runs from its folder under any root"
```

### Task 2: check-open-prs runs from its folder under any root

**Files:**
- Create: the five folder files in `tools/check-open-prs` (`Directory.Build.targets`: the one for shared code)
- Delete: `tools/check-open-prs/packages.lock.json`, `tools/Directory.Build.targets`
- Modify: `specs/check-open-prs/spec.md` (Description), the coordinating-subagents skill ("Pull requests and branches")
- Test: `tests/Starter.Tests/ToolFolderTests.cs`

**Interfaces:**
- Consumes: `ForeignRepository`, `BuildWithTheStarterRules` (Task 1).
- Produces: nothing new.

- [ ] **Step 1: Write the failing tests**: add `[InlineData("check-open-prs", "CheckOpenPrs.cs")]` to `Assert_a_tool_keeps_the_build_rules_of_the_starter`, `[InlineData("check-open-prs")]` to `Assert_every_document_starts_a_helper_from_its_folder`, and:

```csharp
[Fact]
public void Assert_check_open_prs_starts_from_its_folder_under_a_root_that_would_break_it()
```

As the test of Task 1, with `gh.Answer("repos/acme/menu/pulls?state=open&per_page=100&page=1", "[]")`, `origin` of the repository set (`git remote set-url`) to a bare repository `acme/menu.git` in a temporary folder of its own, with one commit pushed to its branch `main`, and `CheckOpenPrs.cs`. It asserts exit code 0 and `Assert.Matches(@"^Checked 0 of the open pull requests against main [0-9a-f]{7}: all pass\.\n$", run.Output)`.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the start test fails with "Couldn't find a project to run", the document test names the coordinating-subagents skill and the spec.
- [ ] **Step 3: Add the folder files; delete `tools/check-open-prs/packages.lock.json` and `tools/Directory.Build.targets`**
- [ ] **Step 4: Change the command** to `(cd tools/check-open-prs && dotnet run CheckOpenPrs.cs)` in the coordinating-subagents skill and in the spec's Description (skill folder as in Task 1, step 4).
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test`. Expected: PASS, `CheckOpenPrsTests` and `PrStatusTests` too.
- [ ] **Step 6: Check and commit.** Run: `sh .githooks/check`, expected as in Task 1.

```bash
git add -A tools tests/Starter.Tests specs/check-open-prs .claude/skills
git commit -m "<KEY>: check-open-prs runs from its folder under any root"
```

### Task 3: wait-job runs from its folder under any root and starts its job in the root

**Files:**
- Create: the five folder files in `tools/wait-job` (`Directory.Build.targets`: `<Project />`)
- Delete: `tools/wait-job/packages.lock.json`
- Modify: `tools/wait-job/WaitJob.cs`, `specs/wait-job/spec.md` (Description; new criterion 10), the writing-code-well skill, `.claude/agents/check-runner.md`
- Test: `tests/Starter.Tests/WaitJobTests.cs`, `tests/Starter.Tests/ToolFolderTests.cs`

**Interfaces:**
- Consumes: `ForeignRepository`, `BuildWithTheStarterRules` (Task 1).
- Produces: nothing new.

- [ ] **Step 1: Write the failing tests.** In `WaitJobTests`:

```csharp
[Fact]
public void Assert_the_job_runs_in_the_root_of_the_repository_the_tool_is_in()
{
    ProgramRun run = RunScript("pwd");

    Assert.Equal(0, run.ExitCode);
    Assert.Equal(Repository.FindRoot(), File.ReadAllText(_log).TrimEnd('\n'));
}
```

`RunScript` and `_log` are the ones the class has; the tool's working folder stays the temporary one. In `ToolFolderTests`: the rows `[InlineData("wait-job", "WaitJob.cs")]` and `[InlineData("wait-job")]`, and

```csharp
[Fact]
public void Assert_wait_job_starts_from_its_folder_under_a_root_that_would_break_it()
```

which starts `WaitJob.cs -- pwd` with `PrepareStartInToolFolder`, and asserts exit code 0 and that the log holds `repository.Root`.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the first names the temporary folder instead of the root; the start test fails with "Couldn't find a project to run"; the document test names the writing-code-well skill, `check-runner.md` and the spec.
- [ ] **Step 3: Start the job in the root.** In `WaitJob.Run`, the `ProcessStartInfo` gets `WorkingDirectory = FindRepositoryRoot()`. Add `private static string FindRepositoryRoot()`: two folders above `(string)AppContext.GetData("EntryPointFileDirectoryPath")!`, as a full path.
- [ ] **Step 4: Add the folder files and delete `tools/wait-job/packages.lock.json`**
- [ ] **Step 5: Change the documents.** The command becomes `(cd tools/wait-job && dotnet run WaitJob.cs -- <program> [arguments])` in the writing-code-well skill ("While writing"), and `(cd <folder>/tools/wait-job && dotnet run WaitJob.cs -- --timeout 9 sh .githooks/check)` in `.claude/agents/check-runner.md`, whose condition becomes "Where the folder has `tools/wait-job/global.json`". In `specs/wait-job/spec.md` the Description names `(cd tools/wait-job && dotnet run WaitJob.cs -- [--timeout <minutes>] <program> [arguments])`, and "The job" gets: `- [ ] 10. The job runs in the root of the repository that the tool's folder is in, not in the tool's folder.`
- [ ] **Step 6: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 7: Check and commit.** Run: `sh .githooks/check`, expected as in Task 1.

```bash
git add -A tools/wait-job tests/Starter.Tests specs/wait-job .claude/skills .claude/agents/check-runner.md
git commit -m "<KEY>: wait-job runs from its folder and starts its job in the root"
```

### Task 4: `copy`, in a tool folder that starts under any root

**Files:**
- Create: `tools/skill-copy/SkillCopy.cs`, `Layout.cs`, `SkillFolder.cs`, `CopyCommand.cs`, and the five folder files
- Test: `tests/Starter.Tests/SkillRepository.cs`, `tests/Starter.Tests/SkillCopyCopyTests.cs`, `tests/Starter.Tests/ToolFolderTests.cs`, `tests/Starter.Tests/SharedCodeHashTests.cs`

`tools/skill-copy/Directory.Build.targets` is the one for shared code with one more line in its `ItemGroup`:

```xml
    <Compile Include="$(MSBuildThisFileDirectory)*.cs" Exclude="$(MSBuildThisFileDirectory)SkillCopy.cs" />
```

`SkillCopy.cs` starts with these lines; the tests of step 1 name the two hash values:

```
#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=<hash>
#:property OwnFilesHash=<hash>
```

**Interfaces:**
- Consumes: `ForeignRepository`, `BuildWithTheStarterRules` (Task 1); `ToolLauncher.PrepareStart`, `ProgramRun`.
- Produces:
  - `Layout` in `Layout.cs`: `const string Originals = "skills"`, `static readonly string[] CopyFolders = [".claude/skills", ".agents/skills"]`, `const string SkillFile = "SKILL.md"`, and `static string FindRoot(string startFolder)`: the nearest folder at or above `startFolder` that has a `.git` entry; none throws `InvalidOperationException` with `"<startFolder> is not inside a git repository."`.
  - `SkillFolder` in `SkillFolder.cs`: `static IReadOnlyList<string> ListFiles(string folder)`: every file below `folder`, as a path from it with `/`, in ordinal order; an empty list when the folder is missing. `static IReadOnlyList<string> ListSkills(string folder)`: the names of the folders directly in it, in ordinal order; an empty list when the folder is missing. `static void MakeEqual(string originalFolder, string copyFolder)` first deletes every file of the second folder that the first does not have, and the folders that this empties, then writes every file of the first to the same path in the second. Names are compared ordinally. The order matters: a file that became a folder, or a folder that became a file, is out of the way before its path is written, and on a system that ignores case a file whose name changed only in case is deleted before the new one is written, not after. `copy` and `update` both call it.
  - `CopyCommand` in `CopyCommand.cs`: `static string Copy(string root)` returns the line to print.
  - `SkillCopy.Main(string[] arguments)` returns the exit code. It catches `InvalidOperationException`, `IOException`, `UnauthorizedAccessException`, `Win32Exception` and `JsonException`, prints the message and returns 1. Any other command line prints `Usage: copy | check | update <ticket> [--from <https address of the starter>]` and returns 1.
  - For the tests of Tasks 5 to 27, `internal sealed class SkillRepository : IDisposable` in `SkillRepository.cs`:
    - `SkillRepository()`: a temporary folder with `git init -q -b trunk`, `user.name` and `user.email` set in its own config, and the file `project-rules/SKILL.md` with the text `ProjectRulesText` under `skills`, `.claude/skills` and `.agents/skills`
    - `const string ProjectRulesText = "# Project rules\n"`
    - `string Root { get; }`
    - `void Write(string file, string text)`: `file` from the root with `/`; makes the folders; writes the text as UTF-8 without a byte order mark and with the line endings it has
    - `void WriteOriginalAndCopies(string skillFile, string text)`: `Write` under `skills/`, `.claude/skills/` and `.agents/skills/`
    - `string Read(string file)`, `bool Exists(string file)`, `void Delete(string file)`
    - `ProcessStartInfo PrepareTool(params string[] arguments)`: `ToolLauncher.PrepareStart(toolFile: "skill-copy/SkillCopy.cs", workingFolder: Root, arguments)`
    - `ProgramRun RunTool(params string[] arguments)`: starts `PrepareTool`
    - `string RunGit(params string[] arguments)`: runs `git` in `Root`, asserts exit code 0, returns the output
    - `Dispose()` deletes the folder, read-only files too

- [ ] **Step 1: Write the failing tests.** `SkillCopyCopyTests`, with `private readonly SkillRepository _repository = new SkillRepository();`:

```csharp
[Fact]
public void Assert_copy_writes_every_original_into_both_copy_folders()
{
    _repository.Write("skills/cooking/SKILL.md", "boil\n");
    _repository.Write("skills/cooking/recipes/cr\u00e8me br\u00fbl\u00e9e.md", "burn the sugar\n");

    ProgramRun run = _repository.RunTool("copy");

    Assert.Equal("Skills copied into .claude/skills and .agents/skills: 2\n", run.Output);
    Assert.Equal(0, run.ExitCode);
    Assert.Equal("boil\n", _repository.Read(".claude/skills/cooking/SKILL.md"));
    Assert.Equal("burn the sugar\n", _repository.Read(".agents/skills/cooking/recipes/cr\u00e8me br\u00fbl\u00e9e.md"));
}

[Fact]
public void Assert_copy_removes_a_file_that_its_skill_no_longer_has()
{
    _repository.Write("skills/cooking/SKILL.md", "boil\n");
    _repository.Write(".claude/skills/cooking/old/roast.md", "roast\n");

    _repository.RunTool("copy");

    Assert.False(_repository.Exists(".claude/skills/cooking/old/roast.md"));
}

[Fact]
public void Assert_copy_leaves_the_folder_of_a_skill_that_has_no_original_here()
{
    _repository.Write(".claude/skills/serving/SKILL.md", "serve\n");

    _repository.RunTool("copy");

    Assert.Equal("serve\n", _repository.Read(".claude/skills/serving/SKILL.md"));
}

[Fact]
public void Assert_copy_follows_a_file_that_became_a_folder_and_a_folder_that_became_a_file()
{
    _repository.Write("skills/cooking/SKILL.md", "boil\n");
    _repository.Write("skills/cooking/recipes", "one list\n");
    _repository.Write("skills/cooking/knives/paring.md", "sharp\n");
    _repository.Write(".claude/skills/cooking/recipes/soup.md", "leek\n");
    _repository.Write(".claude/skills/cooking/knives", "all knives\n");

    ProgramRun run = _repository.RunTool("copy");

    Assert.Equal(0, run.ExitCode);
    Assert.Equal("one list\n", _repository.Read(".claude/skills/cooking/recipes"));
    Assert.Equal("sharp\n", _repository.Read(".claude/skills/cooking/knives/paring.md"));
}
```

In `ToolFolderTests`: the row `[InlineData("skill-copy", "SkillCopy.cs")]` for the build rules, and

```csharp
[Fact]
public void Assert_skill_copy_starts_from_its_folder_under_a_root_that_would_break_it()
```

which writes `skills/cooking/SKILL.md` into the foreign repository, starts `SkillCopy.cs -- copy` with `PrepareStartInToolFolder`, and asserts exit code 0 and that `.claude/skills/cooking/SKILL.md` exists there.

In `SharedCodeHashTests` (criterion 37), with `ComputeHash` changed to take the files instead of their folder:

```csharp
[Fact]
public void Assert_skill_copy_carries_the_hash_of_its_other_files()
{
    string folder = Path.Combine(Repository.FindRoot(), "tools", "skill-copy");
    string toolFile = Path.Combine(folder, "SkillCopy.cs");
    string hashLine = $"#:property OwnFilesHash={ComputeHash(Directory.GetFiles(folder, "*.cs").Except([toolFile]))}";

    Assert.True(File.ReadAllLines(toolFile).Contains(hashLine), $"{toolFile} needs the line: {hashLine}");
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: every new test fails, because `tools/skill-copy/SkillCopy.cs` does not exist.
- [ ] **Step 3: Write the folder files, `Layout` and `SkillFolder`**
- [ ] **Step 4: Write `CopyCommand` and `SkillCopy.Main`.** `Copy` calls `SkillFolder.MakeEqual` for each name of `SkillFolder.ListSkills(<root>/skills)` and each folder of `Layout.CopyFolders`. The line is `Skills copied into .claude/skills and .agents/skills: <number of skills>`. `Main` takes the root from `Layout.FindRoot(Directory.GetCurrentDirectory())`.
- [ ] **Step 5: Write the two hash lines** that the failing tests name into `SkillCopy.cs`.
- [ ] **Step 6: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 7: Check and commit.** Run: `sh .githooks/check`, expected as in Task 1.

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: copy the originals of the skills into both copy folders"
```

## Tasks 5 to 7: `check` without a lock file

### Task 5: `check` for originals and their copies

**Files:**
- Create: `tools/skill-copy/CheckCommand.cs`
- Modify: `tools/skill-copy/SkillCopy.cs` (the command `check`, the hash line)
- Test: `tests/Starter.Tests/SkillCopyCheckTests.cs`

**Interfaces:**
- Consumes: `Layout`, `SkillFolder.ListFiles`, `SkillFolder.ListSkills`, `SkillRepository` (Task 4).
- Produces, in `CheckCommand.cs`:
  - `static CheckResult CheckCommand.Check(string root)`
  - `internal sealed record CheckResult(int SkillCount, IReadOnlyList<string> Problems)` with `bool IsClean` (no problem) and `string Describe()`: when clean the line `Skills checked, every copy as it should be: <SkillCount>`, else the problems, one per line, in ordinal order.
  - `SkillCopy.Main` prints `Describe()` for `check` and returns 0 when clean, else 1.
  - `private static IEnumerable<string> FindProblemsOfOriginals(string root)` in `CheckCommand`: later tasks add one such method per kind of problem, and `Check` joins them.

- [ ] **Step 1: Write the failing tests.** `SkillCopyCheckTests`, with a `SkillRepository _repository` and a constructor that calls `_repository.WriteOriginalAndCopies("cooking/SKILL.md", "boil\n")` and `_repository.WriteOriginalAndCopies("cooking/recipes/soup.md", "leek\n")`:

```csharp
[Fact]
public void Assert_check_of_right_copies_gives_one_line_with_the_number_of_skills()
{
    ProgramRun run = _repository.RunTool("check");

    Assert.Equal("Skills checked, every copy as it should be: 2\n", run.Output);
    Assert.Equal(0, run.ExitCode);
}

[Fact]
public void Assert_check_names_a_copy_that_differs_from_its_original()
{
    _repository.Write(".agents/skills/cooking/SKILL.md", "fry\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        ".agents/skills/cooking/SKILL.md differs from skills/cooking/SKILL.md. "
        + "Change only the original, then run copy.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
}

[Fact]
public void Assert_check_names_every_problem_and_not_only_the_first()
{
    _repository.Write(".agents/skills/cooking/SKILL.md", "fry\n");
    _repository.Delete(".claude/skills/cooking/recipes/soup.md");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        ".agents/skills/cooking/SKILL.md differs from skills/cooking/SKILL.md. "
        + "Change only the original, then run copy.\n"
        + ".claude/skills/cooking/recipes/soup.md is missing. Change only the original, then run copy.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the three fail with the usage line as output.
- [ ] **Step 3: Write `CheckCommand.Check`, `CheckResult` and the command in `Main`.** `SkillCount` is the number of skills under `skills/`. A copy differs when its bytes differ (Task 7 changes that).
- [ ] **Step 4: Run to verify they pass.** Run: `dotnet test`. Expected: PASS after the new `OwnFilesHash` line is written.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyCheckTests.cs
git commit -m "<KEY>: check the copies against their originals"
```

### Task 6: `check` names a file that belongs to no original

**Files:**
- Modify: `tools/skill-copy/CheckCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyCheckTests.cs`

**Interfaces:**
- Consumes: `CheckCommand.Check`, `SkillFolder.ListFiles` (Tasks 4 and 5).
- Produces: `private static IEnumerable<string> FindFilesWithoutOrigin(string root)` in `CheckCommand`: every file below a copy folder that has no original at the same path. Task 15 adds the lock file to it.

- [ ] **Step 1: Write the failing test**

```csharp
[Theory]
[InlineData(".claude/skills/serving/SKILL.md")]
[InlineData(".agents/skills/cooking/old/roast.md")]
[InlineData(".claude/skills/notes.md")]
public void Assert_check_names_a_file_in_a_copy_folder_that_belongs_to_no_original(string file)
{
    _repository.Write(file, "serve\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal($"{file} belongs to no original. Move it to skills/ or delete it.\n", run.Output);
    Assert.Equal(1, run.ExitCode);
}
```

- [ ] **Step 2: Run to verify it fails.** Run: `dotnet test`. Expected: three failures, the output is the line of a clean check.
- [ ] **Step 3: Write `FindFilesWithoutOrigin` and join it in `Check`**
- [ ] **Step 4: Run to verify it passes.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyCheckTests.cs
git commit -m "<KEY>: check names a file that belongs to no original"
```

### Task 7: Line endings do not count

**Files:**
- Create: `tools/skill-copy/FileText.cs`
- Modify: `tools/skill-copy/CheckCommand.cs`, `tools/skill-copy/SkillFolder.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyCheckTests.cs`, `tests/Starter.Tests/SkillCopyCopyTests.cs`

**Interfaces:**
- Consumes: `CheckCommand`, `SkillFolder.MakeEqual` (Tasks 4 and 5).
- Produces, in `FileText.cs`:
  - `static byte[] FileText.ReadWithUnixLineEndings(string path)`: the file's bytes with every pair CR LF replaced by LF. A CR alone stays.
  - `static bool FileText.HaveSameText(string firstPath, string secondPath)`

- [ ] **Step 1: Write the failing tests.** In `SkillCopyCheckTests`:

```csharp
[Fact]
public void Assert_check_takes_a_copy_with_windows_line_endings_as_the_same()
{
    _repository.WriteOriginalAndCopies("cooking/SKILL.md", "boil\nserve\n");
    _repository.Write(".claude/skills/cooking/SKILL.md", "boil\r\nserve\r\n");

    Assert.Equal(0, _repository.RunTool("check").ExitCode);
}

[Fact]
public void Assert_check_takes_a_carriage_return_alone_as_a_difference()
{
    _repository.WriteOriginalAndCopies("cooking/SKILL.md", "boil\nserve\n");
    _repository.Write(".claude/skills/cooking/SKILL.md", "boil\rserve\n");

    Assert.Equal(1, _repository.RunTool("check").ExitCode);
}
```

In `SkillCopyCopyTests`:

```csharp
[Fact]
public void Assert_copy_leaves_a_copy_that_differs_only_in_its_line_endings()
{
    _repository.Write("skills/cooking/SKILL.md", "boil\nserve\n");
    _repository.Write(".claude/skills/cooking/SKILL.md", "boil\r\nserve\r\n");

    _repository.RunTool("copy");

    Assert.Equal("boil\r\nserve\r\n", _repository.Read(".claude/skills/cooking/SKILL.md"));
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the first and the third fail; the second passes already.
- [ ] **Step 3: Write `FileText`; `CheckCommand` compares with `HaveSameText`; `SkillFolder.MakeEqual` writes a file only when `HaveSameText` is false or the copy is missing**
- [ ] **Step 4: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: line endings do not count in copy and check"
```

## Tasks 8 to 14: the starter's skills and documents

### Task 8: The originals move to `skills/`

One pull request: the starter's check fails with any part of it missing.

**Files:**
- Move: every file of `.claude/skills/` to the same path under `skills/`
- Create: `.claude/skills/**` and `.agents/skills/**`, written by `copy`
- Modify: `skills/reviewing-work/SKILL.md`, `skills/handling-tickets/SKILL.md`, `skills/writing-code-well/SKILL.md` (a link becomes a path), `docs/wiki/how-we-work.md`, `docs/wiki/testing.md` (links to the originals), `.githooks/check`, `.githooks/test-check.sh`, `specs/docs-wiki/spec.md`
- Test: `tests/Starter.Tests/SkillCopyStarterTests.cs`, `tests/Starter.Tests/WikiTests.cs`

**Interfaces:**
- Consumes: the commands `copy` and `check` (Tasks 4 to 7); `ToolLauncher.PrepareStart`, `Repository.FindRoot()`.
- Produces: the folders of the layout. `AGENTS.md` goes on linking every skill by its copy in `.claude/skills`, so `AgentInstructionsTests` stays as it is.

- [ ] **Step 1: Write the failing tests.** `SkillCopyStarterTests` (criterion 10):

```csharp
[Fact]
public void Assert_the_copies_of_the_starter_are_as_they_should_be()
{
    string root = Repository.FindRoot();

    ProgramRun run = ProgramRun.Start(ToolLauncher.PrepareStart("skill-copy/SkillCopy.cs", root, "check"));

    Assert.True(run.ExitCode == 0, run.Output);
    Assert.Equal(
        Directory.GetDirectories(Path.Combine(root, "skills")).Length,
        Directory.GetDirectories(Path.Combine(root, ".agents", "skills")).Length);
}
```

In `WikiTests.WriteWikiWithProblems` (criteria 29 and 30) add `Write(".claude/skills/a/SKILL.md", "[gone](gone.md)");` and `Write(".agents/skills/a/SKILL.md", "");`, and put `".claude/skills/a/SKILL.md: broken link gone.md"` first in the expected list of `Assert_every_kind_of_problem_is_found`. No line "is not linked in the wiki" comes for the two files.

In `.githooks/test-check.sh`: the mock `dotnet` gets the case

```sh
  *' run '*)
    echo 'Skills checked, every copy as it should be: 2'
    [ "$MOCK" != copies ] || { echo '.claude/skills/a/SKILL.md differs from skills/a/SKILL.md'; exit 1; } ;;
```

the work folder gets `mkdir -p tools/skill-copy` with an empty `tools/skill-copy/SkillCopy.cs` before `git add .`, the green run gets `ran '^run SkillCopy.cs -- check'`, and after it:

```sh
run copies
refuses 'changed copy'
says '.claude/skills/a/SKILL.md differs from skills/a/SKILL.md'
! grep -q '^restore ' "$DOTNET_LOG" || fail 'changed copy: the build ran'
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test` and `sh .githooks/test-check.sh`. Expected: the starter test fails and lists every file of `.claude/skills` as belonging to no original; the wiki test lists two lines more than expected; the script prints `FAIL dotnet did not get: ^run SkillCopy.cs -- check` and `FAIL changed copy: want a refusal`.
- [ ] **Step 3: Move the originals.** Run: `git mv .claude/skills skills`
- [ ] **Step 4: Turn the three links that leave the skills into paths.** In `skills/reviewing-work/SKILL.md`, `([reviewer.md](../../agents/reviewer.md): no edit or subagent tools)` becomes ``(`.claude/agents/reviewer.md`: no edit or subagent tools)``. In `skills/handling-tickets/SKILL.md`, `([ticket-keeper.md](../../agents/ticket-keeper.md))` becomes ``(`.claude/agents/ticket-keeper.md`)``. In `skills/writing-code-well/SKILL.md`, `([check-runner.md](../../agents/check-runner.md))` becomes ``(`.claude/agents/check-runner.md`)``.
- [ ] **Step 5: Write the copies.** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy)`. Expected: `Skills copied into .claude/skills and .agents/skills: 12`
- [ ] **Step 6: Link the originals in the wiki.** In `docs/wiki/how-we-work.md` and `docs/wiki/testing.md`, every link that starts with `../../.claude/skills/` starts with `../../skills/`.
- [ ] **Step 7: Free the copies from the wiki link.** In `WikiTests.FindMissingLinks`, a file whose path starts with `.claude/skills/` or `.agents/skills/` is left out of `unlinked`. In `specs/docs-wiki/spec.md`, criterion 4 gets the sentence "A copy of a skill under `.claude/skills` or `.agents/skills` needs no link." and its box becomes `[ ]` until this pull request is finalized; the last line names "`skills`, `.claude/skills` and `.agents/skills` included".
- [ ] **Step 8: Run `check` in the repo's check.** In `.githooks/check`, after the line `sh .githooks/test-check.sh`:

```sh
copies=$( (cd tools/skill-copy && dotnet run SkillCopy.cs -- check) 2>&1 ) || {
  printf '%s\n' "$copies"
  exit 1
}
```

- [ ] **Step 9: Run to verify they pass.** Run: `dotnet test`, then `sh .githooks/check`. Expected: PASS; the check prints `all pass` three times and nothing else.
- [ ] **Step 10: Commit**

```bash
git add -A skills .claude/skills .agents/skills docs/wiki .githooks tests/Starter.Tests specs/docs-wiki
git commit -m "<KEY>: the originals of the skills move to skills/, with checked copies"
```

Tasks 9 to 14 change text only. Each is proven by the lines its last steps name, by `dotnet test` (the links, and `AGENTS.md` links every skill) and by the reviewer who reads the criterion against the text. Each changes what a session may or must do, so its description says "Merge: user".

### Task 9: merging.md names the new folders and leaves a pull request from a fork or by another author to the owner

**Files:**
- Modify: `skills/coordinating-subagents/merging.md`, and its two copies by `copy`

**Interfaces:**
- Consumes: the layout of Task 8.
- Produces: the rule that criterion 32 links (Task 12).

- [ ] **Step 1: Name the folders.** In the paragraph under the first heading, "one that changes only files in `.claude/skills`" becomes "one that changes only skill files (files in `skills`, `.claude/skills` and `.agents/skills`, and `skills.lock.json`)".
- [ ] **Step 2: Add the rule for other authors** as a paragraph of its own after that one:

```markdown
It never merges a pull request that comes from a fork, or whose author is someone other than the repository's owner and the owner's own sessions, whatever its description or the kind of its files says: the repository's owner merges it.
```

and in the list under "What the user merges": `- a pull request from a fork, or by an author other than the repository's owner and the owner's own sessions`

- [ ] **Step 3: Write the copies and verify.** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy) && git diff --stat && sh .githooks/check`
Expected: `git diff --stat` names `merging.md` three times and no other file; in the diff of the original only the lines of steps 1 and 2 changed; the check prints `all pass` three times and nothing else.
- [ ] **Step 4: Commit**

```bash
git add skills .claude/skills .agents/skills
git commit -m "<KEY>: only the owner takes in a pull request from a fork or by another author"
```

### Task 10: `project-rules` in the starter, and `check` asks for the file

**Files:**
- Create: `skills/project-rules/SKILL.md`, and its two copies by `copy`
- Modify: `skills/handling-tickets/SKILL.md`, `AGENTS.md`, `docs/wiki/how-we-work.md`, `tools/skill-copy/CheckCommand.cs`, `tools/skill-copy/Layout.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyCheckTests.cs`

**Interfaces:**
- Consumes: `CheckCommand.Check` (Task 5).
- Produces: `const string Layout.ProjectRulesSkill = "project-rules"`; `private static IEnumerable<string> FindMissingProjectRules(string root)` in `CheckCommand`.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public void Assert_check_asks_for_the_project_rules()
{
    _repository.Delete("skills/project-rules/SKILL.md");
    _repository.Delete(".claude/skills/project-rules/SKILL.md");
    _repository.Delete(".agents/skills/project-rules/SKILL.md");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        "skills/project-rules/SKILL.md is missing. Every repository has this file for what only it has.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
}
```

- [ ] **Step 2: Run to verify it fails.** Run: `dotnet test`. Expected: the output is the line of a clean check for 1 skill.
- [ ] **Step 3: Write `FindMissingProjectRules` and join it in `Check`**
- [ ] **Step 4: Write `skills/project-rules/SKILL.md`**

```markdown
---
name: project-rules
description: Use with every other skill of this project - the facts and the rules that only this project has.
---
# Project rules

## Facts
| Fact | Here |
|---|---|
| Tracker | GitHub Issues |

## Not here yet

## To the starter
```

- [ ] **Step 5: Take the tracker from it.** In `skills/handling-tickets/SKILL.md`, "The tracker is GitHub Issues unless `AGENTS.md` names another one." becomes: `The tracker is the one that [project-rules](../project-rules/SKILL.md) names under "Facts".`
- [ ] **Step 6: Link the new skill.** In `AGENTS.md`, after the line of handling-tickets: `- [project-rules](.claude/skills/project-rules/SKILL.md): with every other skill: the facts and the rules that only this project has.` In `docs/wiki/how-we-work.md`, a row: `| [Project rules](../../skills/project-rules/SKILL.md) | The facts and the rules that only this repository has |`
- [ ] **Step 7: Write the copies, run the tests and the check.** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy) && dotnet test && sh .githooks/check`. Expected: `Skills copied into .claude/skills and .agents/skills: 13`, PASS, and `all pass` three times.
- [ ] **Step 8: Commit**

```bash
git add skills .claude/skills .agents/skills AGENTS.md docs/wiki tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: the starter has its project-rules, and check asks for the file"
```

### Task 11: The pointer line in every shared skill

**Files:**
- Modify: every `skills/<skill>/SKILL.md` except the one of `project-rules`, and their copies by `copy`
- Test: `tests/Starter.Tests/SkillTextTests.cs`

**Interfaces:**
- Consumes: `skills/project-rules/SKILL.md` (Task 10), `Repository.FindRoot()`.
- Produces: `SkillTextTests.PointerLine`, the line every later shared skill carries (Task 12).

- [ ] **Step 1: Write the failing tests.** `SkillTextTests`:

```csharp
private const string PointerLine =
    "**This project:** [project-rules](../project-rules/SKILL.md) is part of this skill. "
    + "Read its \"Facts\", \"Not here yet\" and \"To the starter\", and its section named like this skill. "
    + "Where it differs from this file, it wins.";

[Fact]
public void Assert_every_shared_skill_of_the_starter_points_to_the_project_rules() =>
    Assert.Empty(FindSkillsWithoutPointer(Path.Combine(Repository.FindRoot(), "skills")));

[Fact]
public void Assert_a_skill_without_the_pointer_line_under_its_first_heading_is_named()
{
    string folder = Directory.CreateTempSubdirectory().FullName;
    Write("cooking", $"---\nname: cooking\n---\n# Cooking\r\n\r\n{PointerLine}\r\n\nBoil.\n");
    Write("serving", $"# Serving\n\nServe.\n\n{PointerLine}\n");
    Write("baking", "# Baking\n");
    Write("project-rules", "# Project rules\n");

    List<string> named = FindSkillsWithoutPointer(folder);
    Directory.Delete(folder, recursive: true);

    Assert.Equal(["baking/SKILL.md", "serving/SKILL.md"], named);
}
```

`Write(string skill, string text)` is a local function that writes `<folder>/<skill>/SKILL.md`. `private static List<string> FindSkillsWithoutPointer(string skillsFolder)` returns, in ordinal order, `<skill>/SKILL.md` for every skill other than `project-rules` whose `SKILL.md` does not have `PointerLine` as the first line that is not empty after its first line that starts with `# `. A line's `\r` at the end does not count.

- [ ] **Step 2: Run to verify the first fails.** Run: `dotnet test`. Expected: the first test names the twelve shared skills; the second passes.
- [ ] **Step 3: Add the line.** In every `skills/<skill>/SKILL.md` but the one of `project-rules`: an empty line, `PointerLine` and an empty line directly under the first heading.
- [ ] **Step 4: Write the copies, run the tests and the check.** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy) && dotnet test && sh .githooks/check`. Expected: PASS; `all pass` three times.
- [ ] **Step 5: Commit**

```bash
git add skills .claude/skills .agents/skills tests/Starter.Tests/SkillTextTests.cs
git commit -m "<KEY>: every shared skill sends its reader to the project-rules"
```

### Task 12: The `changing-skills` skill

**Files:**
- Create: `skills/changing-skills/SKILL.md`, and its two copies by `copy`
- Modify: `AGENTS.md`, `docs/wiki/how-we-work.md`

**Interfaces:**
- Consumes: the pointer line (Task 11), the rule in merging.md (Task 9).
- Produces: nothing a later task uses.

- [ ] **Step 1: Write `skills/changing-skills/SKILL.md`**

```markdown
---
name: changing-skills
description: Use when adding or changing a rule in a skill, or when a rule of this project should hold in every project.
---
# Changing skills

<the pointer line of Task 11>

## Where to edit
- Edit only under `skills/`, then run `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy)`. `.claude/skills` and `.agents/skills` are copies: the check refuses a copy that was changed by hand.
- A shared skill, one that came from the starter, is changed in the starter and nowhere else. In a project, `skills/` holds only `project-rules` and the skills that only this project has.

## A rule that only this project has

| The rule is | Where it goes |
|---|---|
| A name or value, such as the tracker and its key, a repository name or the name of a build artifact | A row under "Facts" in project-rules. The shared text says it in general words |
| A rule only this project needs | The section of project-rules named like the skill it adds to. A whole topic of its own becomes a skill of its own under `skills/` |
| A shared rule that this project switches off or replaces | The same section, starting with "Instead of" and naming the rule. It loosens a rule, so the user merges it |
| A rule every project should have | "To the starter" in project-rules, as the next section says |

## A rule every project should have
1. Write it in full under "To the starter" in this project's project-rules. There it holds for this project at once.
2. Report it to the coordinating session.
3. It reaches the shared skill only through a pull request in the starter. Whoever cannot write there opens it from a fork.
4. Whoever is not the starter's owner only opens that pull request. Only the owner merges it: [merging.md](../coordinating-subagents/merging.md).
5. After the update that brings the rule, delete the entry here.
```

- [ ] **Step 2: Link it, and say what the copy folders are.** In `AGENTS.md`, before the line of coding-guidelines: `- [changing-skills](.claude/skills/changing-skills/SKILL.md): adding or changing a rule in a skill.` The sentence "The rules of this project are skills, one folder each in `.claude/skills`." becomes "The rules of this project are skills, one folder each. Their originals are in `skills`; `.claude/skills` and `.agents/skills` are copies that a tool writes: never edit a copy." In `docs/wiki/how-we-work.md`, a row: `| [Changing skills](../../skills/changing-skills/SKILL.md) | Where a rule goes, and how one gets to the starter |`
- [ ] **Step 3: Write the copies, run the tests and the check.** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy) && dotnet test && sh .githooks/check`. Expected: `Skills copied into .claude/skills and .agents/skills: 14`, PASS (the pointer line, the links, `AGENTS.md` links every skill), `all pass` three times.
- [ ] **Step 4: Commit**

```bash
git add skills .claude/skills .agents/skills AGENTS.md docs/wiki
git commit -m "<KEY>: the changing-skills skill says where a rule goes"
```

### Task 13: "Cost" in the starter's spec template

**Files:**
- Modify: `skills/spec-driven-development/SKILL.md`, and its two copies by `copy`

**Interfaces:**
- Consumes: the layout of Task 8.
- Produces: nothing a later task uses.

- [ ] **Step 1: Add the section to the template** in "1. Create spec", between `## Design` with its line and `## Slices`:

```markdown
## Cost
<time, memory and disk: the limit for each and how it is measured; or "none" and why>
```

- [ ] **Step 2: Say who fills it and what becomes of it.** After the sentence "One slice is one PR is one story; ..." a paragraph of its own: `A new feature's spec states its cost: for time, memory and disk the limit and how it is measured, or "none" and why.` In "8. Finalize spec", step 1 gets the sentence: `The limits under "Cost" stay as acceptance criteria.`
- [ ] **Step 3: Write the copies and verify.** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy) && git diff --stat && sh .githooks/check`. Expected: the three files of spec-driven-development and no other; `all pass` three times.
- [ ] **Step 4: Commit**

```bash
git add skills .claude/skills .agents/skills
git commit -m "<KEY>: a spec states its cost in time, memory and disk"
```

### Task 14: README and wiki

**Files:**
- Modify: `README.md`, `docs/wiki/how-we-work.md`

**Interfaces:**
- Consumes: the layout of Task 8, `project-rules` (Task 10).
- Produces: nothing a later task uses.

- [ ] **Step 1: Add a section to `README.md`** before "## Licence":

```markdown
## Skills

The rules for the coding assistant are skills. Their originals are in [`skills/`](skills). A tool copies them into `.claude/skills` and `.agents/skills`, where the assistants read them, and the check fails when a copy was changed by hand. [`skills/project-rules`](skills/project-rules/SKILL.md) holds what only this repository has; a copy never touches it.

A project that takes its skills from this starter has a `skills.lock.json`: it names the starter commit its copies came from. One command brings a newer version as a small pull request. A project started from a copy of this starter owns all its skills, as the starter does. More in the [wiki](docs/wiki/how-we-work.md).
```

- [ ] **Step 2: Say the same in the wiki.** In `docs/wiki/how-we-work.md`, the sentence "The rules are skills in `.claude/skills`." becomes:

```markdown
The rules are skills. Their originals are in `skills/`; `.claude/skills` and `.agents/skills` hold copies that `tools/skill-copy` writes and checks. `skills/project-rules` holds what only this repository has. A project that takes its skills from this starter has a `skills.lock.json` with the starter commit its copies came from, and updates with one command; a project started from a copy of the starter owns all its skills. `tools/skill-copy` and the code the tools share, `tools/shared`, reach a project by hand, and every tool folder the project has that uses `tools/shared` is copied from the same starter commit. The [skill-copy spec](../../specs/skill-copy/spec.md) says how.
```

The sentence on `tools/shared` is the rule of the spec's "Out of scope", kept here because that section goes when the spec is finalized.

- [ ] **Step 3: Verify.** Run: `dotnet test && sh .githooks/check`. Expected: PASS (the links), `all pass` three times.
- [ ] **Step 4: Commit**

```bash
git add README.md docs/wiki/how-we-work.md
git commit -m "<KEY>: README and wiki say what the skill folders and the lock file are"
```

## Tasks 15 to 27: the lock file and `update`

### Task 15: `check` with a lock file

**Files:**
- Create: `tools/skill-copy/LockFile.cs`
- Modify: `tools/skill-copy/CheckCommand.cs`, `tools/skill-copy/FileText.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyLockTests.cs`, `tests/Starter.Tests/SkillRepository.cs`

**Interfaces:**
- Consumes: `CheckCommand`, `FileText.ReadWithUnixLineEndings`, `SkillRepository` (Tasks 4 to 7).
- Produces:
  - `static string FileText.ComputeHash(string path)`: SHA-256 of `ReadWithUnixLineEndings(path)`, 64 lower-case hex characters.
  - `internal sealed record LockFile(string Source, string Commit, IReadOnlyDictionary<string, string> Files, IReadOnlyList<string> Needs)` in `LockFile.cs`, with `const string Name = "skills.lock.json"`, `static bool Exists(string root)` (true when `skills.lock.json` is a file) and `static LockFile Read(string root)`. A key of `Files` is a path in the starter, such as `skills/cooking/SKILL.md`. `Read` throws `InvalidOperationException` with `skills.lock.json cannot be read: it is not JSON.`, with `skills.lock.json cannot be read: it has no "<name>".` for a missing `source`, `commit` or `files`, and with `skills.lock.json names a path outside skills/: <key>` for a key of `files` that does not start with `skills/`, or that has an empty part, a `.` or `..` part or a `\`. A missing `needs` reads as none.
  - `static string LockFile.FindCopy(string copyFolder, string lockedPath)`: the copy's path from the root, such as `.agents/skills/cooking/SKILL.md`.
  - `private static IEnumerable<string> FindProblemsOfSharedFiles(string root, LockFile lockFile)` in `CheckCommand`. `Check` reads the lock file once, when there is one.
  - In `SkillRepository`: `void WriteCopies(string skillFile, string text)` writes under both copy folders; `void WriteLock(string[] needs, params (string SkillFile, string Text)[] sharedFiles)` writes `skills.lock.json` with `"source": "https://github.com/acme/starter"`, `"commit": "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d"`, under `files` the key `skills/<SkillFile>` with the SHA-256 of the text's bytes after every CRLF became LF, and `needs`.

- [ ] **Step 1: Write the failing tests.** `SkillCopyLockTests`, whose constructor calls `_repository.WriteCopies("cooking/SKILL.md", "boil\nserve\n")` and `_repository.WriteLock(needs: [], ("cooking/SKILL.md", "boil\nserve\n"))`:

```csharp
private const string Advice = "A change belongs in skills/project-rules or in the starter. Get the file back with: git checkout -- ";

[Fact]
public void Assert_check_passes_shared_copies_that_have_the_hash_of_the_lock_file()
{
    ProgramRun run = _repository.RunTool("check");

    Assert.Equal("Skills checked, every copy as it should be: 2\n", run.Output);
    Assert.Equal(0, run.ExitCode);
}

[Fact]
public void Assert_check_names_a_shared_copy_that_was_changed_by_hand()
{
    _repository.Write(".claude/skills/cooking/SKILL.md", "fry\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        $".claude/skills/cooking/SKILL.md is not the starter's file. {Advice}.claude/skills/cooking/SKILL.md\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
}

[Fact]
public void Assert_check_names_a_shared_copy_that_is_missing()
{
    _repository.Delete(".agents/skills/cooking/SKILL.md");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        $".agents/skills/cooking/SKILL.md is missing. {Advice}.agents/skills/cooking/SKILL.md\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
}

[Fact]
public void Assert_check_names_a_file_that_neither_an_original_nor_the_lock_file_knows()
{
    _repository.Write(".claude/skills/cooking/own-notes.md", "salt\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        ".claude/skills/cooking/own-notes.md belongs to no original. Move it to skills/ or delete it.\n",
        run.Output);
}

[Fact]
public void Assert_check_takes_a_shared_copy_with_windows_line_endings_as_the_same()
{
    _repository.Write(".claude/skills/cooking/SKILL.md", "boil\r\nserve\r\n");

    Assert.Equal(0, _repository.RunTool("check").ExitCode);
}

[Fact]
public void Assert_an_own_skill_with_the_name_of_a_shared_one_fails_the_check()
{
    _repository.WriteOriginalAndCopies("cooking/SKILL.md", "our way\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(
        $".agents/skills/cooking/SKILL.md is not the starter's file. {Advice}.agents/skills/cooking/SKILL.md\n"
        + $".claude/skills/cooking/SKILL.md is not the starter's file. {Advice}.claude/skills/cooking/SKILL.md\n",
        run.Output);
}

[Theory]
[InlineData("not json", "skills.lock.json cannot be read: it is not JSON.\n")]
[InlineData("{\"source\":\"https://github.com/acme/starter\",\"files\":{}}", "skills.lock.json cannot be read: it has no \"commit\".\n")]
[InlineData("{\"source\":\"s\",\"commit\":\"c\",\"files\":{\"skills/../../menu.txt\":\"0\"}}", "skills.lock.json names a path outside skills/: skills/../../menu.txt\n")]
[InlineData("{\"source\":\"s\",\"commit\":\"c\",\"files\":{\"tools/menu.txt\":\"0\"}}", "skills.lock.json names a path outside skills/: tools/menu.txt\n")]
public void Assert_a_lock_file_that_cannot_be_trusted_gives_one_line(string lockText, string expected)
{
    _repository.Write("skills.lock.json", lockText);

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(expected, run.Output);
    Assert.Equal(1, run.ExitCode);
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: all fail: as long as `check` does not read the lock file, the copies of `cooking` belong to no original.
- [ ] **Step 3: Write `FileText.ComputeHash` and `LockFile`**
- [ ] **Step 4: Write `FindProblemsOfSharedFiles` and change `Check`.** For each key of `Files` and each copy folder: a missing copy gives `<copy> is missing. <Advice><copy>`, another hash gives `<copy> is not the starter's file. <Advice><copy>`. `FindFilesWithoutOrigin` leaves out the copies of the keys. `SkillCount` counts the skills under `skills/` and the skills of the keys, each name once.
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 6: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: check the shared copies against the lock file"
```

### Task 16: `update --from` writes the shared files and the lock file of a first copy

**Files:**
- Create: `tools/skill-copy/UpdateRequest.cs`, `tools/skill-copy/StarterCheckout.cs`, `tools/skill-copy/UpdateCommand.cs`
- Modify: `tools/skill-copy/LockFile.cs`, `tools/skill-copy/SkillCopy.cs` (the command `update`, the hash line)
- Test: `tests/Starter.Tests/UpdateSetup.cs`, `tests/Starter.Tests/SkillCopyFirstUpdateTests.cs`

**Interfaces:**
- Consumes: `SkillFolder` with `MakeEqual`, `FileText.ComputeHash`, `LockFile`, `Layout`, `SkillRepository` (Tasks 4 to 15); `ProgramRun.ReadOutput(string program, params string[] arguments)` from `tools/shared` (it throws `InvalidOperationException` with `<program> failed: <first error line>`).
- Produces:
  - `internal sealed record UpdateRequest(string Ticket, string? From)` in `UpdateRequest.cs`, with `static UpdateRequest Parse(string[] arguments)`: the arguments after `update` are `<ticket>` and then, if given, `--from <address>`. Task 19 adds the rules for the ticket, Task 20 those for the address.
  - `internal sealed class StarterCheckout : IDisposable` in `StarterCheckout.cs`: `static StarterCheckout Fetch(string address)` runs `git clone --quiet --depth 1 --no-tags -- <address> <a new temporary folder>`; `string Folder { get; }`; `string Commit { get; }`, the 40 characters of `git -C <Folder> rev-parse HEAD`; `IReadOnlyList<string> SharedSkills { get; }`, the skills under `<Folder>/skills` without `project-rules`; `IReadOnlyDictionary<string, string> HashSharedFiles()`, for every file of those skills its key `skills/<skill>/<file>` and its `FileText.ComputeHash`; `Dispose()` deletes the folder, read-only files too.
  - `void LockFile.Write(string root)`: JSON with an indent of two spaces, the keys `source`, `commit`, `files`, `needs` in this order, the keys of `files` in ordinal order, LF line endings and a line break at the end.
  - `static int UpdateCommand.Update(string root, string[] arguments)` in `UpdateCommand.cs`: prints its lines, returns the exit code. Later tasks add steps to it; each step is a private method of its own.
  - For the tests of Tasks 16 to 25, `internal sealed class UpdateSetup : IDisposable` in `UpdateSetup.cs`:
    - `const string StarterAddress = "https://github.com/acme/starter"`, `const string PullRequestAddress = "https://github.com/acme/menu/pull/7"`
    - `UpdateSetup()`: skips on Windows (the mock `gh` is a shell script). In one temporary folder: `starter`, a repository on branch `main` with one commit that holds `skills/project-rules/SKILL.md` with "starter rules\n"; `acme/menu.git`, a bare repository whose branch is `trunk`; a `MockGh` in `bin` that answers `repos/acme/menu/pulls` with `{"html_url":"https://github.com/acme/menu/pull/7"}`. `Project` is a new `SkillRepository` with `AGENTS.md` ("# Menu\n"), the remote `origin` set to `acme/menu.git`, everything committed and pushed with `git push -q -u origin trunk`, and then the branch `skills-update` checked out.
    - `SkillRepository Project { get; }`, `MockGh Gh { get; }`
    - `void WriteToStarter(string file, string text)` and `void DeleteFromStarter(string file)`: each changes the file and commits; the second also removes the folders that this empties
    - `string StarterCommit { get; }`: the id of the starter's newest commit
    - `ProgramRun RunUpdate(params string[] arguments)`: starts `Project.PrepareTool(["update", .. arguments])` with the mock `gh` first on `PATH` and the environment `GIT_CONFIG_COUNT=1`, `GIT_CONFIG_KEY_0=url.file://<folder of starter>.insteadOf`, `GIT_CONFIG_VALUE_0=https://github.com/acme/starter`, so that no test reaches the network
    - `void CommitProject()`: `git add -A` and `git commit -q --allow-empty -m "kitchen work"` in the project
  - `SkillRepository.Exists(string path)` is true for a folder too.

- [ ] **Step 1: Write the failing tests.** `SkillCopyFirstUpdateTests`, whose constructor makes `_setup` and calls `_setup.WriteToStarter("skills/cooking/SKILL.md", "boil\n")` and `_setup.WriteToStarter("skills/cooking/recipes/cr\u00e8me br\u00fbl\u00e9e.md", "burn the sugar\n")`:

```csharp
private const string Dessert = "cooking/recipes/cr\u00e8me br\u00fbl\u00e9e.md";

[Fact]
public void Assert_a_first_update_makes_both_copies_of_a_shared_skill_what_the_starter_has()
{
    _setup.Project.Write(".claude/skills/cooking/SKILL.md", "our old way\n");
    _setup.Project.Write(".claude/skills/cooking/own-notes.md", "salt\n");
    _setup.CommitProject();

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal(0, run.ExitCode);
    Assert.Equal("boil\n", _setup.Project.Read(".claude/skills/cooking/SKILL.md"));
    Assert.Equal("burn the sugar\n", _setup.Project.Read($".agents/skills/{Dessert}"));
    Assert.False(_setup.Project.Exists(".claude/skills/cooking/own-notes.md"));
}

[Fact]
public void Assert_a_first_update_writes_the_lock_file()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    JsonElement lockFile = JsonDocument.Parse(_setup.Project.Read("skills.lock.json")).RootElement;
    Assert.Equal(UpdateSetup.StarterAddress, lockFile.GetProperty("source").GetString());
    Assert.Equal(_setup.StarterCommit, lockFile.GetProperty("commit").GetString());
    Assert.Equal(
        [$"skills/{Dessert}", "skills/cooking/SKILL.md"],
        lockFile.GetProperty("files").EnumerateObject().Select(file => file.Name).Order(StringComparer.Ordinal));
    Assert.Equal(
        Convert.ToHexStringLower(SHA256.HashData("boil\n"u8)),
        lockFile.GetProperty("files").GetProperty("skills/cooking/SKILL.md").GetString());
    Assert.Equal(0, _setup.Project.RunTool("check").ExitCode);
}

[Fact]
public void Assert_a_first_update_without_from_says_that_it_needs_one_and_changes_nothing()
{
    ProgramRun run = _setup.RunUpdate("ABC-12");

    Assert.Equal(
        "There is no skills.lock.json yet: the first update needs --from <https address of the starter>.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain"));
}

[Fact]
public void Assert_from_is_refused_once_a_lock_file_names_the_starter()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    _setup.CommitProject();

    ProgramRun run = _setup.RunUpdate("ABC-13", "--from", UpdateSetup.StarterAddress);

    Assert.Equal(
        "skills.lock.json names the starter, so --from is refused. "
        + "If the starter moved, change \"source\" there by hand.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain"));
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: all four fail with the usage line as output.
- [ ] **Step 3: Write `UpdateRequest.Parse`, `StarterCheckout` and `LockFile.Write`**
- [ ] **Step 4: Write `UpdateCommand.Update`.** With a lock file the address is its `Source`, and `--from` is refused; without one, `--from` is needed. Then: fetch; `SkillFolder.MakeEqual` for every shared skill and both copy folders; write the lock file with the address, `Commit`, `HashSharedFiles()` and no needs; print `Shared skills written from <first 7 characters of the commit>: <number of shared skills>`. The checkout of the starter is disposed in every case.
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 6: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: update --from writes the shared skills and the lock file of a first copy"
```

### Task 17: `update` from a lock file: changed and removed files and skills

**Files:**
- Modify: `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyUpdateTests.cs`

**Interfaces:**
- Consumes: `UpdateCommand`, `LockFile`, `LockFile.FindCopy`, `StarterCheckout`, `UpdateSetup` (Tasks 15 and 16).
- Produces: `private static void DeleteGoneFiles(string root, LockFile before, IReadOnlyDictionary<string, string> filesNow)` in `UpdateCommand`: for each key of `before.Files` that `filesNow` lacks, the copy in both copy folders is deleted, and the folders that this empties. `Update` calls it before it writes a copy, for the reason `MakeEqual` deletes first (Task 4): a skill whose name changed only in case would else lose its new files on a system that ignores case.

- [ ] **Step 1: Write the failing tests.** `SkillCopyUpdateTests`. Its constructor writes to the starter `skills/cooking/SKILL.md` ("boil\n"), `skills/cooking/recipes/soup.md` ("leek\n") and `skills/serving/SKILL.md` ("serve\n"), runs `_setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress)` and calls `_setup.CommitProject()`:

```csharp
[Fact]
public void Assert_an_update_brings_what_changed_and_removes_what_the_starter_no_longer_has()
{
    _setup.WriteToStarter("skills/cooking/SKILL.md", "simmer\n");
    _setup.DeleteFromStarter("skills/cooking/recipes/soup.md");
    _setup.DeleteFromStarter("skills/serving/SKILL.md");
    _setup.WriteToStarter("skills/baking/SKILL.md", "bake\n");

    ProgramRun run = _setup.RunUpdate("ABC-13");

    Assert.Equal(0, run.ExitCode);
    foreach (string copies in new[] { ".claude/skills", ".agents/skills" })
    {
        Assert.Equal("simmer\n", _setup.Project.Read($"{copies}/cooking/SKILL.md"));
        Assert.Equal("bake\n", _setup.Project.Read($"{copies}/baking/SKILL.md"));
        Assert.False(_setup.Project.Exists($"{copies}/cooking/recipes/soup.md"));
        Assert.False(_setup.Project.Exists($"{copies}/serving"));
    }

    JsonElement lockFile = JsonDocument.Parse(_setup.Project.Read("skills.lock.json")).RootElement;
    Assert.Equal(_setup.StarterCommit, lockFile.GetProperty("commit").GetString());
    Assert.Equal(
        ["skills/baking/SKILL.md", "skills/cooking/SKILL.md"],
        lockFile.GetProperty("files").EnumerateObject().Select(file => file.Name).Order(StringComparer.Ordinal));
}

[Fact]
public void Assert_an_update_never_brings_the_project_rules_of_the_starter()
{
    _setup.WriteToStarter("skills/project-rules/SKILL.md", "starter rules, changed\n");
    _setup.WriteToStarter("skills/cooking/SKILL.md", "simmer\n");

    _setup.RunUpdate("ABC-13");

    Assert.Equal(SkillRepository.ProjectRulesText, _setup.Project.Read(".claude/skills/project-rules/SKILL.md"));
    Assert.DoesNotContain("project-rules", _setup.Project.Read("skills.lock.json"));
}

[Fact]
public void Assert_an_update_leaves_the_originals_of_the_project_alone()
{
    _setup.Project.WriteOriginalAndCopies("plating/SKILL.md", "plate\n");
    _setup.CommitProject();
    _setup.WriteToStarter("skills/cooking/SKILL.md", "simmer\n");

    _setup.RunUpdate("ABC-13");

    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain", "--", "skills"));
    Assert.Equal("plate\n", _setup.Project.Read("skills/plating/SKILL.md"));
    Assert.Equal("plate\n", _setup.Project.Read(".agents/skills/plating/SKILL.md"));
}

[Fact]
public void Assert_an_update_follows_a_folder_that_became_a_file()
{
    _setup.DeleteFromStarter("skills/cooking/recipes/soup.md");
    _setup.WriteToStarter("skills/cooking/recipes", "one list\n");

    ProgramRun run = _setup.RunUpdate("ABC-13");

    Assert.Equal(0, run.ExitCode);
    Assert.Equal("one list\n", _setup.Project.Read(".claude/skills/cooking/recipes"));
    Assert.Equal("one list\n", _setup.Project.Read(".agents/skills/cooking/recipes"));
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the first fails, `soup.md` and `serving` are still there; the other three pass already and stay as guards (the last one because `MakeEqual` deletes first).
- [ ] **Step 3: Write `DeleteGoneFiles` and call it before the first copy is written**
- [ ] **Step 4: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyUpdateTests.cs
git commit -m "<KEY>: update removes the files and skills that the starter no longer has"
```

### Task 18: `update` with nothing new

**Files:**
- Modify: `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyUpdateTests.cs`

**Interfaces:**
- Consumes: `LockFile`, `StarterCheckout.HashSharedFiles` (Tasks 15 and 16).
- Produces: `private static bool HasNothingNew(LockFile before, IReadOnlyDictionary<string, string> filesNow)` in `UpdateCommand`: the same keys with the same hashes. Task 25 adds the needs to it.

- [ ] **Step 1: Write the failing test**

```csharp
[Theory]
[InlineData("README.md")]
[InlineData("skills/project-rules/SKILL.md")]
public void Assert_an_update_with_nothing_new_says_so_and_changes_nothing(string fileChangedInTheStarter)
{
    string commitBefore = _setup.StarterCommit;
    string lockBefore = _setup.Project.Read("skills.lock.json");
    _setup.WriteToStarter(fileChangedInTheStarter, "something else\n");

    ProgramRun run = _setup.RunUpdate("ABC-13");

    Assert.Equal($"Nothing to update: the shared skills are as at {commitBefore[..7]}.\n", run.Output);
    Assert.Equal(0, run.ExitCode);
    Assert.Equal(lockBefore, _setup.Project.Read("skills.lock.json"));
    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain"));
}
```

- [ ] **Step 2: Run to verify it fails.** Run: `dotnet test`. Expected: the output is `Shared skills written from ...` and the lock file names the new commit.
- [ ] **Step 3: Write `HasNothingNew`; with a lock file, `Update` asks it after the fetch and before it writes anything**
- [ ] **Step 4: Run to verify it passes.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyUpdateTests.cs
git commit -m "<KEY>: update says when the starter has nothing new"
```

### Task 19: `update` stops before it changes anything

**Files:**
- Create: `tools/skill-copy/Checkout.cs`
- Modify: `tools/skill-copy/UpdateRequest.cs`, `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyUpdateRefusalTests.cs`

**Interfaces:**
- Consumes: `UpdateRequest.Parse`, `CheckCommand.Check`, `LockFile.Exists`, `StarterCheckout.Fetch`, `UpdateSetup` (Tasks 5, 15 and 16); `ProgramRun.ReadOutput`, `GitHub.Remote` from `tools/shared`.
- Produces:
  - `Checkout` in `Checkout.cs`: `static string ReadCurrentBranch(string root)` (`git -C <root> rev-parse --abbrev-ref HEAD`), `static string ReadDefaultBranch(string root)` (the name after `ref: refs/heads/` in the first line of `git -C <root> ls-remote --symref origin HEAD`), `static bool HasWorkLeft(string root)` (`git -C <root> status --porcelain` prints something).
  - `UpdateRequest.Parse` refuses with `InvalidOperationException`. `Ticket` holds the form for a title: a key that matches `^[A-Z][A-Z0-9]*-[0-9]+$` as it is, a number that matches `^#?[0-9]+$` as `#<number>`. Anything else, an argument that starts with `-` too, is no ticket.
  - `private static void RefuseBeforeAnyChange(string root, UpdateRequest request)` in `UpdateCommand`: the first step of `Update`.
  - `StarterCheckout.Fetch` throws `InvalidOperationException` with `The starter <address> cannot be fetched: <first error line of git>`, and leaves no temporary folder behind.

- [ ] **Step 1: Write the failing tests.** `SkillCopyUpdateRefusalTests`, whose constructor makes `_setup` and writes `skills/cooking/SKILL.md` ("boil\n") to the starter. `private string ReadState()` gives the output of `git rev-parse HEAD` followed by that of `git status --porcelain`.

```csharp
public static TheoryData<string[]> CommandLinesWithoutTicket =>
    [[], ["--from", UpdateSetup.StarterAddress], ["soon", "--from", UpdateSetup.StarterAddress]];

[Theory]
[MemberData(nameof(CommandLinesWithoutTicket))]
public void Assert_update_without_a_ticket_is_refused(string[] arguments)
{
    string stateBefore = ReadState();

    ProgramRun run = _setup.RunUpdate(arguments);

    Assert.Equal("update needs a ticket: update <ticket> [--from <https address of the starter>]\n", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Equal(stateBefore, ReadState());
}

[Fact]
public void Assert_update_on_the_default_branch_is_refused()
{
    _setup.Project.RunGit("checkout", "-q", "trunk");
    string stateBefore = ReadState();

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal(
        "The current branch trunk is the default branch of origin. Make a branch for the update.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Equal(stateBefore, ReadState());
}

[Theory]
[InlineData("AGENTS.md")]
[InlineData("notes.txt")]
public void Assert_update_with_work_left_in_the_checkout_is_refused(string file)
{
    _setup.Project.Write(file, "not committed\n");

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal(
        "There are uncommitted changes or untracked files. Commit or remove them, then run update again.\n",
        run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Equal("not committed\n", _setup.Project.Read(file));
    Assert.False(_setup.Project.Exists("skills.lock.json"));
}

[Fact]
public void Assert_update_is_refused_while_check_fails()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    _setup.Project.Write(".claude/skills/cooking/SKILL.md", "fry\n");
    _setup.CommitProject();
    _setup.WriteToStarter("skills/cooking/SKILL.md", "simmer\n");
    string stateBefore = ReadState();

    ProgramRun run = _setup.RunUpdate("ABC-13");

    Assert.StartsWith(".claude/skills/cooking/SKILL.md is not the starter's file. ", run.Output);
    Assert.EndsWith("\ncheck fails. Put this right, then run update again.\n", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Equal(stateBefore, ReadState());
}

[Fact]
public void Assert_update_with_a_starter_that_cannot_be_fetched_is_refused()
{
    string stateBefore = ReadState();

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress + "-gone");

    Assert.StartsWith("The starter https://github.com/acme/starter-gone cannot be fetched: ", run.Output);
    Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
    Assert.Equal(1, run.ExitCode);
    Assert.Equal(stateBefore, ReadState());
}
```

The address ending in `-gone` starts with the mapped one, so git looks for a folder beside the starter that does not exist, and never reaches the network.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: all fail; the update goes through, or the refusal has other words.
- [ ] **Step 3: Write `Checkout` and the ticket rules in `UpdateRequest.Parse`**
- [ ] **Step 4: Write `RefuseBeforeAnyChange`,** in this order: the ticket (in `Parse`); the current branch is the default branch of `origin`; work is left; with a lock file, `CheckCommand.Check` is not clean: its problems are printed, then the line `check fails. Put this right, then run update again.` Then the fetch, with its own message.
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test`. Expected: PASS, the tests of Tasks 16 to 18 too.
- [ ] **Step 6: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyUpdateRefusalTests.cs
git commit -m "<KEY>: update stops before it changes anything"
```

### Task 20: `update` refuses an unsafe address, and with `copy` a symbolic link

**Files:**
- Modify: `tools/skill-copy/UpdateRequest.cs`, `tools/skill-copy/StarterCheckout.cs`, `tools/skill-copy/SkillFolder.cs`, `tools/skill-copy/CopyCommand.cs`, `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyUnsafeTests.cs`, `tests/Starter.Tests/SkillRepository.cs`, `tests/Starter.Tests/UpdateSetup.cs`

**Interfaces:**
- Consumes: `UpdateRequest`, `StarterCheckout.Fetch`, `RefuseBeforeAnyChange`, `CopyCommand.Copy` (Tasks 4, 16 and 19).
- Produces:
  - `static void UpdateRequest.RefuseUnsafeAddress(string address)`: throws `InvalidOperationException` unless the address starts with `https://`, is an absolute address and has no user name or password in it. The message never repeats the address, which may hold a password.
  - `static void SkillFolder.RefuseLinks(string root)`: throws `InvalidOperationException` with `<path> is a symbolic link: nothing was changed.` for the first of `.claude`, `.claude/skills`, `.agents`, `.agents/skills` and of everything below the two copy folders that is a symbolic link. It never walks into a linked folder.
  - `StarterCheckout.Fetch` throws `InvalidOperationException` with `The starter's <path> is a symbolic link: nothing was changed.` for the first entry of `git -C <Folder> ls-files -s -z -- skills` whose mode is `120000`.
  - In the tests: `void SkillRepository.ReplaceWithLink(string path, string target)` deletes what is at `path` and makes a symbolic link to `target` there; `void UpdateSetup.LinkInStarter(string link, string target)` does the same in the starter and commits; `string UpdateSetup.Elsewhere { get; }`, an empty folder outside the project.

- [ ] **Step 1: Write the failing tests.** `SkillCopyUnsafeTests` (it skips on Windows through `UpdateSetup`), with `skills/cooking/SKILL.md` ("boil\n") in the starter:

```csharp
private const string Unsafe =
    "The starter's address must start with https:// and hold no user name or password: nothing was changed.\n";

[Theory]
[InlineData("http://github.com/acme/starter")]
[InlineData("git@github.com:acme/starter.git")]
[InlineData("ssh://git@github.com/acme/starter")]
[InlineData("file:///tmp/starter")]
[InlineData("https://cook@github.com/acme/starter")]
[InlineData("https://cook:secret@github.com/acme/starter")]
public void Assert_an_unsafe_address_of_the_starter_is_refused(string address)
{
    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", address);

    Assert.Equal(Unsafe, run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.False(_setup.Project.Exists("skills.lock.json"));
    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain"));
}

[Fact]
public void Assert_an_unsafe_address_in_the_lock_file_is_refused()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    string lockText = _setup.Project.Read("skills.lock.json");
    _setup.Project.Write("skills.lock.json", lockText.Replace("https://", "http://", StringComparison.Ordinal));
    _setup.CommitProject();

    ProgramRun run = _setup.RunUpdate("ABC-13");

    Assert.Equal(Unsafe, run.Output);
    Assert.Equal(1, run.ExitCode);
}

[Fact]
public void Assert_a_symbolic_link_among_the_shared_files_of_the_starter_is_refused()
{
    _setup.LinkInStarter("skills/cooking/menu.md", "SKILL.md");

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal("The starter's skills/cooking/menu.md is a symbolic link: nothing was changed.\n", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.False(_setup.Project.Exists("skills.lock.json"));
    Assert.False(_setup.Project.Exists(".claude/skills/cooking"));
}

[Theory]
[InlineData(".agents", "copy")]
[InlineData(".agents/skills", "copy")]
[InlineData(".claude/skills/project-rules", "copy")]
[InlineData(".agents", "update")]
[InlineData(".claude/skills", "update")]
[InlineData(".claude/skills/project-rules", "update")]
public void Assert_a_symbolic_link_in_the_way_of_the_copies_is_refused(string link, string command)
{
    _setup.Project.ReplaceWithLink(link, _setup.Elsewhere);
    _setup.CommitProject();

    ProgramRun run = command == "copy"
        ? _setup.Project.RunTool("copy")
        : _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal($"{link} is a symbolic link: nothing was changed.\n", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Empty(Directory.EnumerateFileSystemEntries(_setup.Elsewhere));
    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain"));
}

[Fact]
public void Assert_a_linked_file_in_a_copy_folder_is_refused()
{
    _setup.Project.ReplaceWithLink(".claude/skills/project-rules/SKILL.md", Path.Combine(_setup.Elsewhere, "rules.md"));
    _setup.CommitProject();

    ProgramRun run = _setup.Project.RunTool("copy");

    Assert.Equal(".claude/skills/project-rules/SKILL.md is a symbolic link: nothing was changed.\n", run.Output);
    Assert.False(File.Exists(Path.Combine(_setup.Elsewhere, "rules.md")));
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: all fail; `copy` writes through the link into the folder elsewhere.
- [ ] **Step 3: Write `RefuseUnsafeAddress`;** `RefuseBeforeAnyChange` calls it for `--from` and for the `Source` of the lock file, before the fetch.
- [ ] **Step 4: Write `SkillFolder.RefuseLinks`;** `CopyCommand.Copy` and `RefuseBeforeAnyChange` call it first.
- [ ] **Step 5: Refuse a link in the starter** in `StarterCheckout.Fetch`, after the clone.
- [ ] **Step 6: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 7: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: update refuses an unsafe address, and with copy a symbolic link"
```

### Task 21: `update` adds and removes lines in `AGENTS.md`

**Files:**
- Create: `tools/skill-copy/AgentInstructions.cs`
- Modify: `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyAgentInstructionsTests.cs`

**Interfaces:**
- Consumes: `StarterCheckout.Folder`, `StarterCheckout.SharedSkills`, `LockFile.Files`, `UpdateSetup` (Tasks 15 and 16).
- Produces: `AgentInstructions` in `AgentInstructions.cs`, with `const string FileName = "AGENTS.md"` and `static void Update(string root, string starterFolder, IReadOnlyList<string> sharedSkills, IReadOnlyList<string> goneSkills)`. A line links a skill when it holds `](.claude/skills/<skill>/SKILL.md)`.
  - For each shared skill, in the starter's order, that no line of the project's file links: the line of the starter's file that links it is added after the last line of the project's file that links any skill, a line added before it included; without such a line, at the end.
  - Every line that links a gone skill is removed.
  - No other line changes: the file keeps its line endings (`\r\n` if its first line break is one), and an added line gets the same. A file without a line break at its end gets one before a line is added there.
  - Without the file in the project, or without the line in the starter, nothing is written.

- [ ] **Step 1: Write the failing tests.** `SkillCopyAgentInstructionsTests`. The constructor writes to the starter `skills/cooking/SKILL.md`, `skills/serving/SKILL.md` and `AGENTS.md` with `"# Starter\n\n" + Cooking + "\n" + Serving + "\n"`:

```csharp
private const string Cooking = "- [cooking](.claude/skills/cooking/SKILL.md): when the pot is on.";
private const string Serving = "- [serving](.claude/skills/serving/SKILL.md): when guests wait.";
private const string Rules = "- [project-rules](.claude/skills/project-rules/SKILL.md): ours.";

[Theory]
[InlineData("# Menu\n\n" + Rules + "\n\nMore text.\n", "# Menu\n\n" + Rules + "\n" + Cooking + "\n" + Serving + "\n\nMore text.\n")]
[InlineData("# Menu", "# Menu\n" + Cooking + "\n" + Serving + "\n")]
[InlineData("# Menu\r\n\r\n" + Rules + "\r\n", "# Menu\r\n\r\n" + Rules + "\r\n" + Cooking + "\r\n" + Serving + "\r\n")]
[InlineData("- [cooking](.claude/skills/cooking/SKILL.md): our words.\n", "- [cooking](.claude/skills/cooking/SKILL.md): our words.\n" + Serving + "\n")]
public void Assert_update_adds_the_line_of_a_shared_skill_that_is_not_linked(string before, string after)
{
    _setup.Project.Write("AGENTS.md", before);
    _setup.CommitProject();

    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal(after, _setup.Project.Read("AGENTS.md"));
}

[Fact]
public void Assert_update_removes_the_line_of_a_shared_skill_that_is_gone()
{
    _setup.Project.Write("AGENTS.md", "# Menu\n\n" + Rules + "\n");
    _setup.CommitProject();
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    _setup.CommitProject();
    _setup.DeleteFromStarter("skills/serving/SKILL.md");

    _setup.RunUpdate("ABC-13");

    Assert.Equal("# Menu\n\n" + Rules + "\n" + Cooking + "\n", _setup.Project.Read("AGENTS.md"));
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: `AGENTS.md` is unchanged in every case.
- [ ] **Step 3: Write `AgentInstructions.Update`;** `UpdateCommand` calls it after the files are written. The gone skills are the skills of the old lock file's keys that are not in `SharedSkills`.
- [ ] **Step 4: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyAgentInstructionsTests.cs
git commit -m "<KEY>: update adds and removes the skill lines in AGENTS.md"
```

### Task 22: `update` commits, pushes and opens the pull request

**Files:**
- Create: `tools/skill-copy/PullRequest.cs`
- Modify: `tools/skill-copy/Checkout.cs`, `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyPullRequestTests.cs`, `tests/Starter.Tests/MockGh.cs`, `tests/Starter.Tests/SkillRepository.cs`

**Interfaces:**
- Consumes: `Checkout`, `UpdateRequest.Ticket`, `CheckCommand.Check`, `UpdateSetup` (Tasks 5, 16 and 19); `GitHub.FindRepository()`, `GitHub.BuildApiPath(repository:, resource:)`, `GitHub.ShortCommitLength`, `ProgramRun.Start` from `tools/shared`.
- Produces:
  - `static void Checkout.Commit(string root, string title)`: stages what `update` wrote and deleted (`git -C <root> add -A`, the checkout was clean before) and commits with the title as the whole message. `static void Checkout.Push(string root)`: `git -C <root> push -u origin HEAD`.
  - `internal sealed record PullRequest(string Title, string Description)` in `PullRequest.cs`, with `static string BuildTitle(string ticket, string starterCommit)`, which gives `<ticket> Update the shared skills to <first 7 characters>`, and `string Open(string root, string branch, string baseBranch)`: writes a temporary file with the JSON `{ "title", "head", "base", "body" }`, runs `gh api repos/<owner>/<name>/pulls --method POST --input <file>`, deletes the file and returns `html_url` of the answer.
  - Until Task 23 the description is the title.
  - In the tests: the mock `gh` copies the file after `--input` to `sent-input` in its folder, and `string MockGh.ReadSentInput()` reads it. `void SkillRepository.WriteScript(string file, string text)` writes the file and lets the user run it.

- [ ] **Step 1: Write the failing tests.** `SkillCopyPullRequestTests`, with `skills/cooking/SKILL.md` ("boil\n") in the starter:

```csharp
[Fact]
public void Assert_update_commits_once_pushes_the_branch_and_opens_the_pull_request()
{
    string title = $"ABC-12 Update the shared skills to {_setup.StarterCommit[..7]}";

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.EndsWith($"Pull request opened: {UpdateSetup.PullRequestAddress}\n", run.Output);
    Assert.Equal(0, run.ExitCode);
    Assert.Equal(title, _setup.Project.RunGit("log", "-1", "--format=%B").Trim());
    Assert.Equal("1\n", _setup.Project.RunGit("rev-list", "--count", "origin/trunk..HEAD"));
    Assert.Equal("", _setup.Project.RunGit("status", "--porcelain"));
    Assert.Equal("origin/skills-update\n", _setup.Project.RunGit("rev-parse", "--abbrev-ref", "@{u}"));
    Assert.Equal(
        _setup.Project.RunGit("rev-parse", "HEAD"),
        _setup.Project.RunGit("rev-parse", "origin/skills-update"));
    JsonElement sent = JsonDocument.Parse(_setup.Gh.ReadSentInput()).RootElement;
    Assert.Equal(title, sent.GetProperty("title").GetString());
    Assert.Equal("skills-update", sent.GetProperty("head").GetString());
    Assert.Equal("trunk", sent.GetProperty("base").GetString());
}

[Theory]
[InlineData("12", "#12")]
[InlineData("#12", "#12")]
[InlineData("ABC-12", "ABC-12")]
public void Assert_the_title_starts_with_the_ticket_as_the_tracker_shows_it(string ticket, string shown)
{
    _setup.RunUpdate(ticket, "--from", UpdateSetup.StarterAddress);

    Assert.StartsWith($"{shown} Update the shared skills to ", _setup.Project.RunGit("log", "-1", "--format=%s"));
}

[Fact]
public void Assert_the_push_lets_the_pre_push_hook_run()
{
    _setup.Project.WriteScript(".git/hooks/pre-push", "#!/bin/sh\ntouch \"$(git rev-parse --git-dir)/hook-ran\"\n");

    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.True(_setup.Project.Exists(".git/hook-ran"));
}
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: all fail; nothing is committed.
- [ ] **Step 3: Let the mock `gh` keep what it was sent,** and write `ReadSentInput` and `WriteScript`
- [ ] **Step 4: Write `Checkout.Commit`, `Checkout.Push` and `PullRequest`**
- [ ] **Step 5: Add the last step to `Update`:** run `CheckCommand.Check` on the new files, commit, push, open the pull request to `Checkout.ReadDefaultBranch` from `Checkout.ReadCurrentBranch`, print `Pull request opened: <html_url>`. A step that fails prints its output and returns 1; Task 24 gives that its final form.
- [ ] **Step 6: Run to verify they pass.** Run: `dotnet test`. Expected: PASS, the tests of Tasks 16 to 21 too.
- [ ] **Step 7: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: update commits, pushes and opens the pull request"
```

### Task 23: The pull request's description

**Files:**
- Create: `tools/skill-copy/ProjectRules.cs`
- Modify: `tools/skill-copy/PullRequest.cs`, `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyPullRequestTests.cs`

**Interfaces:**
- Consumes: `PullRequest`, `CheckResult.Describe`, `LockFile`, `StarterCheckout` (Tasks 5, 15, 16 and 22).
- Produces:
  - `static IReadOnlyList<string> ProjectRules.ReadEntries(string root, string heading)` in `ProjectRules.cs`: the lines of `skills/project-rules/SKILL.md` that start with `- ` between the line `## <heading>` and the next line that starts with `## `, without the `- `. No file or no such heading gives no entry.
  - `internal sealed record UpdateSummary(string Source, string CommitBefore, string Commit, IReadOnlyList<string> NewSkills, IReadOnlyList<string> GoneSkills, string CheckLine, IReadOnlyList<string> ToTheStarter)` in `PullRequest.cs`; `CommitBefore` is empty for a first copy.
  - `static string PullRequest.Describe(UpdateSummary summary)`.

The description, with `<source>` being the address without `/` or `.git` at its end, and `none` where a list of names is empty:

```markdown
The shared skills come from the starter at <first 7 of Commit>. Before, they were at <first 7 of CommitBefore>: <source>/compare/<CommitBefore>...<Commit>

- New skills: <names with ", " between them>
- Gone skills: <names with ", " between them>
- To the starter, still open in project-rules: <number of entries, or none>
  - <entry>

## Included / Not included (where it comes)
- Included: the starter's shared skill files in `.claude/skills` and `.agents/skills`, their lines in `AGENTS.md`, and `skills.lock.json`
- Not included: nothing

## How to test
Nothing to test by hand: only skill text changes. To approve, look at the diff of `.claude/skills`; `.agents/skills` holds the same files.

## Proof
- `check`, run by `update` on this branch: <CheckLine>
- Not tested: nothing else was run

Review: not yet.
Merge: user, because no review has run yet.
```

For a first copy the first line is: `The shared skills come from the starter at <first 7 of Commit> for the first time: <source>/commit/<Commit>`

- [ ] **Step 1: Write the failing tests.** In `SkillCopyPullRequestTests`, with `private string ReadSentDescription()` giving `body` of `_setup.Gh.ReadSentInput()`:

```csharp
[Fact]
public void Assert_the_description_of_a_first_copy_names_the_commit_and_every_shared_skill_as_new()
{
    _setup.WriteToStarter("skills/serving/SKILL.md", "serve\n");
    string commit = _setup.StarterCommit;

    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    string description = ReadSentDescription();
    Assert.StartsWith(
        $"The shared skills come from the starter at {commit[..7]} for the first time: "
        + $"https://github.com/acme/starter/commit/{commit}\n",
        description);
    Assert.Contains("\n- New skills: cooking, serving\n- Gone skills: none\n", description);
    Assert.Contains("\n- To the starter, still open in project-rules: none\n", description);
    Assert.Contains(
        "\n- `check`, run by `update` on this branch: Skills checked, every copy as it should be: 3\n",
        description);
    Assert.Contains("\n## How to test\nNothing to test by hand: ", description);
    Assert.EndsWith("\nReview: not yet.\nMerge: user, because no review has run yet.\n", description);
}

[Fact]
public void Assert_the_description_of_an_update_compares_the_two_commits_and_names_what_is_new_and_gone()
{
    _setup.WriteToStarter("skills/serving/SKILL.md", "serve\n");
    string commitBefore = _setup.StarterCommit;
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    _setup.Project.WriteOriginalAndCopies(
        "project-rules/SKILL.md",
        "# Project rules\n\n## To the starter\n- Taste before you serve.\n- Label what goes in the freezer.\n");
    _setup.CommitProject();
    _setup.DeleteFromStarter("skills/serving/SKILL.md");
    _setup.WriteToStarter("skills/baking/SKILL.md", "bake\n");
    string commit = _setup.StarterCommit;

    _setup.RunUpdate("ABC-13");

    string description = ReadSentDescription();
    Assert.StartsWith(
        $"The shared skills come from the starter at {commit[..7]}. Before, they were at {commitBefore[..7]}: "
        + $"https://github.com/acme/starter/compare/{commitBefore}...{commit}\n",
        description);
    Assert.Contains("\n- New skills: baking\n- Gone skills: serving\n", description);
    Assert.Contains(
        "\n- To the starter, still open in project-rules: 2\n"
        + "  - Taste before you serve.\n  - Label what goes in the freezer.\n",
        description);
}
```

The second test also covers a project-rules file that has "To the starter" and no "Not here yet". The first covers one with neither heading.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the description is the title.
- [ ] **Step 3: Write `ProjectRules.ReadEntries`, `UpdateSummary` and `PullRequest.Describe`**
- [ ] **Step 4: Fill the summary in `Update`.** The new skills are in `SharedSkills` and not among the skills of the old lock file's keys; the gone ones the other way round; without a lock file every shared skill is new. `CheckLine` is `Describe()` of the check that the last step ran.
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 6: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyPullRequestTests.cs
git commit -m "<KEY>: the pull request of an update says where the skills come from"
```

### Task 24: `update` fails after it wrote files

**Files:**
- Create: `tools/skill-copy/StepFailure.cs`
- Modify: `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/Checkout.cs`, `tools/skill-copy/PullRequest.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyUpdateFailureTests.cs`, `tests/Starter.Tests/MockGh.cs`

**Interfaces:**
- Consumes: the steps of `Update` from its first write on (`DeleteGoneFiles`, `SkillFolder.MakeEqual`, `AgentInstructions.Update`, `LockFile.Write`, the check), `Checkout.Commit`, `Checkout.Push`, `PullRequest.Open`, `UpdateSummary` (Tasks 16, 17, 21, 22 and 23); `ProgramRun.Start` from `tools/shared`.
- Produces:
  - `internal sealed class StepFailure(string step, string output) : Exception` in `StepFailure.cs`, with the properties `Step` and `Output`. The steps are named `write`, `check`, `commit`, `push` and `pull request`, and together they are everything `Update` does from its first write on. `write` is deleting the gone files and writing the copies, `AGENTS.md` and the lock file; `commit` is `git add` and `git commit`. `Checkout.Commit`, `Checkout.Push` and `PullRequest.Open` throw it with all the program printed on both streams; the check throws it with its problems.
  - `private static void RunStep(string step, Action action)` in `UpdateCommand`: runs the action and turns an `IOException`, `UnauthorizedAccessException`, `InvalidOperationException` or `Win32Exception` from it into a `StepFailure` of that step with the exception's message. Every step from the first write on runs through it, so no failure after the first write leaves `Update` without its step's name.
  - `Update` catches `StepFailure`, writes the title, an empty line and the description to `<temporary folder of the system>/skill-update-<first 7 of the starter commit>.md`, prints the three parts below and returns 1. It undoes nothing. The summary is built before the first write; its `CheckLine` is `not run` until the check ran.
  - In the tests: `void MockGh.RemoveAnswer(string apiPath)`.

```
<Step> failed:
<Output>
Nothing was undone. Title and description are in <file>. Finish on this branch by hand.
```

- [ ] **Step 1: Write the failing tests.** `SkillCopyUpdateFailureTests`, with `skills/cooking/SKILL.md` ("boil\n") in the starter, and `private static string FindNamedFile(ProgramRun run)` giving group 1 of `Title and description are in (.+)\. Finish on this branch by hand\.\n$`:

```csharp
[Fact]
public void Assert_a_check_that_fails_on_the_new_files_stops_update_and_undoes_nothing()
{
    _setup.Project.WriteOriginalAndCopies("cooking/SKILL.md", "our way\n");
    _setup.CommitProject();
    string commitBefore = _setup.Project.RunGit("rev-parse", "HEAD");

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.StartsWith(
        "check failed:\n.agents/skills/cooking/SKILL.md differs from skills/cooking/SKILL.md. ",
        run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.StartsWith(
        $"ABC-12 Update the shared skills to {_setup.StarterCommit[..7]}\n\nThe shared skills come from",
        File.ReadAllText(FindNamedFile(run)));
    Assert.False(FindNamedFile(run).StartsWith(_setup.Project.Root, StringComparison.Ordinal));
    Assert.Equal("boil\n", _setup.Project.Read(".claude/skills/cooking/SKILL.md"));
    Assert.True(_setup.Project.Exists("skills.lock.json"));
    Assert.Equal(commitBefore, _setup.Project.RunGit("rev-parse", "HEAD"));
}

[Fact]
public void Assert_a_refused_push_stops_update_and_keeps_the_commit()
{
    _setup.Project.WriteScript(".git/hooks/pre-push", "#!/bin/sh\necho 'no pushing today' >&2\nexit 1\n");

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.StartsWith("push failed:\n", run.Output);
    Assert.Contains("no pushing today", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.True(File.Exists(FindNamedFile(run)));
    Assert.StartsWith("ABC-12 Update the shared skills to ", _setup.Project.RunGit("log", "-1", "--format=%s"));
}

[Fact]
public void Assert_a_pull_request_that_cannot_be_opened_stops_update_and_keeps_the_push()
{
    _setup.Gh.RemoveAnswer("repos/acme/menu/pulls");

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.StartsWith("pull request failed:\n", run.Output);
    Assert.Contains("Not Found", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.True(File.Exists(FindNamedFile(run)));
    Assert.Equal(
        _setup.Project.RunGit("rev-parse", "HEAD"),
        _setup.Project.RunGit("rev-parse", "origin/skills-update"));
}

[Fact]
public void Assert_a_file_that_cannot_be_written_stops_update_and_names_the_step()
{
    _setup.Project.Write("skills.lock.json/keep.md", "a folder where the lock file goes\n");
    _setup.CommitProject();

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.StartsWith("write failed:\n", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.Contains("- `check`, run by `update` on this branch: not run\n", File.ReadAllText(FindNamedFile(run)));
    Assert.Equal("boil\n", _setup.Project.Read(".claude/skills/cooking/SKILL.md"));
}

[Fact]
public void Assert_a_commit_that_is_refused_stops_update_and_names_the_step()
{
    _setup.Project.WriteScript(".git/hooks/pre-commit", "#!/bin/sh\necho 'no commits today' >&2\nexit 1\n");

    ProgramRun run = _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.StartsWith("commit failed:\n", run.Output);
    Assert.Contains("no commits today", run.Output);
    Assert.Equal(1, run.ExitCode);
    Assert.True(File.Exists(FindNamedFile(run)));
    Assert.True(_setup.Project.Exists("skills.lock.json"));
}
```

In the fourth test `skills.lock.json` is a folder, so the project has no lock file (`LockFile.Exists` asks for a file), the copies are written, and writing the lock file fails for every user, root too. Each test deletes the named file at its end.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: no line names a file.
- [ ] **Step 3: Write `StepFailure`, `RemoveAnswer` and `RunStep`;** the check, `Checkout.Commit`, `Checkout.Push` and `PullRequest.Open` throw `StepFailure`, and every step of `Update` from `DeleteGoneFiles` on runs through `RunStep`
- [ ] **Step 4: Build the summary before the first write, catch `StepFailure` in `Update`, write the file and print the three parts**
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 6: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests
git commit -m "<KEY>: a failed update says which step failed and where the description is"
```

### Task 25: `update` records the needs

**Files:**
- Create: `tools/skill-copy/Needs.cs`
- Modify: `tools/skill-copy/UpdateCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyNeedsTests.cs`

**Interfaces:**
- Consumes: `StarterCheckout`, `SkillFolder.ListFiles`, `LockFile.Needs`, `HasNothingNew`, `UpdateSetup` (Tasks 4, 15, 16 and 18).
- Produces: `static IReadOnlyList<string> Needs.FindInStarter(StarterCheckout starter)` in `Needs.cs`, in ordinal order. A candidate is `tools/<name>` for every folder directly under the starter's `tools` that holds a `global.json`, and the path of every file below `.claude/agents`, `.claude/hooks` and `.githooks`. A candidate is a need when the text of a file of a shared skill holds its path and no letter, digit, `-` or `_` comes right after it. `const string Needs.SharedCode = "tools/shared"` is a need too, and only then, when a tool folder that is a need has a `.cs` file directly in it with a line that is exactly `#:property UsesSharedTools=true`; a skill that names `tools/shared` does not make it one. `HasNothingNew` takes the needs as a third argument and compares them too.

- [ ] **Step 1: Write the failing tests.** `SkillCopyNeedsTests`. The constructor writes to the starter: `tools/pr-status/global.json`, `tools/wait-job/global.json`, `tools/shared/GitHub.cs`, `tools/local-bridge/server.py`, `.claude/agents/reviewer.md`, `.claude/agents/check-runner.md`, `.githooks/check`, each with the text "x\n"; `tools/pr-status/PrStatus.cs` and `tools/wait-job/WaitJob.cs`, each with `UsesShared`; `skills/project-rules/SKILL.md` with "Start .claude/agents/check-runner.md\n"; and `skills/cooking/SKILL.md` with `Recipe`. To the project it writes `tools/pr-status/global.json`, `tools/serve-hot/global.json`, `tools/shared/GitHub.cs`, `.claude/agents/reviewer.md` and `.githooks/check` and commits, so that `check` passes once Task 26 asks for the needs.

```csharp
private const string Recipe =
    "Run tools/pr-status/PrStatus.cs, then ask `.claude/agents/reviewer.md`. "
    + "Not tools/wait-job-old, not tools/local-bridge, later tools/serve-hot. Last: sh .githooks/check.\n";

private const string UsesShared = "#:property PublishAot=false\n#:property UsesSharedTools=true\n";

[Fact]
public void Assert_update_records_the_needs_that_a_shared_skill_names_and_the_shared_code_they_use()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal([".claude/agents/reviewer.md", ".githooks/check", "tools/pr-status", "tools/shared"], ReadNeeds());
}

[Fact]
public void Assert_the_shared_code_is_no_need_when_only_a_tool_that_is_no_need_uses_it()
{
    _setup.WriteToStarter("tools/pr-status/PrStatus.cs", "#:property PublishAot=false\n");

    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);

    Assert.Equal([".claude/agents/reviewer.md", ".githooks/check", "tools/pr-status"], ReadNeeds());
}

[Fact]
public void Assert_a_need_that_is_new_in_the_starter_alone_makes_an_update()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    _setup.CommitProject();
    _setup.WriteToStarter("tools/serve-hot/global.json", "x\n");

    ProgramRun run = _setup.RunUpdate("ABC-13");

    Assert.Equal(0, run.ExitCode);
    Assert.Equal(
        [".claude/agents/reviewer.md", ".githooks/check", "tools/pr-status", "tools/serve-hot", "tools/shared"],
        ReadNeeds());
    Assert.Contains(_setup.StarterCommit, _setup.Project.Read("skills.lock.json"));
}

[Fact]
public void Assert_a_need_that_is_gone_in_the_starter_alone_makes_an_update()
{
    _setup.RunUpdate("ABC-12", "--from", UpdateSetup.StarterAddress);
    _setup.CommitProject();
    _setup.DeleteFromStarter(".claude/agents/reviewer.md");

    _setup.RunUpdate("ABC-13");

    Assert.Equal([".githooks/check", "tools/pr-status", "tools/shared"], ReadNeeds());
}
```

In the second test wait-job still holds the line, but no skill names `tools/wait-job` (only `tools/wait-job-old`), so it is no need and its use does not count. `ReadNeeds()` gives the strings under `needs` of the project's `skills.lock.json`.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: `needs` is empty in the first two; in the last two the second run prints `Nothing to update`.
- [ ] **Step 3: Write `Needs.FindInStarter`,** with the shared code as the last rule; `Update` writes its result into the lock file and gives it to `HasNothingNew`
- [ ] **Step 4: Run to verify they pass.** Run: `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyNeedsTests.cs
git commit -m "<KEY>: update records what the shared skills need"
```

### Task 26: `check` asks for every need

**Files:**
- Modify: `tools/skill-copy/Needs.cs`, `tools/skill-copy/CheckCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line)
- Test: `tests/Starter.Tests/SkillCopyNeedsCheckTests.cs`

**Interfaces:**
- Consumes: `LockFile.Needs`, `ProjectRules.ReadEntries`, `SkillRepository.WriteLock` (Tasks 15 and 23).
- Produces:
  - `static bool Needs.IsThere(string root, string need)`: `Needs.SharedCode` is there when it is a folder, which has no `global.json`; any other need that starts with `tools/` when `<need>/global.json` is a file; any other when it is a file.
  - `static bool Needs.IsNamedBy(string entry, string need)`: the entry starts with the need between two backticks.
  - `private static IEnumerable<string> FindMissingNeeds(string root, LockFile lockFile)` in `CheckCommand`.

- [ ] **Step 1: Write the failing tests.** `SkillCopyNeedsCheckTests`, whose constructor calls `_repository.WriteLock(needs: ["tools/pr-status", ".claude/agents/reviewer.md"])`. `WriteRules(string notHereYet)` writes the original and both copies of `project-rules/SKILL.md` with `"# Project rules\n\n## Not here yet\n" + notHereYet + "\n## To the starter\n"`.

```csharp
private const string Missing =
    " is not here. Add it, or an entry for it under \"Not here yet\" in skills/project-rules/SKILL.md.\n";

[Fact]
public void Assert_check_names_every_need_that_is_neither_here_nor_listed()
{
    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(".claude/agents/reviewer.md" + Missing + "tools/pr-status" + Missing, run.Output);
    Assert.Equal(1, run.ExitCode);
}

[Fact]
public void Assert_a_helper_in_an_older_form_is_not_here()
{
    _repository.Write(".claude/agents/reviewer.md", "review\n");
    _repository.Write("tools/pr-status/PrStatus.cs", "old\n");

    Assert.Equal("tools/pr-status" + Missing, _repository.RunTool("check").Output);
}

[Fact]
public void Assert_a_need_that_is_here_or_listed_passes()
{
    _repository.Write("tools/pr-status/global.json", "{}\n");
    WriteRules("- `.claude/agents/reviewer.md` (ABC-12): start a general-purpose agent.\n");

    Assert.Equal(0, _repository.RunTool("check").ExitCode);
}

[Fact]
public void Assert_the_shared_code_is_here_when_its_folder_is()
{
    _repository.WriteLock(needs: ["tools/shared"]);

    Assert.Equal("tools/shared" + Missing, _repository.RunTool("check").Output);

    _repository.Write("tools/shared/GitHub.cs", "x\n");

    Assert.Equal(0, _repository.RunTool("check").ExitCode);
}
```

The first test runs with the `ProjectRulesText` of the repository, which has no heading: the entries read as none.

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the first, the second and the last fail with the line of a clean check; the third passes already.
- [ ] **Step 3: Write `Needs.IsThere`, `Needs.IsNamedBy` and `FindMissingNeeds`, and join it in `Check`**
- [ ] **Step 4: Run to verify they pass.** Run: `dotnet test`. Expected: PASS, the tests of Task 25 too.
- [ ] **Step 5: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyNeedsCheckTests.cs
git commit -m "<KEY>: check asks for everything the shared skills need"
```

### Task 27: `check` asks every "Not here yet" entry for its ticket and for a missing thing

**Files:**
- Modify: `tools/skill-copy/ProjectRules.cs`, `tools/skill-copy/CheckCommand.cs`, `tools/skill-copy/SkillCopy.cs` (the hash line), `docs/wiki/specs.md`
- Test: `tests/Starter.Tests/SkillCopyNeedsCheckTests.cs`

**Interfaces:**
- Consumes: `ProjectRules.ReadEntries`, `Needs.IsThere`, `Needs.IsNamedBy`, `LockFile.Needs` (Tasks 15, 23 and 26).
- Produces:
  - `static bool ProjectRules.HasTicket(string entry)`: the part of the entry before its first `:` ends with `(<ticket>)`, where the ticket matches `[A-Z][A-Z0-9]*-[0-9]+` or `#[0-9]+`. An entry without `:` has none.
  - `private static IEnumerable<string> FindProblemsOfEntries(string root, IReadOnlyList<string> needs)` in `CheckCommand`; it runs without a lock file too, with no needs.

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory]
[InlineData("- `tools/pr-status` (ABC-12): ask the coordinating session.", "\"Not here yet\" names tools/pr-status, which is here. Remove the entry.\n")]
[InlineData("- the analyzers (#14): review checks every rule marked (build).", "")]
[InlineData("- `tools/other` (ABC-12): not a need of the starter.", "")]
[InlineData("- the analyzers: review checks them (ABC-12).", NoTicket + "the analyzers: review checks them (ABC-12).\n")]
[InlineData("- the analyzers (soon): review checks them.", NoTicket + "the analyzers (soon): review checks them.\n")]
[InlineData("- the analyzers, later", NoTicket + "the analyzers, later\n")]
public void Assert_check_asks_every_entry_for_its_ticket_and_for_a_thing_that_is_missing(string entry, string expected)
{
    _repository.Write("tools/pr-status/global.json", "{}\n");
    _repository.Write("tools/other/global.json", "{}\n");
    _repository.Write(".claude/agents/reviewer.md", "review\n");
    WriteRules(entry + "\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal(expected.Length == 0 ? "Skills checked, every copy as it should be: 1\n" : expected, run.Output);
}

[Fact]
public void Assert_check_names_an_entry_for_the_shared_code_that_is_here()
{
    _repository.WriteLock(needs: ["tools/shared"]);
    _repository.Write("tools/shared/GitHub.cs", "x\n");
    WriteRules("- `tools/shared` (ABC-12): copy it with the tools.\n");

    ProgramRun run = _repository.RunTool("check");

    Assert.Equal("\"Not here yet\" names tools/shared, which is here. Remove the entry.\n", run.Output);
    Assert.Equal(1, run.ExitCode);
}
```

with

```csharp
private const string NoTicket =
    "\"Not here yet\" has an entry without a ticket in parentheses directly before its first colon, "
    + "such as (ABC-12) or (#12). Add the ticket or remove the entry: ";
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test`. Expected: the rows with a problem and the new test fail with the line of a clean check.
- [ ] **Step 3: Write `ProjectRules.HasTicket` and `FindProblemsOfEntries`, and join it in `Check`.** An entry that `Needs.IsNamedBy` one of the needs that `Needs.IsThere` gives the first line; an entry without a ticket gives `NoTicket` and the entry.
- [ ] **Step 4: Say in the wiki that it is built.** In `docs/wiki/specs.md`, the row of skill-copy loses "Not built yet: " and starts with a capital letter.
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test && sh .githooks/check`. Expected: PASS; `all pass` three times.
- [ ] **Step 6: Commit**

```bash
git add tools/skill-copy tests/Starter.Tests/SkillCopyNeedsCheckTests.cs docs/wiki/specs.md
git commit -m "<KEY>: check asks every Not here yet entry for its ticket"
```

## Tasks 28 and 29: the first copy into each project

These run in the project's repository, as stories there, by a session in that project. Each is two pull requests (spec, "First copy into a project"). The plan is the same for both projects.

### Task 28: First copy into the first project

**Files:**
- In the project: `tools/skill-copy/`, `tools/shared/` and every other tool folder the project has that uses the shared code (all copied by hand from one starter commit), `skills/project-rules/SKILL.md`, `skills/<skills only this project has>/`, `.claude/skills`, `.agents/skills`, `AGENTS.md`, `skills.lock.json`, its check script and CI

**Interfaces:**
- Consumes: the starter with Tasks 1 to 27 in its default branch.
- Produces: nothing.

- [ ] **Step 1: List every difference.** For each skill file of the project, run `git diff --no-index <starter>/skills/<file> .claude/skills/<file>`. Put every difference into a table with its kind (spec, "Kinds of difference") and where it goes.
- [ ] **Step 2: First pull request, its own rules.** Copy `tools/skill-copy` and `tools/shared` from the starter, and from the same starter commit every other tool folder the project has that uses the shared code: a folder under `tools` with a `.cs` file directly in it that holds the line `#:property UsesSharedTools=true` (`grep -l '^#:property UsesSharedTools=true' tools/*/*.cs`). They are written for one another, so a folder left at an older commit can stop building against the new shared code. Name that starter commit in the description. Then build each copied tool (`(cd tools/<folder> && dotnet build <File>.cs)`) and run the project's check: all pass. Write `skills/project-rules/SKILL.md` with "Facts", a section per skill, "Not here yet" (each entry with its ticket) and "To the starter". Move the skills only this project has to `skills/`. Run `(cd tools/skill-copy && dotnet run SkillCopy.cs -- copy)`. Add the line for `project-rules` to `AGENTS.md`. Make the .NET 10 SDK ready on the machine and in CI, and if the project has the wiki test, change it as Task 8, step 7 does. The table of step 1 is in the description, for the user to approve (criterion 35).
- [ ] **Step 3: Second pull request, the copy.** On a new branch, run `(cd tools/skill-copy && dotnet run SkillCopy.cs -- update <ticket> --from <https address of the starter>)`. In the same pull request, add `(cd tools/skill-copy && dotnet run SkillCopy.cs -- check)` to the project's check script, which CI runs.
- [ ] **Step 4: Verify (criterion 36).** Run: `(cd tools/skill-copy && dotnet run SkillCopy.cs -- check)` and the project's check. Expected: `Skills checked, every copy as it should be: <number>` and a passing check. Then `git diff --no-index <starter at the commit of skills.lock.json>/skills/<skill> .claude/skills/<skill>` for every shared skill. Expected: no output.

### Task 29: First copy into the second project

The steps of Task 28, in the second project.

