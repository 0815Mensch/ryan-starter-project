# Research notes (temporary; input for spec.md)

State: `rules.md` here is the rule table (generated, complete). `spec.md` is not written yet.
When it is: move `rules.md` up beside it, link it from spec.md, and add the spec to `docs/wiki/specs.md` (WikiTests
fails for a page the wiki does not reach, so that one row outside specs/ is needed). `work/` is skipped by that test.
`new-ids.txt`: replacement ids to switch on that the repo does not have on today.

## How the table was verified

- Each rule got its own throwaway example (breaking forms, and a clean counterpart) built with SDK 10.0.116,
  SonarAnalyzer 9.32.0.97167, Meziantou.Analyzer 3.0.362, Roslynator.Analyzers and .Formatting.Analyzers 5.1.1,
  and the built-in analyzers. Every claimed replacement id was seen in a second full rebuild.
- No SonarAnalyzer source was read; only rule descriptors (id, title, tags) and diagnostics.
- "none": no diagnostic that checks the same thing. Some forms still fail by another check: S6617 (MA0020, one form),
  S2445 (IDE0044), S2757 (IDE0055), S1751 (CS0162), S2198 (CS0652).
- Each replacement was also tried with the types made `internal`; "public types only" in the table is that result.

## Not verified

- Only a few forms per rule; "full" means full for those.
- MSTest, NUnit, NSubstitute and EF Core rules: the repo uses none of them.
- Why CA1727, CA1848 and CA2023 stayed silent in one large harness though they fire in a small project.
- S3330 (CA5396) was tried against a stub of System.Web.HttpCookie only.

## Design findings

- Severities for new ids belong in one global config file (`is_global = true`) named NOT `.globalconfig`
  (that name is auto-discovered and would leak into tools/pr-status and tools/check-open-prs), included by
  `<GlobalAnalyzerConfigFiles>` in Directory.Build.props. `.editorconfig` has `root = true` copies under tools/shared,
  so it misses the linked tool code that SonarAnalyzer checks today; the global config reaches it (tried).
- tests/Starter.Tests/ToolFolderTests.cs `CopyStarterRules` must copy the new file and drop SonarLint.xml.
- Regenerate all packages.lock.json; drop the SonarAnalyzer ignore entry in .github/dependabot.yml.
- `MeziantouAnalysisMode` is None, so each MA id is switched on alone. Hidden or off by default, so they need a
  severity too: MA0155, MA0172, CA1031, CA1046, CA1063, CA1064, CA1065, CA1820, CA2000, CA5396, CA5401,
  RCS1069, RCS1134, RCS1238, IDE0220.
- IDE0005 (S1128) needs `GenerateDocumentationFile` true (verified) and then `NoWarn` CS1591.
- Options: `roslynator_max_line_length = 120` (RCS0056, keeps S103); `MA0053.public_class_should_be_sealed = true`
  (S4035); `dotnet_code_quality.<id>.api_surface = all` per rule, never globally, for CA1008 CA1041 CA1044 CA1051
  CA1052 CA1058 CA1063 CA1070 CA1707 CA1711 CA1819 (a global setting adds CA1720 and CA1859 findings).
- tests sections of .editorconfig turn off CA1707, IDE0055, CA1861, CA1305: part of S101, S3972, S3973, S6580 is lost in tests.
- Trial build of the whole repo with every new id on: 41 findings. 36 IDE0058 (tests and model-bench),
  4 MA0053 (public test classes, from the option above), 1 MA0011 (tests/Starter.Tests/MockServer.cs:84).
  src/Starter.Core is clean. Without IDE0058: 5 findings. So the table leaves IDE0058 off (S2201 partial, S3241 none).

## Licences (from the nuspec files)

Meziantou.Analyzer MIT (already used). New: Roslynator.Analyzers 5.1.1 Apache-2.0, Roslynator.Formatting.Analyzers
5.1.1 Apache-2.0 (needed for RCS0056 and the other RCS0* ids). SonarAnalyzer.CSharp 9.32 is LGPL-3.0-only.
No new test analyzers: xunit.analyzers already comes with xunit.v3.

## Open points for the owner (name in spec.md, with a proposed default)

- Lost rules that specs/build-rules criteria name: S104 file length (criterion 10), S107 parameter count (12),
  S134 nesting (10), S1067 boolean operators (13), S1121 (13), S125 commented-out code (15) have no replacement;
  S108 empty blocks (14) is partial. Criteria 10 and 12 to 17 change with the implementation.
- Every other "none" and "partial" row. Options: accept the loss; keep SonarAnalyzer 9.32 for only those (others
  severity none; the 9.32 licence allows it); an own test or analyzer (e.g. file length); a review checklist line.
- The 22 silent-today rules lose nothing in practice; build-rules criterion 16 overstates them today.
- IDE0058 on or off.
