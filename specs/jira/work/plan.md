# Jira script: read, create, edit - Implementation Plan

> **For agentic workers:** implement as spec-driven-development phases 5 to 9 say. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `tools/jira/Jira.cs` reads, creates and edits issues, so no tracker connector is needed for that.

**Architecture:** One document model for Atlassian's format, used both ways: `JiraMarkup` turns text into it, `JiraText` turns it into text, `JiraRoundTrip` compares the two. The commands reuse `JiraSite` and its refusal handling unchanged.

**Tech Stack:** C# file-based program (.NET 10), `System.Text.Json`, xunit v3, `MockServer` of `tests/Starter.Tests`.

**Spec:** `specs/jira/spec.md`, criteria 7, 11, 15 to 22; 13 is the user's to check (step 8).

## Global Constraints
- A file has at most 300 lines of code, a method 30, a line 120; complexity at most 10; braces always; no `var`.
- Exit codes: 0 done, 1 refused, 2 wrong usage or bad input; with 2 nothing is sent.
- Tests never reach the real Jira: `MockServer` only. A test double is a "mock". Test data is about food.
- Every new `.cs` file is listed in `tools/jira/Directory.Build.targets`; `#:property ToolHash=` in `Jira.cs` is what `SharedCodeHashTests` asks for.

## Review Focus
- A `null` inside a document's `content` from Jira: "Jira's answer cannot be understood.", not a crash (criterion 9).
- A current paragraph that is just ```` ``` ````: `edit` refuses (criterion 21), no crash and no exit 2.
- A ticket file with a byte order mark and Windows line endings: `Summary:` is still found (criterion 19).
- An issue with no assignee, description or comments (criterion 15).
- A code block that itself holds a ```` ``` ```` line: `read` prints a longer fence (criterion 17).

---

### Task 1: the three commands, the skill and the pages

**Files:**
- Create: `tools/jira/AdfNode.cs`, `JiraInline.cs`, `MarkupLine.cs`, `JiraMarkup.cs`, `JiraText.cs`, `JiraRoundTrip.cs`, `TicketFile.cs`, `NewIssue.cs`, `JiraIssues.cs`
- Modify: `tools/jira/Jira.cs`, `tools/jira/Directory.Build.targets`, `.claude/skills/handling-tickets/SKILL.md`, `docs/wiki/setup.md`, `docs/wiki/specs.md`, `specs/jira/spec.md`, `docs/wiki/architecture.md`, `tests/Starter.Tests/JiraCommentTests.cs`
- Test: `tests/Starter.Tests/JiraReadTests.cs`, `JiraCreateTests.cs`, `JiraEditTests.cs`, `JiraJson.cs` (the JSON builders and `AssertSameJson` that several test classes use, moved from `JiraCommentTests`)

**Interfaces (all `internal`, namespace `Tools`; the first type of each file has the file's name, rule MA0048):**
- `AdfNode.cs`: `[method: JsonConstructor] readonly record struct AdfNode(string Type, string? Text = null, IReadOnlyList<AdfNode>? Content = null, IReadOnlyList<AdfMark>? Marks = null, AdfAttributes? Attrs = null, int? Version = null)`; `readonly record struct AdfMark(string Type, AdfAttributes? Attrs = null)` (structs, so a `null` in a list is unreadable); `record AdfAttributes(int? Level, int? Order, string? Language, string? LocalId, string? State, string? Url, string? Text, string? ShortName, string? Timestamp, string? Href)`, all optional; `static class NodeType` with the node and mark type names, each once.
- `JiraInline.cs`: `static List<AdfNode> SplitAddresses(string line)` (the comment's links: `SplitIntoTextParts`, `CutEnd`, `EndsOutsideAddress`, `Address()` moved from `Jira.cs`); `static List<AdfNode> SplitMarkup(string line)` (code, `[text](address)`, bare address); `static List<AdfNode> MergeRuns(IEnumerable<AdfNode> nodes)` (keeps only `code` and `link` marks, joins neighbouring text nodes with equal marks, drops empty ones).
- `MarkupLine.cs`: `abstract record MarkupLine(int Indent)` with `FenceLine(Indent, int Ticks, string Language)`, `HeadingLine(Indent, int Level, string Text)`, `ItemLine(Indent, ListKind Kind, int Number, bool IsTicked, string Text)`, `TextLine(Indent, string Text)`; `static MarkupLine Read(string line)`; `enum ListKind { Bullet, Numbered, Checkbox }`.
- `JiraMarkup.cs`: `static bool TryParse(IReadOnlyList<string> lines, [NotNullWhen(true)] out AdfNode? document)`, false only for a code block without its end. Recursive descent with a cursor: `ReadBlocks(int outerIndent)` reads blocks indented further than `outerIndent` and, below an item, stops at a heading. `localId`s are `list-N` / `task-N`.
- `JiraText.cs`: `static IReadOnlyList<string> Render(IEnumerable<AdfNode> blocks)`; `static string RemoveUnprintable(string line)` (keeps tab and U+200D; moved from `Jira.cs`).
- `JiraRoundTrip.cs`: `static string? FindFirstLineLost(AdfNode description)`. A list of blocks survives when `TryParse` of its printed, cleaned lines gives the same plain form (serialized) as the blocks. The plain form is one private `Normalize(AdfNode)` applied to both sides, in this order. First `inlineCard` becomes a text of its `url` with a link mark, `emoji` a text of its `text` or `shortName`, and `blockCard` a paragraph with that link. Then node attributes are reduced to `level`, `order` (1 as absent), `language` (empty as absent) and `state`, so every `localId` and any other node attribute goes, and attributes left with nothing count as absent; a `link` mark keeps its `href`. Absent `content` and empty `content` are alike. In paragraphs, headings and task items the runs then go through `MergeRuns`, a bare address outside code and links gets its link mark (`SplitAddresses`), `MergeRuns` again, the first and the last text are trimmed, and empty text nodes are dropped. Only then are empty paragraphs dropped. When the whole does not, the answer is the first printed line of the last block of the shortest prefix that does not.
- `TicketFile.cs`: `record TicketFile(string? Summary, AdfNode? Description)`; `static TicketFile Read(string file)`; `static string[] ReadAllLines(string file)` (the error handling of today's `ReadLines`, which the comment command keeps using).
- `NewIssue.cs`: `record NewIssue(string Project, IssueType Type, string Summary, AdfNode Description, IssueOptions Options)`; `record IssueOptions(string? Parent = null, string? Label = null)`; `static NewIssue Read(string project, string type, string file, IReadOnlyList<string> options)`; `enum IssueType { Story, Bug, Epic }`.
- `JiraIssues.cs`: `ReadAsync(Func<JiraSite> connect, string key)`, `CreateAsync(Func<JiraSite> connect, NewIssue issue)`, `EditAsync(Func<JiraSite> connect, string key, TicketFile ticket)`, each `Task<IReadOnlyList<string>>`.
- `Jira.cs`: `RunAsync` hands unknown arguments to `RunIssueCommandAsync`, which throws the usage problem; `ReadKey` becomes `internal`. Arguments and files are read before `connect` is called.

- [ ] **Step 1: Failing tests, `JiraReadTests`**
  - `Assert_an_issue_is_printed_with_its_fields_description_and_comments`: exact output, `ABC-12 Story [In Progress]\nAssignee: Lena Stove\nSummary: Make soup\nDescription:\n  ## Story\n  ...\nComments:\n--- Lena Stove, 2026-01-02T10:00:00.000+0100\n  first\n--- ...`; comments arrive newest first and are printed oldest first.
  - `Assert_an_issue_with_nothing_set_says_nobody_and_none`; `Assert_older_comments_left_out_are_counted` (`total` 130, 2 sent: `128 older comments are not shown.`); `Assert_other_content_is_shown_by_its_text_address_or_type` (mention, emoji, status, date, inlineCard, hardBreak, table, media); `Assert_tabs_and_joiners_are_printed_and_other_invisible_characters_are_not`; `Assert_a_null_inside_a_document_cannot_be_understood`; `Assert_a_missing_issue_shows_jiras_message`; `Assert_a_refused_login_is_the_reason`; `Assert_wrong_usage_of_read_sends_nothing` (no key, `abc-1`, an extra argument).
- [ ] **Step 2: Failing tests, `JiraCreateTests`**
  - `Assert_a_story_is_created_from_the_file_and_its_key_printed`: one `POST /rest/api/3/issue`, output `ABC-13 created.\n`, body compared as JSON with every kind of block of criterion 16.
  - `Assert_the_parent_and_the_label_are_sent_in_either_order`; `Assert_bad_input_says_why_and_sends_nothing` (theory: project `abc`, type `Task`, `--parent x`, `--label ""`, unknown or repeated option, missing file, `Summary:` empty, no summary, no description, open fence, empty file): exit 2, `Assert.Empty(Requests)`; `Assert_a_refusal_by_jira_shows_its_message`. The theory also has: a missing file argument, a file that is not UTF-8. `Assert_a_file_with_a_byte_order_mark_and_windows_line_ends_is_read` (non-ASCII summary); `Assert_a_later_summary_line_stays_in_the_description`; `Assert_a_type_in_any_letter_case_is_sent_as_jira_names_it` (`bug` sends `Bug`).
  - `Assert_each_line_is_written_as_the_format_says` (theory, a line and its expected nodes): indented heading under an item, text under a checkbox, `[note](see below)`, `mailto:`, address with `(x)`, `1) ` starting at 3, fence with language and indented lines.
- [ ] **Step 3: Failing tests, `JiraEditTests`**
  - `Assert_a_summary_alone_is_changed_without_reading_the_issue`, `Assert_a_description_alone_is_changed`, `Assert_both_are_changed_in_one_request` (body and line).
  - `Assert_what_read_prints_is_written_back_as_the_same_document`: answer `read` with a document of every supported block (nested lists, code with a ```` ``` ```` line, code first in an item, links, code links), save the indented description from the output to a file with `Summary:`-less content, `edit` it, compare the sent `description` with the original apart from `localId`.
  - `Assert_accepted_losses_do_not_stop_an_edit` (bold, colour, empty paragraph, trailing space, smart link, emoji, unlinked address, `localId` on paragraph and heading, a bare address partly in bold, a paragraph of white space only, a space before code at the start of a paragraph, a numbered list with `order` 1, a code block with an empty language, an issue with no description); `Assert_a_description_that_would_not_come_back_is_kept` (theory: table, media, mention, hardBreak, paragraph `- x`, paragraph ```` ``` ````, two bullet lists in a row, a zero width space, a link whose address does not come back: `[note](see below)` from a `link` mark with the address `ftp://menu.example`): exit 1, no `PUT`, the line `ABC-12's description cannot be written back unchanged, from "<line>" on: change it in Jira or with the tracker's own tools.`
  - `Assert_a_bad_file_sends_nothing`; `Assert_wrong_usage_of_edit_sends_nothing`; `Assert_a_refused_login_or_a_missing_issue_is_the_reason` (no `PUT`).
- [ ] **Step 4: Run** `dotnet test -c Release --filter-class "Starter.Tests.Jira*"`: the new tests fail with the usage line.
- [ ] **Step 5: Implement** the files above; update `Directory.Build.targets`, the usage line and `ToolHash`.
- [ ] **Step 6: Run** the same command: PASS.
- [ ] **Step 7: Skill and pages** (criterion 11): handling-tickets "Writing to the tracker" names `read`, `create` (with `--parent` and `--label`) and `edit`, gives the ticket file format, keeps the HTML note for the tracker's own tools on a PC, and "How to test" says to read, add and `edit`; `docs/wiki/setup.md` and `specs.md` name all commands; `architecture.md` no longer names `JiraSite.cs` as the only further file.
- [ ] **Step 8: Criterion 13 stays open.** It needs a cloud session with `JIRA_SITE_URL` and the network secret, and writes to the real Jira, which this work must not do. The pull request lists it as waiting for the user, output sizes included.
- [ ] **Step 9: Commit** `SFGR-536: Jira script reads, creates and edits issues`
