# The low safety findings of the model benchmark

A plan of its own for a fix (writing-plans). It goes with its pull request.

## Description
Three places give a local model, or a program from outside, more than it needs: the runner's git settings lie in the folder a sandbox can write, the install scripts of the wrappers see the whole repository, and Ollama's parsers get images and tool schemas as the model chose them. The fix holds criteria 23 and 25, which stay as they are.

## Scope
- In: the three findings, and the same mistake elsewhere in `tools/model-bench`.
- Out, because pull request 337 is open and its files must not change: the judge, `README.md`, and a rule for port 11500 that ends with its session.
- Assumption: a local session keeps its git settings. Only the sandbox's shared folder can carry them in, so the session gets a copy of its own there, which the runner never reads.
- Assumption: an image is replaced by a note, not refused. A refused request would stay refused for the rest of the session, as the image is in its history. Three of the six wrappers sent one when a model read a picture.
- Assumption: no wrapper needs the `tool_search` tool of the Responses API: it goes with servers of tools, which no launch sets up.

## Acceptance criteria
- [ ] 1. Given a run's folder, when the runner writes its git settings, then they lie outside that folder.
- [ ] 2. Given a run's folder is removed, or emptied after a stopped run, then its git settings are removed too.
- [ ] 3. Given a local session, then git inside works with the bench's settings, from a copy the runner does not read.
- [ ] 4. Given a local session changed its copy, when it is resumed, then it gets the settings anew.
- [ ] 5. Given the template is prepared, then its sandbox sees only `package.json` and `package-lock.json` of the wrappers, the build rules, the project, and the folders under `tools/` that a run's copy holds.
- [ ] 6. Given the template is prepared, then its sandbox cannot reach port 11500.
- [ ] 7. Given the install scripts of the wrappers have run, then the script on the computer reads nothing in the folder they could write.
- [ ] 8. Given a request with an image or a file, in a tool's result too, then Ollama gets a note in its place.
- [ ] 9. Given a part of a conversation with fields the proxy does not know, also a known name in another case, then Ollama does not get them.
- [ ] 10. Given a tool whose schema has more than 16,384 characters or 16 levels, then Ollama does not get that tool, and gets the others.
- [ ] 11. Given a request with more than 64 tools, those inside a group counted, and each group as one more, then Ollama gets no tool past the 64th.
- [ ] 12. Given a group of tools inside another group, then Ollama does not get the inner group.
- [ ] 13. Given a request with a tool of the type `tool_search`, whatever its name, or a conversation that brings tools along, then Ollama does not get them.
- [ ] 14. Given a request that asks for an answer in a format, then Ollama does not get the format.
- [ ] 15. As before: text, tool calls, their results, thinking and the wrappers' tools reach Ollama unchanged.
- [ ] 16. As before: a build in the sandbox and in bubblewrap gets the bench's git settings.

## Plan

### Design
- **Git settings.** `Git.CreateBenchEnvironment(work)` keeps its signature, which files of 337 call. It writes into a folder beside `work`, named by `TemporaryFolder.LocatePrivate(path)` and deleted by `Dispose` and `Empty`. `BubblewrapCommand` shares the two files read-only by their new path. `SessionGitSettings.HandIn` writes the copy to `runner/git-settings` in the session's home after `launch.Prepare`, with `HomeFolder.WriteNew`, which follows no link. Variables (`GIT_CONFIG_KEY_0`) were not chosen: a program can hide variables named `KEY` from its shell, and git then fails.
- **Template.** `TemplateFiles` lists the paths and exports them with `git archive HEAD -- <paths>`. Of `SkillCopy.Paths` only the entries under `tools/` go in, so the template restores what a copy holds. `prepare.cs` lists the projects and scripts before the install scripts run, and makes its sandbox with `--deny-network localhost:11500`, as a build's sandbox is made.
- **Conversation.** `Conversation.Keep` rebuilds `messages`, `system` and `input` from the table below. Read from Ollama 0.40.26: field names count whatever their case, so a text part could carry an image. A part of an unknown type passes with its type only, so that Ollama still refuses or skips it.
- **Tools.** Recorded from the six pinned wrappers: at most 21 tools, schemas of at most 2,150 characters and 9 levels. Limits: 64 tools in all, 16,384 characters, 16 levels.
- **Format.** `text` is no longer passed on: Ollama reads only an answer format from it, and no wrapper sends one.

| Type | Fields that pass |
|---|---|
| none, or `message` | `type`, `id`, `role`, `content` |
| `text`, `input_text`, `output_text`, `summary_text`, `reasoning_text` | `type`, `text` |
| `refusal` | `type`, `refusal` |
| `encrypted_content` | `type`, `encrypted_content` |
| `thinking` | `type`, `thinking`, `signature` |
| `tool_use` | `type`, `id`, `name`, `input` |
| `tool_result` | `type`, `tool_use_id`, `content`, `is_error` |
| `tool_reference` | `type`, `tool_name` |
| `function_call` | `type`, `id`, `call_id`, `name`, `namespace`, `arguments` |
| `custom_tool_call` | `type`, `id`, `call_id`, `name`, `namespace`, `input` |
| `function_call_output`, `custom_tool_call_output` | `type`, `id`, `call_id`, `name`, `namespace`, `output` |
| `reasoning` | `type`, `id`, `summary`, `content`, `encrypted_content` |
| `agent_message` | `type`, `id`, `author`, `recipient`, `content` |
| `image`, `document` | replaced by a `text` part with the note |
| `input_image`, `input_file` | replaced by an `input_text` part with the note |
| any other, `compaction` too: Ollama reads images and tools from its text | `type` |

`content`, `output` and `summary` are rebuilt the same way, at every level.

### Slices
1. Git settings outside the shared folder - tests: 1 to 4, 16
2. Template export and port - tests: 5 to 7
3. Conversation, tools, format - tests: 8 to 15

### Files
- `Copies/Git.cs`, `Copies/TemporaryFolder.cs`, `Sessions/Wrappers/SessionGitSettings.cs` (new), `Sessions/Wrappers/LocalSessions.cs`; existing tests: `WorkspaceTests`, `BubblewrapBuildHostTests`, `SandboxBuildHostTests`, `LocalSessionsTests`, `HomeFolderTests`, `TemporaryFolderTests`
- `Sandbox/TemplateFiles.cs` (new), `template/prepare.cs`; existing tests: `TemplateTests`
- `Local/Conversation.cs` (new), `Local/ProxyRules.cs`, `Local/ClientTools.cs`; existing tests: `ModelProxyFilterTests`, `ModelProxyRequestTests`, `ModelProxyUsageTests`, `RunRecordsTests` (names `tool_search`)
- `specs/model-bench/work/rules.md` (the settings files "beside the copy") and `work/plan.md` (`prepare.cs` "restores every `packages.lock.json` of the repository", the starter built in a sandbox without network, `GIT_CONFIG_GLOBAL` "a file in the work folder", what of the work folder bubblewrap shares): say what holds now

### Steps
- [ ] `GitSettingsTests`: the settings file is not inside the folder; it is gone after `Dispose` and after `Empty`; a local session's `GIT_CONFIG_GLOBAL` lies in its home and holds the same text; a changed copy is written anew for a resumed session. Then the code. Change the list in `Assert_beside_the_copy_only_the_git_settings_can_be_seen` to `copy` alone.
- [ ] `TemplateFilesTests`: of a repository with other files, only the listed ones are exported. `TemplateTests`: the `create` call holds `--deny-network localhost:11500`; a project that appears during the install step is not restored. Then the code. By hand: restore every exported project and script with an empty package folder.
- [ ] `ModelProxyConversationTests`: criteria 8, 9, 13, 14 and 15 on both APIs, 13 also with a `compaction` item that holds an image and a tool list, 15 with each row of the table that a wrapper sends and with the function Qwen names `tool_search`; `ModelProxyFilterTests`: criteria 10 to 12, with the last value that passes at each limit. Then the code. By hand: the six wrappers run through the proxy against the mock server, with a shell call and a picture, and what Ollama would get keeps its text, calls, results and tools.
- [ ] Look for the same mistake elsewhere, per finding: files of the runner in a folder a sandbox can write that it reads later; folders shared wider than needed; fields that reach Ollama unread. Fix what may be changed, name the rest in the pull request.
- [ ] Put the branch of 337 and this one together in a throwaway worktree and run the whole `ModelBench.Tests` project. Known already: `HandoffCopyTests.Assert_git_settings_a_local_writer_changed_are_not_read` of 337 needs the file in the shared folder. Whichever of the two comes second removes it, as its danger is gone.
- [ ] The pull request names that test, why the rule for port 11500 stays, and what the README gets after 337, and that stored results of local models and of bubblewrap count as outdated. The last line says that the judge was left.
