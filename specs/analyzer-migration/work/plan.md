# Analyzer Migration Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move the 103 SonarAnalyzer rules that have a full replacement, keeping what fails the build today failing it.

**Architecture:** A global analyzer config switches the moved Sonar ids off and their replacements on. One test builds one example project from the rule files and checks who reports each example; a second set of tests reads the settings files. One slice per task and per pull request.

**Tech Stack:** .NET 10, C#, xunit.v3, Meziantou.Analyzer 3.0.362, Roslynator.Analyzers 5.1.1, SonarAnalyzer.CSharp 9.32.0.97167.

**Spec:** [spec.md](../spec.md), rule table [rules.md](../rules.md). Defaults of all seven open points.

## Start condition

**Start only after all open model benchmark pull requests are merged:** #67, #68, #69, #70, #73, #74, #76, #77, #78, #81, #82, #86, #93. Branch from `main` after that. The findings below come from a trial build of these settings on the branch tips (2026-12-27), not on the merged result, so each task builds first and fixes what the build names.

Files this plan changes that open pull requests also change (merge these first, or rebase onto them):

| File | Task | Open pull requests |
|---|---|---|
| `tools/model-bench/ModelBench.Tests/Mocks/MockRepository.cs` | 1 | #78 |
| `tools/model-bench/ModelBench/Guard/GuardHook.cs`, its tests | 2 | #77, #81 |
| `tools/model-bench/ModelBench.Tests/Mocks/MockSessions.cs` | 3 | #68, #81 |
| `tools/model-bench/ModelBench.Tests/RunKeyTests.cs` | 3, 5 | #76, #77, #81 |
| `tools/model-bench/ModelBench.Tests/GradingCopyTests.cs`, `WeakeningTests.cs`, `ModelBench/Grading/Weakening.cs` | 4, 5 | #74 |
| `tools/model-bench/project/src/**`, `project/tests/**` | 4 | #67, #69, #70, #73 |
| `ModelBench/Sessions/ClaudeCommand.cs` | 5 | #77, #81, #86, #93 |
| `ModelBench/CommandLine.cs` | 5 | #68, #74, #76, #78, #82 |
| `ModelBench/Guard/DotnetArguments.cs`, `ShellTokens.cs`; `ExpectedArgument.cs` | 5 | #77; #81 |
| `ModelBench/Running/RunResult.cs`; `Sessions/SessionOutcome.cs`; `Authoring/SelfTest.cs` | 5 | #68, #76; #68; #78 |
| `tests/Starter.Tests/ToolFolderTests.cs`, `tools/pr-status/PrStatus.cs` | 1, 5 | #75 (not a benchmark pull request) |

## Global Constraints

- SonarAnalyzer.CSharp stays `[9.32.0.97167]`, ignored by Dependabot, never updated.
- Roslynator.Analyzers `5.1.1`, `PrivateAssets="all"`. No other new package.
- `MeziantouAnalysisMode` stays `None`. Settings go in `Analyzers.globalconfig`, never in `.editorconfig` and never named `.globalconfig`.
- No rule is switched off or suppressed beyond those the spec's Design lists: no `#pragma`, no `SuppressMessage`, no `NoWarn` except CS1591.
- A rule for which a form slips through, or has no buildable example, stays on 9.32: remove it from the settings and `MovedRules`, change its row in `rules.md` to "partial", and say so in the pull request.
- Every task, before each new rule: write two different forms (one if the rule has only one; say so in the pull request) and check that 9.32 reports each. Command, run in the temporary example project before the settings change: `dotnet build -p:TreatWarningsAsErrors=false`; expected: each form file has its `S` id.
- Every task ends with `sh .githooks/check` passing without a warning.
- A changed criterion of `specs/build-rules/spec.md` gets its box back to `[ ]`. Boxes in this spec stay `[ ]` until Task 6.
- Commit messages: `<KEY>: <summary>`, `<KEY>` being the slice's story.

## Review Focus

1. A copy of the rule files without `Analyzers.globalconfig` builds green with fewer rules. Expected: every list of copied rule files holds it, the benchmark's too (Task 1).
2. One key stands twice in the global config, as several Sonar rules share a replacement (CA1806, CA1711, IDE0059, RCS1068, MA0053, MA0031). The compiler then drops the key. Expected: each key once (Task 1).
3. An `.editorconfig` line for a moved or replacement id wins over the global file. Expected: no such line with another severity (Task 1).
4. The benchmark's guard hook meets an unforeseen exception after its catch is changed for CA1031. An exit code other than "blocked" lets the call run. Expected: still blocked (Task 2).
5. Explicit enum values (RCS1161) differ from the implicit ones, so `default` or a comparison changes meaning without an error. Expected: 0, 1, 2 … in the order written (Task 5).

## Test design

| File (`tests/Starter.Tests/`) | Content |
|---|---|
| `StarterRules.cs` | `static void StarterRules.CopyTo(string folder)`, moved from `ToolFolderTests.CopyStarterRules` |
| `MovedRules.cs` | `record MovedRule(string SonarId, string[] ReplacementIds, bool IsProjectWide = false)`; `static IReadOnlyList<MovedRule> MovedRules.All`, grows per task |
| `ExampleProject.cs` | `record Finding(string? File, string Id)`, `File` null for a finding of the whole project (the build prints it against the `.csproj`); `static IReadOnlyList<Finding> ExampleProject.Build(params string[] properties)`: temporary folder, `StarterRules.CopyTo`, the fixtures, `dotnet build -p:TreatWarningsAsErrors=false`; a failed build throws with the output |
| `ExampleProjectBuild.cs` | xunit class fixture, so the project is built once |
| `MovedRuleTests.cs` | criterion 1; each test walks `MovedRules.All` and takes that rule's files, so other fixtures in the folder are left to their own tests |
| `AnalyzerSettingsTests.cs` | criteria 2, 7 and Review Focus 1 to 3 |
| `Fixtures/MovedRules/Example.csproj.txt` | SDK `Microsoft.NET.Sdk`, `<FrameworkReference Include="Microsoft.AspNetCore.App" />` |
| `Fixtures/MovedRules/<SonarId>_<form>.cs.txt` | one form each, namespace `Examples.<SonarId>Form<form>` |

In the tables below, `S1>A B` means Sonar rule S1 is replaced by ids A and B (`MovedRules.All`), and its examples must make both report.

---

### Task 1: Settings file, example test and S1116

**Files:**
- Create: `Analyzers.globalconfig`; the test files above; `Fixtures/MovedRules/Example.csproj.txt`, `S1116_1.cs.txt`, `S1116_2.cs.txt`
- Modify: `Directory.Build.props`, `tests/Starter.Tests/ToolFolderTests.cs`, `specs/build-rules/spec.md`, `tools/model-bench/ModelBench/Copies/RepositoryFiles.cs`, `tools/model-bench/ModelBench.Tests/Mocks/MockRepository.cs`, `tools/model-bench/ModelBench.Tests/WorkspaceTests.cs`

**Interfaces:**
- Produces: the types in "Test design", exactly as written there.

**Moved:** S1116>MA0037

- [ ] **Step 1: Write the failing tests.** S1116 forms: `int total = 0;;`, and a `;` alone on a line inside a method body.

```csharp
// MovedRuleTests
Assert_every_form_of_a_moved_rule_is_reported_by_its_replacement()
    // names of form files without a finding of one of their rule's ReplacementIds: empty
Assert_every_replacement_of_a_moved_rule_reports()
    // "SonarId id" pairs from MovedRules.All that no form file of that rule has: empty
Assert_no_moved_rule_reports()
    // findings whose id is a SonarId of MovedRules.All: empty

// AnalyzerSettingsTests (read Analyzers.globalconfig and every tracked .editorconfig)
Assert_the_build_settings_switch_off_the_moved_rules_and_no_other()
    // S ids with severity none == SonarIds of MovedRules.All plus "S3267", "S2325"
Assert_every_replacement_is_a_warning()
Assert_no_key_stands_twice_in_the_analyzer_settings()
Assert_no_editorconfig_gives_a_moved_or_replacement_rule_another_severity()
Assert_every_build_rule_file_is_copied_to_a_tool_build()
    // every $(MSBuildThisFileDirectory) file name in Directory.Build.props is in StarterRules' list
    // and in RepositoryFiles.cs (read as text)

// ToolFolderTests
Assert_a_moved_rule_broken_in_shared_code_fails_the_build_of_a_tool()
    // append an internal class with an empty statement to the copied ProgramRun.cs of check-open-prs;
    // exit code != 0, output contains "MA0037"
```

In `WorkspaceTests.CopiedFiles` add `"Analyzers.globalconfig"` before `"CodeMetricsConfig.txt"`; in `MockRepository` write it as `is_global = true`.

- [ ] **Step 2: Run** `dotnet test`. Expected: the new tests and `WorkspaceTests` fail.
- [ ] **Step 3: Implement.** `Analyzers.globalconfig`: `is_global = true`, `dotnet_diagnostic.S1116.severity = none`, `dotnet_diagnostic.MA0037.severity = warning`. In `Directory.Build.props`: `<GlobalAnalyzerConfigFiles Include="$(MSBuildThisFileDirectory)Analyzers.globalconfig" />`. Add the file name to `StarterRules` and `RepositoryFiles.BuildRuleNames`. The benchmark copy is covered by criterion 4 ("built from a copy of the rule files"); say in the pull request that it changes run keys, so stored benchmark results are run again.
- [ ] **Step 4: Change build rules criterion 16** to: "Given any other rule that SonarAnalyzer 9.32 has on by default, a break fails the build too, except S3267 and S2325; a rule that [moved](../analyzer-migration/spec.md) fails it by its new id. Of Meziantou.Analyzer and Roslynator.Analyzers only the rules that replace a Sonar rule or are named here are on."
- [ ] **Step 5: Run** `sh .githooks/check`. Expected: PASS, no warning.
- [ ] **Step 6: Commit** `<KEY>: Move S1116 to MA0037`

---

### Task 2: Compiler and .NET rules

**Files:**
- Modify: `Analyzers.globalconfig`, `.editorconfig` (drop the S2486 line), `tests/Starter.Tests/MovedRules.cs`, `ExampleProjectBuild.cs`, `MovedRuleTests.cs`, `tools/jira/Jira.cs`, `tools/wait-job/WaitJob.cs`, `tools/model-bench/ModelBench/Guard/GuardHook.cs`, `specs/build-rules/spec.md`
- Create: form files for the rules below
- Test: `tools/model-bench/ModelBench.Tests/GuardHookTests.cs`

**Interfaces:** Consumes Task 1's types. S3904 and its replacement CA1016 report the whole project, not a file: its entry is `IsProjectWide: true` and has no form file (one form only; say so in the pull request). `ExampleProjectBuild` adds the findings of a second `ExampleProject.Build("GenerateAssemblyVersionAttribute=false")`, and the tests of `MovedRuleTests` match such a rule by id against the findings with `File` null.

**Moved (32):** S112>CA2201; S818>CS0078; S1848>CA1806; S2166>CA1711; S2259>CS8602; S2275>CA2241; S2290>CA1070; S2344>CA1711; S2346>CA1008; S2376>CA1044; S2486>CA1031; S2930>CA2000; S2995>CA2013; S2996>CA2019; S3256>CA1820; S3264>CS0067; S3655>CS8629; S3871>CA1064; S3881>CA1063; S3904>CA1016; S3963>CA1810; S3971>CA1816; S3984>CA1806; S3998>CA2002; S4015>CS0108; S4052>CA1058; S4423>CA5364 CA5397; S5034>CA2012; S5547>CA5350 CA5351; S5773>CA2300; S6610>CA1865 CA1866; S6678>CA1727

**Result:** 12 moved: S112, S818, S2290, S2995, S2996, S3904, S3984, S3998, S4052, S4423, S5773 and S6610
(CA1866 only). The other 20 let a form through and stay on 9.32 (Note column of rules.md), so `.editorconfig`,
`Jira.cs`, `WaitJob.cs`, `GuardHook.cs` and build rules criterion 14 are unchanged.

- [ ] **Step 1: Write the failing test:** add the 32 entries to `MovedRules.All` and their form files.
- [ ] **Step 2: Run** `dotnet test`. Expected: `MovedRuleTests` and `AnalyzerSettingsTests` fail.
- [ ] **Step 3: Settings:** `none` for the 32 ids, `warning` once per replacement id, and `dotnet_code_quality.<id>.api_surface = all` for CA1008, CA1044, CA1058, CA1063, CA1070, CA1711, one line each.
- [ ] **Step 4: Guard test:** `Assert_a_crashing_guard_exits_2` in `GuardHookTests` already pins that a failing guard blocks. Run it before and after the fix: PASS both times.
- [ ] **Step 5: Fix the rejected code** (build first, `dotnet build`):
  - `Jira.cs`, `JiraSite` (CA2000): field `private readonly SocketsHttpHandler _handler = new SocketsHttpHandler { AllowAutoRedirect = false };`, in the constructor `_handler.UseProxy = !address.IsLoopback;` then `_client = new HttpClient(_handler)` with the same initializer. One line more, within S104.
  - `WaitJob.cs` (CA2000): `using StreamWriter file = new StreamWriter(path);` then `using JobLog log = new JobLog(file);`.
  - `GuardHook.cs` (CA1031): the hook must block on any failure, so it keeps catching everything: `catch (Exception exception) when (Report(exception))`, where `private static bool Report(Exception exception)` writes the "The guard failed:" line to stderr and returns `true`. A comment there says the catch-all is deliberate. CA1031 accepts a filtered catch, so name this in the pull request for the owner to see.
- [ ] **Step 6: Change build rules criterion 14** to: "Given an empty `catch`, `dotnet build` fails; with a comment in it that says why, it succeeds, unless it catches all exceptions without `when` and does not rethrow: that fails (rules S108, CA1031)."
- [ ] **Step 7: Run** `sh .githooks/check`. Expected: PASS. The file-based tools build in it through their tests.
- [ ] **Step 8: Commit** `<KEY>: Move the compiler and .NET rules off SonarAnalyzer`

---

### Task 3: IDE rules

**Files:**
- Modify: `Analyzers.globalconfig`, `.editorconfig` (drop the S1128, S1172, S1481 lines), `Directory.Build.props`, `tests/Starter.Tests/MovedRules.cs`, `tools/model-bench/ModelBench.Tests/Mocks/MockSessions.cs`, `RunKeyTests.cs`, `specs/build-rules/spec.md`
- Create: form files for the rules below

**Interfaces:** Consumes Task 1's types.

**Moved (10):** S1110>IDE0047; S1128>IDE0005; S1172>IDE0060; S1481>IDE0059 CS0168; S1854>IDE0059; S2292>IDE0032; S2681>IDE0011; S2933>IDE0044; S3217>IDE0220; S4201>IDE0078

**Result:** 3 moved: S1110, S1128 and S3217. The other 7 let a form through and stay on 9.32 (Note column of
rules.md), so `MockSessions.cs` and the `.editorconfig` lines of S1172 and S1481 are unchanged.

- [ ] **Step 1: Write the failing test:** add the 10 entries and form files.
- [ ] **Step 2: Run** `dotnet test`. Expected: FAIL for the new entries.
- [ ] **Step 3: Implement:** settings lines as in Task 2; in `Directory.Build.props` `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and `<NoWarn>$(NoWarn);CS1591</NoWarn>`.
- [ ] **Step 4: Fix the rejected code:** in `MockSessions.ResolveModelAsync` name the unused parameter `_` (IDE0060 is stricter than S1172: non-private methods too; say so in the pull request). In `RunKeyTests.cs` delete the unused `using` (IDE0005). Fix any broken XML documentation comment the build names.
- [ ] **Step 5: Change build rules criterion 15** to: "Given an unused `using`, private method, method parameter or local variable, commented-out code or a `TODO`, `dotnet build` fails (rules IDE0005, S1144, IDE0060, IDE0059, CS0168, S125, S1135)."
- [ ] **Step 6: Run** `sh .githooks/check`. Expected: PASS.
- [ ] **Step 7: Commit** `<KEY>: Move the IDE rules off SonarAnalyzer`

---

### Task 4: The other Meziantou rules

**Files:**
- Modify: `Analyzers.globalconfig`, `.editorconfig` (drop the S1135 line), `tests/Starter.Tests/MovedRules.cs`, `AgentInstructionsTests.cs`, `GreetingTests.cs`, `NamingTests.cs`, `WikiTests.cs`, `tools/model-bench/ModelBench/Grading/Weakening.cs`, `ModelBench.Tests/GradingCopyTests.cs`, the public classes and records under `tools/model-bench/project/src` and `project/tests`, `specs/build-rules/spec.md`
- Create: form files for the rules below

**Interfaces:** Consumes Task 1's types.

**Moved (45):** S1006>MA0061; S1048>MA0086; S1117>MA0084; S1118>MA0036 CA1052; S1123>MA0070 CA1041; S1135>MA0026; S1155>MA0031; S1163>MA0072; S1210>MA0097 CS0660; S1699>MA0056; S2479>MA0243; S2551>MA0064; S2674>MA0060; S2688>MA0082; S3005>MA0033; S3168>MA0155; S3169>MA0030; S3244>MA0085; S3260>MA0053; S3262>MA0081; S3263>MA0195; S3376>MA0057 MA0058 MA0059; S3443>MA0130; S3445>MA0027; S3450>MA0087; S3451>MA0088; S3889>MA0035; S3897>MA0077; S3903>MA0047; S3928>MA0015; S3993>MA0010; S4035>MA0053; S4070>MA0062; S4220>MA0091 MA0092 MA0093; S4260>MA0083; S4456>MA0050; S4581>MA0067; S4830>MA0039 CA5359; S6607>MA0063; S6608>MA0098; S6612>MA0105; S6618>MA0111; S6672>MA0180; S6798>MA0118; S6966>MA0042

- [ ] **Step 1: Write the failing test:** add the 45 entries and form files. The S4260 examples declare `MarkupExtension` and `ConstructorArgumentAttribute` themselves in `namespace System.Windows.Markup`.
- [ ] **Step 2: Run** `dotnet test`. Expected: FAIL for the new entries.
- [ ] **Step 3: Settings:** lines as before; `MA0053.public_class_should_be_sealed = true`; `api_surface = all` for CA1041 and CA1052.
- [ ] **Step 4: Fix the rejected code:**
  - MA0053: `sealed` on every class and record the build names. In the trial: the four test classes and nearly every public class of the benchmark's Toolshed project and its tests, far more than the spec's four. If a ticket under `tools/model-bench/tickets/` has a `start.diff` or hidden tests by then, check they still apply and pass.
  - `Weakening.cs` (MA0031): `.Where(same => same.Skip(known.Count(old => old == same.Key)).Any())`.
  - `GradingCopyTests.cs` (MA0042): make the `MockBuildHost` lambda `async`, `await File.ReadAllTextAsync(...)` and the passing run.
- [ ] **Step 5: Change build rules criterion 15:** replace the rule id `S1135` with `MA0026`.
- [ ] **Step 6: Run** `sh .githooks/check` (the Toolshed projects are part of the solution). Expected: PASS.
- [ ] **Step 7: Commit** `<KEY>: Move the other Meziantou rules off SonarAnalyzer`

---

### Task 5: Roslynator

**Files:**
- Modify: `Directory.Build.props`, `Analyzers.globalconfig`, `.editorconfig` (drop the S3358 line), every `packages.lock.json`, `tests/Starter.Tests/MovedRules.cs`, `MovedRuleTests.cs`, `AnalyzerSettingsTests.cs`, `specs/build-rules/spec.md`, and the files with enums in Step 4
- Create: form files for the rules below, `Fixtures/MovedRules/RCS1102_1.cs.txt`
- Test: `tools/model-bench/ModelBench.Tests/EnumValueTests.cs`

**Interfaces:** Consumes Task 1's types.

**Moved (15):** S927>RCS1168 CS8826; S1066>RCS1061; S1125>RCS1033 RCS1068 RCS1104; S1185>RCS1132; S1940>RCS1068; S2178>RCS1233; S2345>RCS1161; S2955>RCS1165; S3261>RCS1259; S3265>RCS1130; S3358>RCS1238; S3458>RCS1069; S3600>RCS1193; S3981>MA0031 RCS1215; S4586>RCS1210

- [ ] **Step 1: Write the failing tests:** add the 15 entries and form files (MA0031 is set already: no second line). `RCS1102_1` is a public class that holds only static members.

```csharp
Assert_no_roslynator_rule_reports_beyond_the_replacements()   // MovedRuleTests
    // findings with an "RCS" id that is no ReplacementId of MovedRules.All: empty; RCS1102_1 has no RCS finding
Assert_the_analyzer_versions_are_locked()                     // AnalyzerSettingsTests
    // every tracked packages.lock.json: Roslynator.Analyzers resolved "5.1.1",
    // SonarAnalyzer.CSharp resolved "9.32.0.97167"; .github/dependabot.yml ignores SonarAnalyzer.CSharp
```

- [ ] **Step 2: Run** `dotnet test`. Expected: FAIL.
- [ ] **Step 3: Implement:** `<PackageReference Include="Roslynator.Analyzers" Version="5.1.1" PrivateAssets="all" />`; `dotnet_analyzer_diagnostic.category-roslynator.severity = none`; settings lines as before. Regenerate the locks: `dotnet restore --force-evaluate`, then the same with `tools/jira/Jira.cs` and `tools/wait-job/WaitJob.cs`.
- [ ] **Step 4: RCS1161:** first add `Assert_every_enum_counts_from_0_in_the_order_written` (every enum type of the `ModelBench` assembly has the values 0, 1, 2 … in declaration order; it passes before and after). Then write explicit values, from 0 in the order written, on every enum the build names. In the trial: `PrStatus.cs`; in `ModelBench`: `Copies/Role.cs`, `Sessions/ClaudeCommand.cs`, `Sessions/SessionOutcome.cs`, `CommandLine.cs`, `Guard/DotnetArguments.cs`, `Guard/ExpectedArgument.cs`, `Guard/ShellTokens.cs`, `Running/RunResult.cs`, `Authoring/SelfTest.cs`; in `ModelBench.Tests`: `RunKeyTests.cs`, `WeakeningTests.cs`. `PrStatus.cs` is built only by `ToolFolderTests`, and no test reads its enum: compare its values by eye.
- [ ] **Step 5: Change build rules criterion 13:** replace `S3358` with `RCS1238`. Criterion 17: "both analyzer packages" becomes "the three analyzer packages".
- [ ] **Step 6: Run** `sh .githooks/check`, then `dotnet publish src/Starter.Core -c Release -o <temporary folder>`. Expected: PASS; no `Analyzer` or `Roslynator` file in the folder.
- [ ] **Step 7: Commit** `<KEY>: Move 15 rules to Roslynator`

---

### Task 6: Finalize

**Files:**
- Modify: `tests/Starter.Tests/MovedRuleTests.cs`, `ExampleProject.cs`, `specs/analyzer-migration/spec.md`, `specs/build-rules/spec.md` (only if a criterion contradicts), `docs/wiki/specs.md` (the "Not built yet" row)
- Create: form files under `Fixtures/MovedRules/` for the rules that stay
- Delete: `specs/analyzer-migration/work/`

**Interfaces:** Consumes `ExampleProject.Build`. Change it to copy fixtures named `tests_<id>_1.cs.txt` into a `tests/` folder of the example project.

- [ ] **Step 1: Write the test** (it should pass at once; check that by switching one id off locally and seeing it fail):

```csharp
[Theory] // S104 S103 S107 S108 S125 S134 S1067 S1121 S3877 S1144 S4487 S1104, in tests/: S3972 S3973
Assert_a_rule_that_stays_still_reports(string sonarId)
    // the form file of sonarId has a finding with that id
```

Forms, one each, as criterion 3 words them: a 301-line file, a 121-character comment line, 6 parameters, an empty `if` block, commented-out code, a 4th nesting level, 4 boolean operators, an assignment in an argument, a throwing `ToString` in an internal type, an unused public method and a set but never read public field in a private nested class, a public static field in an internal type, and the S3972 and S3973 breaks.

- [ ] **Step 2: Run** `dotnet test`. Expected: PASS.
- [ ] **Step 3: Check criterion 8:** read `specs/build-rules/spec.md` against this spec; fix a contradiction, and tick its changed criteria again as far as a test or a hand check proves them.
- [ ] **Step 4: Finalize** as spec-driven-development phase 8 says. Keep `rules.md`. Put the open points that are still open into the pull request description, for the owner.
- [ ] **Step 5: Run** `sh .githooks/check`. Expected: PASS.
- [ ] **Step 6: Commit** `<KEY>: Finalize the analyzer migration`
