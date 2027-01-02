# SFGR-261: four openings before the first run on the PC

**Approval:** none needed. It is a fix back to criteria that stand, and no criterion changes: 4 (a Claude session works only in its work folder), 22 (a sandbox shares only the one folder), 23 (its only network target is the proxy) and 24 (the runner checks that, and stops if a check fails).

## Plan

**Done when:**

1. Given any Claude session the runner starts on the computer, then `@<path>` in its prompt, in a skill's arguments or in a subagent's prompt is not replaced by what the file or folder holds.
2. Given a sandbox is due, then the runner first reads the `sbx` settings `browser.enabled` and `ssh.agentForwardingEnabled`. Unless both are `false`, also when one cannot be read, it makes no sandbox, stores nothing and names the commands that close them.
3. Given the allow rules of a sandbox, then any part of them that the check does not know stops the session.
4. As before: a session with skills still gets its skills, `CLAUDE.md` and `AGENTS.md`.
5. As before: a sandbox whose only allow rule is `localhost:<port>` is used.

**Facts checked** (Claude Code 2.1.358, real program against a local mock server, 2 Jan 2027):

- Without a switch, the content of an `@` file outside the folder is sent, also from a skill's arguments. A subagent's prompt did not do it.
- `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1` alone stops it, and skills, `CLAUDE.md` and `AGENTS.md` stay. It needs 2.1.299 or later (Claude Code's documentation); the README already asks for 2.1.319.
- `CLAUDE_CODE_DISABLE_ATTACHMENTS=1` stops it too, but also takes the list of skills away from a session with skills, and reminders, such as the one of the todo tool, from every session.
- From Docker's documentation, only seen through a web search (the site is not reachable from here), not tried: both settings are `true` by default; `sbx settings get <key>` prints only the value in force; `sbx settings set <key> <value>`; `sbx daemon restart`, which the SSH setting needs. The JSON of `sbx policy ls` is not documented, and no real output is on record here.

**Design:**

- `ClaudeCommand.TurnOffExtras` sets `CLAUDE_CODE_DISABLE_FILE_MENTIONS` for every session. Not chosen: `CLAUDE_CODE_DISABLE_ATTACHMENTS`, since a run with skills would then not see its skills, and one without would be prompted differently.
- `SandboxSettings` reads both settings with the plain `sbx settings get`, whose output is documented, not `--json`, whose fields are not. `DockerSandbox` asks it after the daemon check and before it makes a sandbox, each time, since a setting can change during a call. `template/prepare.cs`, which runs the install scripts of packages in a sandbox of its own, asks it too. Only the exact answer `false` passes.
- `AllowRules` reads the JSON of `sbx policy ls`: lists, the containers `policies` and `rules`, and rules. A rule needs `resources`, a list of at least one text. Properties that only describe a rule (ids, names, type, decision, source, status, actions, protocols, what it applies to, dates) are passed over when their value is a plain value or a list of plain values. Everything else counts as not understood, is named in the message and stops the session. If the real output has another harmless property, the first run stops and names it; the PR has a step for the owner that shows this before the run.
- Filesystem rules are not read, as before: they say which folders may be shared, and the runner shares one.

**Slices:** one pull request.

**Files** (under `tools/model-bench/`): `ModelBench/Sessions/ClaudeCommand.cs`; `ModelBench/Sandbox/SandboxSettings.cs` (new), `AllowRules.cs` (new), `SandboxChecks.cs`, `DockerSandbox.cs`; `template/prepare.cs`; `README.md`.

**Existing tests:** `ClaudeCommandTests`, `ClaudeCodeLaunchTests`, `SkilledLocalSessionsTests`, `SandboxChecksTests`, `DockerSandboxTests`, `LocalCommandLineTests`, `TemplateTests`; `Mocks/MockSandbox.cs` answers `settings get`, and its `FormatRules` writes an empty `rules` list when there are no resources.

**Steps** (each test seen failing first):

- [x] Test `Assert_a_session_replaces_no_file_mention_with_the_file`, for each `SkillSet`: `CLAUDE_CODE_DISABLE_FILE_MENTIONS` is `1`. Code.
- [x] Test `Assert_an_open_or_unreadable_setting_stops_before_a_sandbox_is_made`: each setting `true`, empty or another text; the message holds `sbx settings set <key> false` and `sbx daemon restart`; no `create` call. Test: a refused `settings get` does the same. Test: the template script stops before it makes its sandbox. Code.
- [x] Test `Assert_an_allow_rule_that_is_not_understood_loses_the_sandbox`, beside a good rule: empty, missing or single-text `resources`, a resource that is no text, an unknown property of a rule and of a policy, a bare text. Test `Assert_describing_parts_and_nested_policies_of_the_allowed_rule_are_understood`. An empty list of rules is understood as "no allow rule", so no rule at all still ends in "must be localhost:..., found:". Code.
- [x] README: the two settings and the restart as a set-up step before the template is prepared; what the runner does when they are open.
- [x] Probe: `ClaudeCommand.Build` for the judge and for a session with skills, real `claude`, mock server; the marker file's content is not in the requests, and it is when the switch is taken out.
