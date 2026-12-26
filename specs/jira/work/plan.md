# Jira Script Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build `tools/jira/Jira.cs`, a script that searches, moves and comments Jira tickets with about one line of output each.

**Architecture:** One file with two types. `Jira` reads the arguments and settings, runs the command and prints its lines. `JiraSite` sends the requests, finds out whether the login works and turns every failure into one `ProblemException` with an exit code. The tests run the real script against a mock server on this computer, which plays Jira and, for `CONNECT`, a proxy.

**Tech Stack:** .NET 10 one-file program, `HttpClient`, `System.Text.Json`, xunit.v3. No new dependency.

**Spec:** `specs/jira/spec.md`

## Global Constraints

- One file `tools/jira/Jira.cs`, at most 300 code lines, own `packages.lock.json` (same content as `tools/pr-status/packages.lock.json`).
- REST version 3. Exit codes: 0 done, 1 Jira or the network said no, 2 wrong usage or settings.
- The token, the login and the address of the proxy (it can hold a password) are never printed. No site name in the repository: tests use `menu.example`.
- No `var`. No answer within 30 seconds is a failure.
- All output goes through one place that drops control characters, on standard output like the other tools.

## Review Focus

1. A search that finds nothing because the login is wrong: says login, not "nothing found". Task 1.
2. `HTTPS_PROXY` with a password in it and a proxy that fails: the password is not printed. Task 1.
3. A network proxy set while the site is `http` on this computer: the login does not go through that proxy. Task 1.
4. A status that two transitions lead to, or one that asks for a field: the first is taken, Jira's message is shown. Task 2.
5. A comment file that is not UTF-8 (saved by an old Windows editor): refused, not posted with broken letters. Task 3.

## File Structure

| File | Job |
|---|---|
| `tools/jira/Jira.cs` | The script |
| `tools/jira/packages.lock.json` | Locked analyzers |
| `tests/Starter.Tests/MockServer.cs` | Answers HTTP requests on a free port and records them |
| `tests/Starter.Tests/JiraScript.cs` | Builds the script once, runs it with given settings |
| `tests/Starter.Tests/JiraSettingsTests.cs` | Criteria 4, 5, 8 |
| `tests/Starter.Tests/JiraSearchTests.cs` | Criteria 1, 6, 7 |
| `tests/Starter.Tests/JiraProblemTests.cs` | Criteria 4 (redirect), 9, 10 |
| `tests/Starter.Tests/JiraMoveTests.cs` | Criteria 2, 6, 8 |
| `tests/Starter.Tests/JiraCommentTests.cs` | Criteria 3, 6, 8 |

---

### Task 1: Search, settings, login and problems

Branch `claude/sfgr-282-jira-script`, pull request onto main.

**Files:** create the script, its lock file, `MockServer.cs`, `JiraScript.cs`, `JiraSettingsTests.cs`, `JiraSearchTests.cs`, `JiraProblemTests.cs`; modify `specs/jira/spec.md` (boxes).

**Interfaces, produced:**

- `internal sealed class MockServer : IDisposable`: `void Start()`, `string Address` (`http://127.0.0.1:<port>`), `IReadOnlyList<ReceivedRequest> Requests`, `void Answer(string request, int status, string body, string? location = null)` where `request` is method and target such as `GET /rest/api/3/myself`, `void KeepSilentOn(string request)`. A request without an answer gets 404. `record ReceivedRequest(string Line, string? Authorization, string Body)`.
- `internal sealed record JiraSettings(string? Site, string? Email = null, string? Token = null, string? Proxy = null)`; `static ProgramRun JiraScript.Run(JiraSettings settings, params string[] arguments)`. It builds once per test run with `dotnet build`, then uses `dotnet run --no-build`, so that test classes can run side by side and the mock proxy never sees NuGet. It sets or removes the three variables and all proxy variables.
- In `Jira.cs`: `private static Task<IReadOnlyList<string>> RunAsync(string[] arguments)`, one arm per command; `private static JiraSite Connect()`; `JiraSite.GetAsync<T>(string path)`, `JiraSite.ThrowIfLoginIsRefusedAsync()`; `ProblemException(ExitCode exitCode, string message)`; `enum ExitCode { Done = 0, Refused = 1, WrongUsage = 2 }`.

**Texts:**

| When | Line | Exit |
|---|---|---|
| An issue | `ABC-12 [In Progress] Add soup` | 0 |
| `nextPageToken` is there | `There are more: narrow the search.` | 0 |
| Nothing found | `No issue found.` | 0 |
| Wrong usage | `Wrong command or arguments. Usage: search <jql>` (later tasks add theirs) | 2 |
| No address | `JIRA_SITE_URL is missing.` | 2 |
| Wrong address | `JIRA_SITE_URL is not an https address.` | 2 |
| One of the two | `JIRA_EMAIL is missing.` or `JIRA_API_TOKEN is missing.` | 2 |
| 401 | `The login for <host> is missing or refused.` | 1 |
| Error answer | `Jira answered 400: <messages>` or `Jira answered 500.` | 1 |
| Not understood | `Jira's answer cannot be understood.` | 1 |
| Timeout | `No answer from <host> within 30 seconds.` | 1 |
| Proxy 403 | `The network does not allow <host>: save a network secret for it.` | 1 |
| Other proxy failure | `The proxy did not connect to <host>.` with ` It answered 502.` if it answered | 1 |
| No connection | `Cannot reach <host>: <reason>` | 1 |

An empty variable counts as missing. Messages come from `errorMessages`, `errors` (values) and `message` of the answer, joined with a space.

- [ ] **Step 1: Write the failing tests**
  - Settings: no address, `http://menu.example`, `menu.example`: exit 2, the line above. Only e-mail, only token: exit 2 and no request. Both: every request has `Basic ` and base64 of `cook@menu.example:<token>`. Neither: no `Authorization`. Address with the path `/ex/jira/kitchen`, with and without `/` at its end: request line `GET /ex/jira/kitchen/rest/api/3/search/jql?...`. No argument, unknown command, missing and extra argument: exit 2, one line, no request. An `http` site on this computer with a mock proxy in `HTTP_PROXY`: the proxy gets no request.
  - Search: two issues in Jira's order; the query is escaped (`project = ABC AND text ~ "a&b"`), `maxResults=50` and `fields=summary,status`; with `nextPageToken` the extra line; nothing found with `myself` 200; nothing found with `myself` 401; 400 with `myself` 401; 401 at once; control characters (escape, line break) in the summary are gone.
  - Problems: 400 with `errorMessages`, `errors`, `message`: its text; 500 with HTML; 200 with HTML, with `{}` and with `issues` null: not understood; 302 with a location: exit 1, only one request, the target is not asked; closed port: cannot reach; silent server: the 30 second line; proxy 403 and 502 with the password `pepper` in its address: the lines above without `pepper`. No output of any failing run with a login holds the token or its base64.
- [ ] **Step 2: Run `dotnet test`**: they fail, the script does not exist.
- [ ] **Step 3: Implement the script.** Answers become records through `JsonSerializer` with `RespectNullableAnnotations` and `RespectRequiredConstructorParameters`, so that a wrong shape is a `JsonException`. `HttpClient` without redirects, without a proxy for a site on this computer. After an empty search and after 400 to 499 except 401: `GET rest/api/3/myself`; 401 there is the login line, anything else is ignored.
- [ ] **Step 4: Run `sh .githooks/check`**: passes.
- [ ] **Step 5: Run once against a host the cloud network refuses**: the "network does not allow" line.
- [ ] **Step 6: Tick criteria 1, 4, 5, 7, 9 and 10 (6 and 8 wait for the other commands), commit** `SFGR-282: Search Jira with a script`.

### Task 2: Move

Branch `claude/sfgr-282-jira-move`, stacked on task 1.

**Files:** modify `Jira.cs`, the spec; create `JiraMoveTests.cs`.

**Interfaces:** consumes `JiraSite`, `JiraScript`, `MockServer`. Produces `JiraSite.PostAsync(string path, object body)` returning the answer's body as `byte[]`, `private static string ReadKey(string entered)` (`^[A-Z][A-Z0-9_]*-[0-9]+\z`, ASCII digits only).

**Texts:** `ABC-12 In Progress -> Done`; `ABC-12 is already in Done.`; `ABC-12 cannot go from In Progress to Eaten. It can go to: Done, Human Review` (each name once; `nothing` if there is none), exit 1; `abc-12 is not an issue key like ABC-12.`, exit 2.

- [ ] **Step 1: Write the failing tests**: moves with another case and posts `{"transition":{"id":"31"}}`; two transitions to one status: the first; already there, in another case: no POST, exit 0; unknown status: the list, no POST, exit 1; Jira refuses the POST with `errors`: its message, exit 1; GET 404 with `myself` 401, and POST 401: login line; keys `abc-12`, `ABC-`, `ABC-1/../2`, `ABC-12\n`: exit 2, no request; missing and extra argument: exit 2.
- [ ] **Step 2: Run `dotnet test`**: they fail with the usage line.
- [ ] **Step 3: Implement `MoveAsync(string key, string status)`.**
- [ ] **Step 4: Run `sh .githooks/check`**: passes.
- [ ] **Step 5: Tick criterion 2, commit** `SFGR-282: Move a ticket with the script`.

### Task 3: Comment

Branch `claude/sfgr-282-jira-comment`, stacked on task 2, because both change the same lines of the script.

**Files:** modify `Jira.cs`, the spec; create `JiraCommentTests.cs`.

**Interfaces:** consumes `PostAsync`, `ReadKey`. Produces `CommentAsync(string key, string file)`.

**Texts:** `ABC-12 comment added.`; `Cannot read <file>: <reason>`, `<file> holds no text.`, both exit 2.

- [ ] **Step 1: Write the failing tests**: the posted body as whole JSON for a text with an empty line, a line of spaces, leading spaces, umlauts, an emoji and Windows line ends; the address theory below; a byte order mark at the start is not posted; missing file, folder, empty file, only a byte order mark, only white space, not UTF-8, a byte order mark and then a wrong byte: exit 2, no request; 404 with `myself` 401: login line; 200 with HTML: not understood; missing and extra argument: exit 2.

| Text | Link |
|---|---|
| `See https://menu.example/soup.` | `https://menu.example/soup` |
| `(https://menu.example/soup)` | `https://menu.example/soup` |
| `https://menu.example/soup_(hot)` | all of it |
| `<http://menu.example/a>` | `http://menu.example/a` |
| `"https://menu.example/a?b=1&c=2#d"` | `https://menu.example/a?b=1&c=2#d` |
| `https://menu.example/a).,;:!?'` | `https://menu.example/a` |
| `https://...` | none |

- [ ] **Step 2: Run `dotnet test`**: they fail with the usage line.
- [ ] **Step 3: Implement.** Pattern `https?://[^\s<>"]+`, then cut from the end while the last character is one of `.,;:!?'` or a `)`, `]`, `}` that occurs more often than its opening one. What `Uri.TryCreate` refuses stays text. The file is read with `File.ReadAllLines` and `new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true)`: it drops the byte order mark, and throws on wrong bytes also after one (with `false` first it would not). The answer must hold the comment's `id`.
- [ ] **Step 4: Run `sh .githooks/check`**: passes.
- [ ] **Step 5: Tick criteria 3, 6 and 8, commit** `SFGR-282: Comment a ticket with the script`.

### Task 4: Skill and wiki

Branch `claude/sfgr-282-jira-docs`, stacked on task 3: it describes the three commands.

**Files:** modify `.claude/skills/handling-tickets/SKILL.md` ("Writing to the tracker"), `docs/wiki/setup.md`, `specs/jira/spec.md`; and, only if they say otherwise, `.claude/skills/coordinating-subagents/SKILL.md` and `.claude/agents/ticket-keeper.md`.

- [ ] **Step 1: Skill.** Where `JIRA_SITE_URL` is set: search, move and comment with `dotnet run tools/jira/Jira.cs -- <command>`, several in one shell call; they do not count as tracker calls. The three commands with one line each.
- [ ] **Step 2: Compare criterion 11 with** `grep -rniE "tracker call|3 calls|jira" .claude AGENTS.md`: two rows in coordinating-subagents ("up to 3 commands or tracker calls", "more than 3 calls") point to handling-tickets or do not contradict it. Change them only if they do.
- [ ] **Step 3: Wiki**, section "Jira script (optional)" in setup.md: cloud session and PC as criterion 12 says, no site name, the token only in the form or the PC's environment, a link to the spec.
- [ ] **Step 4: Run `sh .githooks/check`**: passes, no broken link.
- [ ] **Step 5: Finalize the spec** (phase 8): Description and Acceptance criteria only, 11 and 12 ticked, 13 and 14 open. Commit `SFGR-282: Say when to use the Jira script and how to log in`.

### Task 5: Real site (not in this session)

The coordinating session starts it after task 4, when the owner gives a login. No code. Criteria 13 and 14 stay open until then, and the pull request of task 4 says so and repeats these steps.

- [ ] **Step 1: Cloud session:** ask for the network secret with `request_credential` (host of the site, type `basic`), set `JIRA_SITE_URL`.
- [ ] **Step 2: Run search, move and comment** on a test ticket. Put the size of each output next to the size of the connector's answer for the same job into the pull request.
- [ ] **Step 3: Try a token with scopes** (`read:jira-work`, `write:jira-work`, `read:jira-user`) with `JIRA_SITE_URL=https://api.atlassian.com/ex/jira/<cloud id>`. Only if it works, the wiki recommends it.
- [ ] **Step 4: PC:** the owner sets the three variables and runs the three commands.
- [ ] **Step 5: Tick 13 and 14** on that evidence only.
