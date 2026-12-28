# Jira assign command Implementation Plan

> **BLOCKED (not started):** `tools/jira/Jira.cs` is at 299 lines as S104 counts them. A trial build with the planned code gave S104 "This file has 345 lines". Shortening existing code by about 45 lines, with no change in behaviour, is not realistic; the brief allows a second file only by stopping to report. Decision needed: see the report. Steps 1 to 8 below are the plan once that is decided.
>
> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `tools/jira/Jira.cs assign <key> <person>` assigns an issue to the one assignable user whose display name or account id matches, and refuses without changing anything when no user or more than one user matches.

**Architecture:** One more command in the existing single-file script. The person is looked up with Jira's assignable user search for the issue key: first by `query` (display name, exact match ignoring case), then, if no name matches, by `accountId` (exact). The issue is set with `PUT issue/<key>/assignee`. Helpers stay in `Jira.cs`; the tests drive the script against the existing local `MockServer`.

**Tech Stack:** C# 14 script run with `dotnet run tools/jira/Jira.cs`, xUnit tests in `tests/Starter.Tests`, `System.Net.Http`, `System.Text.Json`.

**Spec:** [specs/jira/spec.md](../spec.md), criterion 14 (commands 1 to 13 stay as they are, except the wording of 11 and 13). Jira parameters used: `query` and `accountId` on `user/assignable/search`, `issueKey`, `maxResults`; the docs site could not be reached from the session, so the parameter names come from third-party mirrors of the v2/v3 reference and are checked only by the user's real-site run (criterion 13).

## Global Constraints

- The script stays one file: `tools/jira/Jira.cs`. No second file, no `Directory.Build.targets`, no analyzer suppression.
- `Jira.cs` has at most 300 lines of code (S104, empty and comment lines not counted; `#:` directive lines are not counted by the analyzer). Currently 299. This is the blocker: the planned code needs about 345 lines.
- Lines at most 120 characters; a method at most 30 lines between its braces.
- No real Jira: tests use `MockServer` only.
- Exit codes: 0 done, 1 refused by Jira or by the data (unknown or ambiguous person), 2 wrong usage.

## Review Focus

- A display name shared by two users: refused, the line lists their account ids; nothing assigned.
- A name answer that is full (1000 users): refused as too many. Jira may also leave out a matching user; the pull request says so.
- No match on the name and a refused login (`[]` from both lookups, 401 from `myself`): the login reason only, as in criterion 6.
- An error answer to the account id lookup (for example for a typo): shown as in criterion 9.
- A name that is only a part of another user's display name ("Lena" for "Lena Stove"): refused, not assigned to the partial match.
- A display name in other letter case ("lena stove"): assigned to the user with the exact name.
- An account id that is not among the issue's assignable users: refused with Jira's own answer or the "no user" line; nothing assigned.
- Jira refuses the assignment (400 with `errors`): its message is shown, exit 1, no success line.
- An empty or white-space person: wrong usage, exit 2, nothing sent.
- A login that Jira refuses on the lookup: the login reason only (criterion 6).

## Task 1: `assign` command (the one slice of this change)

**Files:**
- Create: `tests/Starter.Tests/JiraAssignTests.cs`
- Modify: `tools/jira/Jira.cs`
- Already changed (no code): `specs/jira/spec.md`, `docs/wiki/setup.md`, `docs/wiki/specs.md`, `.claude/skills/handling-tickets/SKILL.md`

**Interfaces:**
- Consumes: `JiraSite.GetAsync<T>(path)`, `JiraSite.PostAsync<T>(path, body)`, `ReadKey`, `Connect()`, `ProblemException(ExitCode, message)`, `MostIssues`.
- Produces: `JiraSite.PutAsync<T>(path, body)` (same shape as `PostAsync`, method PUT); `RunAsync` arm `["assign", string key, string person] when person.Trim().Length > 0`; `record AssignableUser(string AccountId, string DisplayName)`.

Requests the lookups send (the mock answers by request line):
- by name: `GET /rest/api/3/user/assignable/search?issueKey=ABC-12&maxResults=1000&query=<escaped name>` (one request; a full answer of 1000 users is refused as too many to decide, and the line offers the account id)
- by account id: `GET /rest/api/3/user/assignable/search?issueKey=ABC-12&maxResults=1000&accountId=<escaped id>`
- assignment: `PUT /rest/api/3/issue/ABC-12/assignee` with body `{"accountId":"<id>"}`

Messages (one line each):
- assigned: `ABC-12 assigned to Lena Stove.`
- none: `No user can be assigned to ABC-12 as "<person>".` (exit 1)
- more than one: `"<person>" is the name of <n> users who can be assigned to ABC-12: account ids <id>, <id>. Give one of them instead.` (exit 1)
- too many: `Too many users match "<person>" for ABC-12 to decide: give the account id instead.` (exit 1)
- usage: the existing usage line with `| assign <key> <person>` added.

- [ ] **Step 1: Write the failing tests** in `tests/Starter.Tests/JiraAssignTests.cs`, one class in the style of `JiraMoveTests` (`MockServer`, `JiraScript.Run`, `Assert_` names). Cases: display name (theory: typed as "Lena Stove" and "lena stove", each with its own request line) assigns and prints the line; account id after an empty name lookup assigns; a name that is only part of a display name changes nothing; a name shared by two users changes nothing and lists both account ids; no match changes nothing; empty or white-space person (theory) gives usage, exit 2, no request; wrong key sends nothing; Jira's refusal of the PUT shows its message, exit 1; `assign ABC-12` alone shows the usage line naming `assign <key> <person>`. Also: (a) a full answer of 1000 users is refused and no PUT is sent, even when one of them matches; (b) an error answer to the `accountId` lookup is shown as Jira's answer, not as no match; (c) `[]` from both lookups and 401 from `myself` gives only the login reason; (d) an `accountId` answer whose user has another id assigns nothing.
- [ ] **Step 2: Run them and see them fail**: `dotnet test tests/Starter.Tests -c Release --filter "FullyQualifiedName~JiraAssignTests"`.
- [ ] **Step 3: Implement** the arm, `AssignAsync`, `FindAssignableAsync` (name lookup first, account id lookup only when no name matches), the record, `PutAsync`, and the usage text. Put each helper below the method that uses it; `AssignAsync` goes after `MoveAsync`.
- [ ] **Step 4: Shorten `Jira.cs`** until the analyzer accepts its line count: the build reports S104 with the count if it does not. Candidates, each with no change in behaviour: fold `PostAsync` and `PutAsync` into one body helper; fold the "more notes" line in `SearchAsync` into the return; drop single-use locals that only name a value once. Existing tests must pass unchanged.
- [ ] **Step 5: Run the tests**: the Jira tests, then the whole test project. Confirm the build has no warnings.
- [ ] **Step 6: Run the repo's check** (`sh .githooks/check`, with its output in a file; read only failing lines). Where a step cannot run here, say so in the final message.
- [ ] **Step 7: Finalize the spec** (phase 8): tick criterion 11 and 14 only after reading each proof; criterion 13 stays `[ ]` (user only). Delete `specs/jira/work/`.
- [ ] **Step 8: Pull request**: writing-pr-descriptions. The description says that Jira may leave out a matching user from its answer, so a namesake can be missed; criterion 13 (the real-site run and the sizes of output and connector answer) stays open for the user and is listed as waiting for them. Draft PR, assignee and reviewer as the brief says.
- [ ] **Step 9: Commit** `SFGR-501: The script assigns an issue to a person by name or account id`, with the trailers the session gives.
