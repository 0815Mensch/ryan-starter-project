# Jira script

## Description
A session that works with Jira through the connector pays for long answers. `dotnet run --project tools/jira -- <command>` does the five common jobs through Jira's REST API and prints a few lines.

## Scope
In: search, get, create, move to a status, comment. Jira Cloud.

Out: editing an issue, reading comments, links between issues, attachments, custom fields. The connector stays for those.

Assumptions: descriptions and comments are written as simple Markdown. It is one pull request, as asked; the slices are its commits.

## Commands

| Command | Prints |
|---|---|
| `search <jql> [--max <n>]` | one line per issue: key, status, summary |
| `get <key> [--full]` | key, type, status, summary; parent and labels; description |
| `create --project <key> --type <name> --summary <text> [--parent <key>] [--label <name>]... [--description <file>]` | the new key |
| `move <key> <status>` | old and new status |
| `comment <key> <file>` | that the comment was added |

## Acceptance criteria

### Commands
- [ ] 1. Given a search that finds issues, then each is one line with key, status and summary (cut at 80 characters). At most `--max` are printed (20 unless said, 1 to 100), and one more line says if there are more. A search that finds nothing says so.
- [ ] 2. Given `get`, then it prints key, type, status and summary, then parent and labels if there are any, then the description as Markdown: headings, lists, ticked and open check boxes, code blocks, table rows, and links with their address, also pasted link cards. Mentions, statuses and emoji print their text; anything else without text prints its kind in brackets. Without `--full` at most 30 description lines are printed, and one line says how many are left out.
- [ ] 3. Given `create`, then the issue has the given project, type, summary, parent, labels and description, and only its key is printed.
- [ ] 4. Given a description or comment file, then in Jira a line that starts with 1 to 6 `#` and a space is a heading, `- ` lines a list, `- [ ]` and `- [x]` lines open and ticked check boxes, lines between ``` marks a code block kept as written, and `[text](address)` or a bare `http` or `https` address a link (punctuation and brackets after a bare address are not part of it). Every other text arrives as written, none of it lost.
- [ ] 5. Given `move` with the name of a status the issue can go to (upper or lower case), then it moves and prints old and new status. An issue already there is left alone. Any other name prints the statuses it can go to, and changes nothing.
- [ ] 6. Given `comment`, then the file's text is added as a comment.

### Login and safety
- [ ] 7. Given `JIRA_EMAIL` and `JIRA_API_TOKEN`, then every request logs in with them. Given neither, then no login is sent, so that a network proxy can add it. Given only one, then it says which is missing and sends nothing.
- [ ] 8. Given `JIRA_SITE_URL`, then requests go below that address, a path in it included. Missing, or not `https` (`http` only for this computer), it says so, sends nothing and exits with 2, as for a half-set login. A redirect is not followed.
- [ ] 9. Given a login that Jira refuses or that is missing, then every command says so (exit 1) and never gives another reason instead, such as "nothing found", "no such issue" or a refused field.
- [ ] 10. The token and the login are never printed. Control characters in text from Jira are not printed.

### Problems
- [ ] 11. Given wrong usage (unknown command, missing or extra argument, a key that is not like `ABC-12`, a file that cannot be read or is empty), then it prints one line with the reason, sends nothing and exits with 2.
- [ ] 12. Given an answer from Jira that is an error, or cannot be understood, or no answer within 30 seconds, then it prints one line with the reason (Jira's own message where it has one) and exits with 1. Success exits with 0.
- [ ] 13. Given a host the network does not allow, then the one line names the host and says to save a network secret for it, and the exit code is 1.

### Use
- [ ] 14. The handling-tickets skill says to use the script for these five jobs where `JIRA_SITE_URL` is set, with descriptions in Markdown; its rule to send HTML holds for the connector only.
- [ ] 15. In a cloud session with the network secret saved, and on a PC with the two login variables, the five commands work against a real Jira site.

## Design

A small console project, `tools/jira/`: the build allows 300 code lines a file, too few for one script. It has one file per job (command line, requests, ADF writer, ADF reader), is part of `Starter.slnx` with its own `packages.lock.json`, and uses .NET's `HttpClient` and `System.Text.Json`, no other packages. REST v3:

| Command | Requests |
|---|---|
| search | `GET /rest/api/3/search/jql` with `jql`, `maxResults`, `fields`; there is more if the answer has `nextPageToken` |
| get | `GET /rest/api/3/issue/{key}` |
| create | `POST /rest/api/3/issue` |
| move | `GET` the issue and its `/transitions`, then `POST` the transition whose `to.name` matches |
| comment | `POST /rest/api/3/issue/{key}/comment` |

- Version 3 takes text as Atlassian Document Format (ADF), not Markdown. A small converter writes the elements of criterion 4; another reads ADF back for `get` (unknown elements: their text, without text their kind in brackets).
- Jira can answer a wrong token with 200 and an empty result; the header `X-Seraph-LoginReason: AUTHENTICATED_FAILED` then tells. Without any login, `search` finds nothing, `get` says 404, and a write may name a field or a permission. So on an empty search or any answer from 400 to 499 the script also asks `GET /rest/api/3/myself`. Only its 401 or that header counts as a login problem; otherwise the first answer is reported.
- One request per command (`move` three), one more only in the case above.
- Tests run the program against a mock Jira on this computer.

### Login in a cloud session

The session cannot reach the Jira host: the network refuses it. Set up once per environment:

1. The session asks for a network secret with `request_credential`: host `<site>.atlassian.net`, type `basic`. The user types the account's e-mail address as user name and an API token as password into the form, never into the chat.
2. The network proxy then allows the host and adds the `Authorization` header to requests to it. The session never sees the token. Every session of that environment can use it, other people's too if the environment is shared.
3. `JIRA_SITE_URL` is an ordinary variable of the environment. It reaches a session only after a restart or resume (the secret works within seconds); until then put it in front of the command. `JIRA_EMAIL` and `JIRA_API_TOKEN` stay unset, so the script sends no header of its own.

On a PC all three are environment variables.

An API token with scopes does not work on the site address. For one, set `JIRA_SITE_URL` to `https://api.atlassian.com/ex/jira/<cloud id>` and save the secret for `api.atlassian.com`; it needs the scopes `read:jira-work`, `write:jira-work` and `read:jira-user` (names to be confirmed with criterion 15). Tokens expire after at most a year; criterion 9 tells when.

## Slices
1. Settings, login and errors with `search` - tests: 1, 7, 8, 9, 10, 11, 12, 13
2. `get` with the ADF reader - tests: 2, 9, 10
3. `move` - tests: 5
4. ADF writer with `comment` - tests: 4, 6
5. `create` - tests: 3
6. Skill line and wiki - tests: 14
