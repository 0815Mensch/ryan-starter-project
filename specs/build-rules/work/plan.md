# Plan: strict C# standards (SFGR-237)
Assumptions: the limits (30, 300, 120, 3, 3) are proposals the user confirms by merging. Sonar's default rules stay on, except S3267 (loops to LINQ, which allocates) and S2325 (members to static, only a suggestion in .NET too). Rules no analyzer has are checked in review. Stacked on PR 5, whose wording it extends.
One slice, one pull request:
1. `Directory.Build.props`: Meziantou.Analyzer 3.0.362 (MIT, all rules off by default) and SonarAnalyzer.CSharp 10.38.0.16364, both `PrivateAssets="all"`; lock file for every project. `SonarLint.xml`: the limits. `.editorconfig`: the rules of criteria 10 to 15 as warnings (= errors).
2. Prove each rule with a throwaway file holding one mistake each and one near miss at each limit, in `src` and in `tests`.
3. Starter's own code: shorten 5 lines, remove `!`, whatever else the rules in `clean-csharp.md` hit. Behaviour unchanged, 5 tests pass.
4. `.claude/skills/coding-guidelines/clean-csharp.md`: the standards with examples, Dextinity named as a source. `SKILL.md`: pointer, "(build)" at the two rules of PR 5 the build now checks. `writing-code-well`: a mistake found twice gets a build rule.
5. Wiki: link the new file, update the build rules line. Finalize: tick, delete this folder.
