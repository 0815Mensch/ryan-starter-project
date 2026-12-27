# Jira script

## Description
The coordinating session finds, moves and comments tickets many times a day. Through the Jira connector each of these costs a long tool definition and a long answer, or the start of a helper agent. `dotnet run tools/jira/Jira.cs -- <command>` does these three jobs through Jira's REST API and prints about one line per ticket.

## Scope
In: search, move to a status, comment. Jira Cloud.

Out: creating a ticket, reading or changing a description, other fields, reading comments, links between issues, attachments, Jira Server. The connector and the ticket-keeper agent stay for those. The ticket asked for five jobs. Create and read are left out: a description is nearly all of what they cost, no script makes it shorter, and handling it needs more code than a one-file program may have.

Assumptions:
- The site shows nothing without a login. On a site with public issues, criterion 6 does not hold for them.
- A comment is plain text with web addresses. Headings, lists and check boxes belong to descriptions, which the script does not write.
- A call of the script is not one of the three tracker calls after which handling-tickets sends a session to the ticket-keeper: it costs less than the agent.
- Each slice is a pull request of its own. Slices 2 to 4 need the script of the one before, so they are stacked. Each ticks its own criteria, and slice 4 finalizes this spec.

## Commands

| Command | Prints |
|---|---|
| `search <jql>` | one line per issue: key, status, summary |
| `move <key> <status>` | key, old and new status |
| `comment <key> <file>` | key, and that the comment was added |

## Acceptance criteria

### Commands
- [x] 1. Given a search that finds issues, then each is one line with key, status in square brackets and summary, in Jira's order. At most 50 are printed; when Jira has more, one more line says so. A search that finds nothing says so and exits with 0.
- [x] 2. Given `move` with the name of a status the issue can go to (upper or lower case does not matter), then the issue moves there, and one line gives key, old and new status. An issue already in that status is left alone, and the line says so (exit 0). Given any other name, then it prints the statuses the issue can go to, changes nothing and exits with 1.
- [ ] 3. Given `comment`, then the issue gets one comment with the file's text, read as UTF-8. Every line that is not only white space is a paragraph of its own. An `http` or `https` address in it is a link. It ends before white space, `<`, `>` or `"`. A `.`, `,`, `;`, `:`, `!`, `?`, `'` or a closing bracket without its opening one in the address, standing at its end, is not part of it. Every other character of such a line arrives as written. One line says that the comment was added.

### Login and safety
- [x] 4. Given `JIRA_SITE_URL`, then every request goes below that address, a path in it included. If it is missing, or not `https` (`http` only for this computer), the script says so, sends nothing and exits with 2. A redirect is not followed: it is an error as in criterion 9.
- [x] 5. Given `JIRA_EMAIL` and `JIRA_API_TOKEN`, then every request logs in with them. Given neither, then no login is sent, so that the network of a cloud session can add it. Given only one, then the script says which is missing, sends nothing and exits with 2.
- [ ] 6. Given a login that Jira refuses, or a request that reaches Jira without one, then every command says that the login is missing or refused, and exits with 1. It never gives another reason instead, such as that nothing was found or that the issue does not exist.
- [x] 7. The token and the login are never printed. Control characters in text from Jira are not printed.

### Problems
- [ ] 8. Given wrong usage (unknown command, missing or extra argument, a key that is not like `ABC-12`, a file that cannot be read or holds only white space), then it prints one line with the reason, sends nothing and exits with 2.
- [x] 9. Given an answer from Jira that is an error or cannot be understood, or no answer within 30 seconds, then it prints one line with the reason, with Jira's own message where it has one, and exits with 1. Success exits with 0.
- [x] 10. Given a host that the network of a cloud session does not allow, so that its proxy answers the connection with 403, then the one line names the host and says to save a network secret for it, and the exit code is 1. Any other failure of a proxy is a problem as in criterion 9.

### Use
- [ ] 11. The handling-tickets skill says: where `JIRA_SITE_URL` is set, a session searches, moves and comments with the script, several commands in one shell call, and these do not count as tracker calls. No other skill or agent file says otherwise.
- [ ] 12. The wiki's setup page says how to set up the login. Cloud session: a network secret of type basic for the site's host, with the account's e-mail address and an API token, `JIRA_SITE_URL` as a variable of the environment, the other two variables unset. PC: all three variables in the user's environment. The token is typed only into the secret form or the PC's environment, never into a chat, a command or a file of the repository. The page names no site.
- [ ] 13. In a cloud session with the network secret saved, the three commands work against a real Jira site. The pull request gives, for each command, the size of its output and of the connector's answer for the same job.
- [ ] 14. On a PC with the three variables set, the three commands work against a real Jira site.

## Design

### Approaches

Measured through the connector in this project, in its shortest view (a token is about four characters):

- A search answer costs about 100 tokens an issue. A line of the script costs about 15.
- The connector's tool definitions for search, move and comment cost about 3,500 tokens, once in every session or agent that uses them.
- Reading one ticket costs its description and about 80 tokens. A script can save only the 80.
- The ticket-keeper agent, which gets every job of more than three tracker calls, costs tens of thousands of tokens a start (coordinating-subagents).

| Approach | Saves | Costs |
|---|---|---|
| 1. Rules only: keep the connector, ask it for fewer fields | Part of the search answer | Nothing to build. Definitions, echoed comments and agent starts stay |
| 2. Five jobs with descriptions in Markdown, the earlier draft | As 3, and on create the HTML tags, about a third of a description | Converters from Markdown to Jira's format and back: about 450 lines, so a project of several files instead of a one-file program |
| 3. Three jobs without formatted text, in one file | Most of every search, move and comment, their three definitions, and the agent start for a round of moves | About 250 lines and their tests. An API token in the environment |

Approach 3 is chosen:

- A description is nearly all of what create and read cost, and no script makes it shorter. Search, move and comment are the jobs a ticket gets most often, and their answers are nearly all overhead.
- Scripts here are one-file programs, and the build allows 300 code lines a file. The three jobs fit with room to spare. Reading a description would fill the file to the limit, and writing one goes far beyond it.
- Create and describe can get a script of their own later, if the sizes of criterion 13 show that it pays.

### The script

One file, `tools/jira/Jira.cs`, a .NET 10 one-file program like its neighbours under `tools/`, with its own `packages.lock.json`. It uses `HttpClient` and `System.Text.Json` from .NET: no new dependency. REST version 3:

| Command | Requests |
|---|---|
| search | `GET /rest/api/3/search/jql` with `jql`, `maxResults=50`, `fields=summary,status`. There are more if the answer has `nextPageToken` |
| move | `GET /rest/api/3/issue/{key}?fields=status&expand=transitions`, then `POST /rest/api/3/issue/{key}/transitions` with the first transition whose `to.name` is the wanted status |
| comment | `POST /rest/api/3/issue/{key}/comment` |

- A key is a capital letter, then capital letters, digits or `_`, then `-` and digits. Nothing else is put into a path.
- Version 3 takes a comment as Atlassian Document Format: one `paragraph` per line, its text as `text` elements, an address as a `text` element with a `link` mark.
- Without a login Jira does not answer 401 everywhere: a search finds nothing, and an issue is "not found". So after a search that finds nothing, and after any answer from 400 to 499, the script asks `GET /rest/api/3/myself`. A 401, there or on the first request, is a login problem (criterion 6). Otherwise the first answer is reported.
- Exit codes: 0 done, 1 Jira or the network said no, 2 wrong usage or settings.
- Tests run the program against a mock Jira on this computer, and for criterion 10 against a mock proxy that answers `CONNECT` with 403. A real refusal is looked at once in a cloud session, before the secret is saved.

### Login

The token is typed only into the secret form of a cloud environment or into the PC's own environment: never into a chat, a command or a file of the repository. The site's address is not in the repository either: it comes from `JIRA_SITE_URL`.

Cloud session, once per environment:

1. The session asks for a network secret with `request_credential`: host `<site>.atlassian.net`, type `basic`. The user types the account's e-mail address as user name and an API token as password into the form.
2. The network then allows the host and adds the login to every request to it. The session never sees the token. Every session of that environment can use it, other people's too if the environment is shared.
3. `JIRA_SITE_URL` is an ordinary variable of the environment. It reaches a session at its next start; until then it is put in front of the command. `JIRA_EMAIL` and `JIRA_API_TOKEN` stay unset there.

PC: all three are variables of the user's environment.

A token with scopes is safer than one with all rights of the account: it needs `read:jira-work`, `write:jira-work` and `read:jira-user`. Such a token does not work on the site's address: `JIRA_SITE_URL` is then `https://api.atlassian.com/ex/jira/<cloud id>`, and the secret is saved for `api.atlassian.com`. This is tried with criterion 13 before the wiki recommends it.

## Slices
1. Settings, login and problems with `search` - tests: 1, 4, 5, 6, 7, 8, 9, 10
2. `move` - tests: 2, 6
3. `comment` - tests: 3
4. Skill and wiki - tests: 11, 12
5. Real site, and the sizes in the pull request - tests: 13, 14
