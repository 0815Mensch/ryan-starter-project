# Analyzer migration

## Description

From version 10, SonarAnalyzer.CSharp's licence forbids using it together with AI, so the build stays on 9.32 and
never updates it. Move every build rule that has a full replacement to Meziantou.Analyzer, the compiler, the .NET
rules or Roslynator. [rules.md](rules.md) compares all 331 Sonar rules that are on today: 81 have a full
replacement, 96 a partial one, 154 none.

With the defaults below, 76 rules move and **SonarAnalyzer 9.32 stays** for the others, until the owner decides the
open points.

## Scope

In scope: moving the 76 rules; adding the Roslynator.Analyzers package; keeping what fails the build today failing it.

Out of scope: removing SonarAnalyzer (needs open points 1 to 4); writing own analyzers; changing which rules are
wanted; any change to a build file in the pull request that adds this spec.

Assumptions, each also an open point where the owner can say otherwise:

- Nothing is lost without the owner's word: a rule without a full replacement stays on 9.32, whose licence
  (LGPL-3.0-only) does not forbid AI (open points 1 to 3).
- "Wherever possible to Meziantou.Analyzer" means: where it has no rule that does the same, a compiler, .NET or
  Roslynator rule may replace the Sonar rule (open point 6).
- A replacement that is stricter than the Sonar rule is accepted (open point 7).
- "Full" holds for the forms that were tried, a few per rule. A review of this spec found four rules where a further
  form slipped through. So each slice tries more forms before it switches a rule off (criterion 1), and a rule with a
  gap stays on 9.32, with its row in rules.md changed to "partial".
- Rules that report nothing today are left as they are (open point 5).

## Acceptance criteria

- [ ] 1. Given each of the 76 moved rules, with examples in at least two different forms that 9.32 reports (a rule
  with only one form has one, and the pull request says so), when built with the new settings, then every form is
  reported by a replacement id, every replacement id in the rule's row of [rules.md](rules.md) is reported, and no
  moved Sonar id is.
- [ ] 2. Given the build settings, when the Sonar rules they switch off are listed, then they are the 76 moved rules
  plus S3267 and S2325 (off today), and no other.
- [ ] 3. Given code with a 301-line file, a comment line of 121 characters, 6 parameters, an empty `if` block,
  commented-out code, a 4th nesting level, 4 boolean operators, an assignment inside an argument, a `ToString` that
  throws in an internal type, an unused public method of a private nested class, a public field of a private nested
  class that is set but never read, a public static field in an internal type, or (in a test file) code that breaks
  S3972 or S3973, when built, then it fails with S104, S103, S107, S108, S125, S134, S1067, S1121, S3877, S1144, S4487,
  S1104, S3972 or S3973, as today.
- [ ] 4. Given a moved rule broken in `tools/shared/ProgramRun.cs`, or in a tool built from a copy of the rule files
  (as `ToolFolderTests` does), when built, then the build fails with the replacement id.
- [ ] 5. Given a class that holds only static members (RCS1102, a Roslynator warning by default that replaces no
  moved rule), when built, then no RCS1102 is reported: of Roslynator only the replacement ids of moved rules are on.
- [ ] 6. Given the repository's own code, when `sh .githooks/check` runs, then it passes with no warning, and no rule
  was switched off or suppressed beyond those that Design lists.
- [ ] 7. Given a restore and a publish, then Roslynator.Analyzers is locked at 5.1.1, SonarAnalyzer.CSharp is still
  9.32.0.97167 and ignored by Dependabot, and the published output holds no analyzer.
- [ ] 8. Given the [Build rules](../build-rules/spec.md) spec, when read after the change, then none of its criteria
  contradicts this one.

## Design

### Where the settings live

A new `Analyzers.globalconfig` (`is_global = true`) in the root, added in `Directory.Build.props` with
`<GlobalAnalyzerConfigFiles Include="$(MSBuildThisFileDirectory)Analyzers.globalconfig" />`.

- Not `.editorconfig`: the `.editorconfig` files with `root = true` under `tools/` cut the root one off, so it does
  not reach the shared tool code that SonarAnalyzer checks today.
- Not named `.globalconfig`: that name is found automatically, also by the tools that have their own build files.
- It holds `severity = none` for the 76 moved Sonar ids and `severity = warning` for every replacement id.
- `dotnet_analyzer_diagnostic.category-roslynator.severity = none`. Without it, 15 rules of Roslynator.Analyzers are
  warnings by default and fail builds. A line for a single id wins over this one. The package's option
  `roslynator_analyzers.enabled_by_default = false` did not switch them off in this file.
- Options: `MA0053.public_class_should_be_sealed = true`;
  `dotnet_code_quality.<id>.api_surface = all` for CA1041, CA1052, CA1058 and CA1070,
  each on its own line (set globally, it adds findings of other rules).
- `.editorconfig` wins over a global file, so its `warning` lines for S1128, S1135 and
  S3358 go away. `MeziantouAnalysisMode` stays `None`.

### Other changes

- `Directory.Build.props`: add `Roslynator.Analyzers` 5.1.1 with `PrivateAssets="all"`; set `GenerateDocumentationFile`
  (IDE0005, which replaces S1128, needs it) and add CS1591 to `NoWarn`. Broken XML documentation comments then fail the
  build, and builds write an XML file.
- `ToolFolderTests.CopyStarterRules` copies the new file. A build without it **passes silently** with fewer rules,
  which is what criterion 4 guards.
- Regenerate every `packages.lock.json`.
- Code that the new rules reject:
  - Seal four public test classes (MA0053): `AgentInstructionsTests`, `GreetingTests`, `NamingTests`, `WikiTests`.
  - Delete an unused `using` in `RunKeyTests.cs` and `tools/jira/JiraSite.cs` (IDE0005), with the new `ToolHash` in
    `Jira.cs`.
- `specs/build-rules/spec.md`: these criteria change, each in the slice named here, and their boxes go back to `[ ]`:

  | Criterion | Why | Slice |
  |---|---|---|
  | 16 | only the named Meziantou and Roslynator rules are on; moved rules fail by their new id | 1 |
  | 15 | S1128 becomes IDE0005 | 3 |
  | 15 | S1135 becomes MA0026 | 4 |
  | 13 | S3358 becomes RCS1238 | 5 |
  | 17 | a third analyzer package | 5 |

### How criterion 1 is tested

A test builds one example project the way `ToolFolderTests` builds a tool: the example files are test
fixtures, copied with the rule files into a temporary folder.

- It adds no package. A `FrameworkReference` to `Microsoft.AspNetCore.App` gives the logging and JavaScript interop
  types (S6672, S6798).
- S4260 needs WPF, which the Linux build does not have. Its example declares `MarkupExtension` and
  `ConstructorArgumentAttribute` itself, under `System.Windows.Markup`; MA0083 reports on those.
- S3904 is reported for a whole project, so it gets a second build with `GenerateAssemblyVersionAttribute=false`.
- The BinaryFormatter examples of S5773 compile only with `EnableUnsafeBinaryFormatterSerialization=true`.
- A rule that turns out to have no example the test can build stays on 9.32.

### Which rules move

A rule moves if its row in [rules.md](rules.md) says "full", it reports something today and it is not one of the
exceptions in open point 4. The replacement is the one in its row. By the last slice each needs:

- Compiler and .NET rules only (12): S112, S818, S2290, S2995, S2996, S3904, S3984, S3998, S4052, S4423,
  S5773, S6610
- IDE rules, without Meziantou or Roslynator (3): S1110, S1128, S3217
- Meziantou, without Roslynator (46): S1006, S1048, S1116, S1117, S1118, S1123, S1135, S1155, S1163, S1210,
  S1699, S2479, S2551, S2674, S2688, S3005, S3168, S3169, S3244, S3260, S3262, S3263, S3376, S3443, S3445, S3450,
  S3451, S3889, S3897, S3903, S3928, S3993, S4035, S4070, S4220, S4260, S4456, S4581, S4830, S6607, S6608, S6612,
  S6618, S6672, S6798, S6966
- Roslynator (15): S927, S1066, S1125, S1185, S1940, S2178, S2345, S2955, S3261, S3265, S3358, S3458, S3600,
  S3981, S4586

Build time: one more analyzer package runs on every build. Not measured.

## Open points for the owner

A "lost rule" is one that would stop failing the build, in whole or in part, if SonarAnalyzer were removed. All of
them are listed in points 1 to 5; titles and partial replacements are in [rules.md](rules.md). Options for points 1
to 4, per rule or per group:

- **A, keep it on 9.32 (default).** Nothing changes. The package stays, without updates.
- **B, accept the loss.** For a partial one, switch its partial replacement on.
- **C, replace it ourselves** with a test or an own analyzer (cheap for file length, more work for most).
- **D, make it a review checklist line** in the coding guidelines.

When every lost rule has B, C or D, the package, `SonarLint.xml`, the Sonar lines in `.editorconfig`, the Dependabot
ignore entry and the file's copy in `ToolFolderTests` go.

### 1. Rules that the build rules spec names

| Rule | Build rules criterion | What is lost without Sonar |
|---|---|---|
| S103 | 10 | comment lines and trailing comments over 120 characters; code lines are still found by RCS0056 |
| S104 | 10 | files over 300 lines; no replacement |
| S107 | 12 | more than 5 parameters; no replacement |
| S134 | 10 | a 4th nesting level; no replacement |
| S1067 | 13 | more than 3 boolean operators; CA1502 counts per method, not per expression |
| S1121 | 13 | assignments inside expressions; no replacement |
| S125 | 15 | commented-out code; no replacement |
| S1144 | 15 | at least: unused non-private methods, properties, constants, indexers and constructors, and fields set but never read, in private nested types; unused private set accessors in any type |
| S108 | 14 | empty `if`, `for`, `foreach`, `while`, `do` and `lock` blocks; only some empty blocks are still found |

### 2. Other rules with a partial replacement (87)

S101, S1172, S1206, S1244, S1481, S1656, S1764, S1848, S1854, S1871, S1905, S1939, S2166, S2190, S2201, S2219, S2223,
S2225, S2259, S2275, S2292, S2306, S2326, S2344, S2346, S2365, S2368, S2372, S2376, S2386, S2486, S2583, S2589, S2629,
S2681, S2701, S2737, S2743, S2761, S2925, S2930, S2933, S2971, S3236, S3247, S3256, S3264, S3329, S3415, S3433, S3442,
S3456, S3457, S3459, S3626, S3655, S3871, S3875, S3877, S3881, S3885, S3887, S3923, S3925, S3963, S3966, S3971, S4015,
S4019, S4050, S4200, S4201, S4426, S4487, S4545, S4663, S5034, S5344, S5542, S5547, S6422, S6580, S6588, S6603, S6605,
S6674, S6678

Option B for S103 adds a second package, `Roslynator.Formatting.Analyzers` (see "Licences"). For S2201, option B could
also switch on IDE0058, which also covers a little of S3241. It reports 36 places in today's tests and
`tools/model-bench`, so it is left off.

S4487 stays on 9.32 because the migration must not check less: IDE0052 misses an `internal` or `public` field that is
set but never read in a private nested class. Option B accepts that gap.

### 3. Other rules without a replacement (134)

S127, S907, S1075, S1133, S1134, S1168, S1186, S1199, S1215, S1264, S1450, S1607, S1643, S1694, S1696, S1751, S1862,
S1944, S1994, S2053, S2094, S2114, S2115, S2123, S2139, S2183, S2184, S2187, S2198, S2222, S2234, S2251, S2252,
S2291, S2328, S2437, S2445, S2692, S2696, S2699, S2755, S2757, S2857, S2934, S2953, S2970, S2997, S3010, S3011,
S3060, S3063, S3172, S3218, S3220, S3237, S3241, S3246, S3249, S3251, S3343, S3346, S3363, S3397, S3398, S3400,
S3427, S3431, S3440, S3444, S3447, S3449, S3453, S3464, S3466, S3597, S3598, S3603, S3604, S3610, S3869, S3878,
S3926, S3927, S3949, S4061, S4136, S4143, S4144, S4158, S4159, S4210, S4211, S4275, S4277, S4347, S4428, S4433,
S4524, S4583, S4635, S5445, S5659, S5856, S6377, S6419, S6420, S6424, S6561, S6562, S6575, S6602, S6609, S6613,
S6617, S6667, S6668, S6670, S6673, S6675, S6677, S6781, S6797, S6800, S6930, S6931, S6932, S6934, S6960, S6961,
S6962, S6964, S6965, S6967, S6968

### 4. Full replacements that still miss a part (3)

| Rule | What the replacement misses |
|---|---|
| S1104 | public static fields in internal types (MA0069) |
| S3972 | everything in test folders, where IDE0055 is off |
| S3973 | the same as S3972 |

Option B here means moving the rule and accepting that gap.

### 5. Rules that report nothing with today's settings (22)

S1313, S2068, S2077, S2092, S2245, S2257, S2612, S3330, S4036, S4502, S4507, S4790, S4792, S5042, S5122, S5332,
S5443, S5693, S5753, S5766, S6444, S6640

Removing them loses nothing in practice. Criterion 16 of the build rules says today that every rule 9.32 has on by
default fails the build, which overstates these. Options: **leave them** (default); or switch on the replacements
that rules.md has for some, which makes the build stricter than today (a few are on already).

### 6. Roslynator

15 moved rules need it (list above). Options: **add the package** (default); or keep those 15 on 9.32 and add no
package.

### 7. Stricter replacements

These fail code that passes today. Options per rule: **accept** (default), or keep the rule on 9.32.

| Rule | Also fails |
|---|---|
| S112 | creating a reserved exception without throwing it, and the other types of CA2201 |
| S818 | `1lu` and `1lU` |
| S1110 | the other cases of IDE0047, such as `var (x, y) = ((1, 2));` |
| S1128 | an unused alias, `using static` or `global using`, a `using` of a parent namespace or one that a global `using` already gives, and a `using` whose types are written with their full name or keyword |
| S1185 | a redundant `GetHashCode` override |
| S1940 | `!!x` |
| S2345 | every enum without explicit values |
| S2479 | the other cases of MA0243 |
| S2551 | locking on a string, and the other cases of MA0064 |
| S3168, S3169, S3217, S3451 | the other cases of MA0155, MA0030, IDE0220, MA0088 |
| S3260, S4035 | every unsealed class without a subclass, public ones too |
| S3897 | structs |
| S3903 | delegates outside a namespace |
| S3984 | the other cases of CA1806, such as an ignored `TryParse` result |
| S3998 | the other cases of CA2002 |
| S4423 | a protocol written as a number |
| S4830 | every own certificate check |
| S5773 | a `BinaryFormatter` that the method did not create |
| S6612 | the other cases of MA0105 |

## Licences

| Package | Version | Licence | |
|---|---|---|---|
| Roslynator.Analyzers | 5.1.1 | Apache-2.0 | new |
| Roslynator.Formatting.Analyzers | 5.1.1 | Apache-2.0 | only with option B for S103 |
| Meziantou.Analyzer | 3.0.362 | MIT | used already |
| SonarAnalyzer.CSharp | 9.32.0.97167 | LGPL-3.0-only | used already, stays for now |

Taken from each package's nuspec file. Neither Roslynator package depends on another package.

## Verified, and not

How [rules.md](rules.md) was made: every rule got its own throwaway examples (breaking and clean), built with SDK
10.0.116, the package versions above and the .NET analyzers; only rule descriptors and diagnostics of SonarAnalyzer
were used, not its source.

The design was built once in a throwaway copy of the repository: with the code changes above and two disposal fixes that
moving S2930 needed, all 212 tests passed once S104 was switched off for the 5 added lines in `Jira.cs`. A moved rule
broken in `ProgramRun.cs` failed the build. That trial still moved S103, S1144, S3877 and S4487; it was not repeated
with the 76.

The compiler and .NET rules were tried again with many more forms: 20 of the 32 that rules.md had as full let one
through, named in the Note column there. The IDE rules of slice 3 were tried the same way: 7 of the 10 let one through.

Not verified:

- Only a few forms per rule; "full" means full for those, and other "full" rows may have gaps like S103, S1144, S3877
  and S4487.
- The moved rules' examples were not rebuilt under the planned settings, only tried one rule at a time during the
  comparison. Criterion 1 is that check.
- MSTest, NUnit, NSubstitute and EF Core rules: the repository uses none of these.
- Why CA1727, CA1848 and CA2023 stayed silent in one large example project though they fire in a small one.
- S3330's replacement CA5396 was tried against a stand-in for `System.Web.HttpCookie` only.
- Partial replacements (option B) were not built under the planned settings.
- Build time, Windows, what a publish contains, and whether newer Roslynator versions exist.

## Slices

1. `Analyzers.globalconfig`, its include, the copy in `ToolFolderTests`, the example test and one moved rule (S1116);
   build rules criterion 16 - tests: 1, 2, 4 (for that rule)
2. The compiler and .NET rules - tests: 1, 2, 6
3. The IDE rules, with the documentation file; build rules criterion 15 - tests: 1, 2, 6
4. The other 45 Meziantou rules, with the four sealed classes; build rules criterion 15 - tests: 1, 2, 6
5. The Roslynator package, its category switched off and its 15 rules; build rules criteria 13 and 17 - tests: 1, 2,
   5, 7
6. Finalize: check what stays on Sonar and the build rules spec - tests: 3, 8

This needs several pull requests, so the story should be split, one story per slice.
