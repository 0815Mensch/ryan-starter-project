# The low safety findings of the model benchmark

A plan of its own for a fix (writing-plans). It goes with its pull request.

## Description
Three places give a local model, or a program from outside, more than it needs: the runner's git settings lie in the folder a sandbox can write, the install scripts of the wrappers see the whole repository, and Ollama's parsers get images and tool schemas as the model chose them. The fix holds criteria 23 and 25, which stay as they are.

## Scope
- In: the three findings, and the same mistake elsewhere in `tools/model-bench`.
- Out, because pull request 337 is open and its files must not change: the judge, `README.md`, and a rule for port 11500 that ends with its session.
- Assumption: a local session keeps its git settings. Only the sandbox's shared folder can carry them in, so the session gets a copy of its own there, which the runner never reads.
- Assumption: an image is replaced by a note, not refused. A refused request would stay refused for the rest of the session, as the image is in its history.

## Acceptance criteria
- [ ] 1. Given a run's folder, when the runner writes its git settings, then they lie outside that folder.
- [ ] 2. Given a run's folder is removed, then its git settings are removed too.
- [ ] 3. Given a local session, then git inside works with the bench's settings, from a copy the runner does not read.
- [ ] 4. Given a local session changed its copy, when it is resumed, then it gets the settings anew.
- [ ] 5. Given the template is prepared, then the sandbox sees only the lock files of the wrappers, the build rules, the project and the scripts that a run's copy holds.
- [ ] 6. Given the template is prepared, then its sandbox cannot reach port 11500.
- [ ] 7. Given a request with an image or a file, in a tool's result too, then Ollama gets a note in its place.
- [ ] 8. Given a part of a conversation with fields the proxy does not know, also a known name in another case, then Ollama does not get them.
- [ ] 9. Given a tool whose schema is larger or deeper than any wrapper's, or more tools than any wrapper has, then Ollama does not get it.
- [ ] 10. Given a request that asks for an answer in a format, then Ollama does not get the format.
- [ ] 11. As before: text, tool calls, their results, thinking and the wrappers' tools reach Ollama unchanged.
- [ ] 12. As before: a build in the sandbox and in bubblewrap gets the bench's git settings.

## Plan

### Design
- **Git settings.** `Git.CreateBenchEnvironment(work)` keeps its signature, which files of 337 call. It writes into a folder beside `work`, named by `TemporaryFolder.LocatePrivate(path)` and deleted by `Dispose`. `BubblewrapCommand` shares the two files read-only by their new path. `SessionGitSettings.HandIn` writes the copy into the session's home after `launch.Prepare`, with `HomeFolder.WriteNew`, which follows no link. Variables (`GIT_CONFIG_KEY_0`) were not chosen: programs such as Codex can hide variables named `KEY` from their shell, and git then fails.
- **Template.** `TemplateFiles` lists the paths and exports them with `git archive HEAD -- <paths>`. The scripts come from `SkillCopy.Paths`, so the template restores what a copy holds. `prepare.cs` makes its sandbox with `--deny-network localhost:11500`, as a build's sandbox is made.
- **Conversation.** `Conversation.Keep` rebuilds `messages`, `system` and `input` from a table: type of the part, fields that pass. A part of an unknown type passes with its type only, so that Ollama still refuses or skips it. Read from Ollama 0.40.26: field names count whatever their case, so a text part could carry an image.
- **Tools.** Recorded from the six pinned wrappers against a local server: at most 21 tools, schemas of at most 2,150 characters and 9 levels. Limits: 64 tools in a list, 16,384 characters, 16 levels. A tool past them is left out.
- **Format.** `text` is no longer passed on: Ollama reads only an answer format from it, and no wrapper sends one.

### Slices
1. Git settings outside the shared folder - tests: 1 to 4, 12
2. Template export and port - tests: 5, 6
3. Conversation, tools, format - tests: 7 to 11

### Files
- `Copies/Git.cs`, `Copies/TemporaryFolder.cs`, `Sessions/Wrappers/SessionGitSettings.cs` (new), `Sessions/Wrappers/LocalSessions.cs`; existing tests: `WorkspaceTests`, `BubblewrapBuildHostTests`, `SandboxBuildHostTests`, `LocalSessionsTests`, `HomeFolderTests`
- `Sandbox/TemplateFiles.cs` (new), `template/prepare.cs`; existing tests: `TemplateTests`
- `Local/Conversation.cs` (new), `Local/ProxyRules.cs`, `Local/ClientTools.cs`; existing tests: `ModelProxyFilterTests`, `ModelProxyRequestTests`, `ModelProxyTests`

### Steps
- [ ] `GitSettingsTests`: the settings file is not inside the folder; it is gone after `Dispose`; a local session's `GIT_CONFIG_GLOBAL` lies in its home and holds the same text; a changed copy is written anew for a resumed session. Then the code. Change the list in `Assert_beside_the_copy_only_the_git_settings_can_be_seen` to `copy` alone.
- [ ] `TemplateFilesTests`: of a repository with other files, only the listed ones are exported. `TemplateTests`: the `create` call holds `--deny-network localhost:11500`. Then the code. By hand: restore every exported project and script with an empty package folder.
- [ ] `ModelProxyConversationTests`: criteria 7, 8, 10 and 11 on both APIs; `ModelProxyFilterTests`: criterion 9, with one tool at each limit that passes. Then the code. By hand: what the six wrappers sent keeps its text and tools.
- [ ] Merge 337 into a throwaway branch and run the classes both touch.
