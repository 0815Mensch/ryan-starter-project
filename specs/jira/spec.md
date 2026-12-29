# Jira script

## Description
A session finds, moves, comments and assigns tickets many times a day. `dotnet run tools/jira/Jira.cs -- <command>` does these four jobs through the REST API of Jira Cloud and prints about one line per ticket, far less than a tracker tool answers.

| Command | Does | Prints |
|---|---|---|
| `search <jql>` | finds issues | one line per issue: key, status, summary |
| `move <key> <status>` | moves an issue to a status | key, old and new status |
| `comment <key> <file>` | adds a plain text comment | key, and that the comment was added |
| `assign <key> <person>` | assigns the issue to a person, by display name or account id | key and the person's display name |

Creating a ticket, reading or changing a description, other fields, reading comments, links and attachments stay with the tracker's own tools: a description is nearly all of what they cost, and no script makes it shorter. The script is for a site that shows nothing without a login.

The script is for cloud sessions only. Its login belongs in a network secret, which no session sees. On a PC the token would sit in an environment variable that every program running as the user can read, a Claude Code session included. On a PC, a session uses the tracker's own connector, and `JIRA_SITE_URL` stays unset.

## Acceptance criteria

### Commands
- [x] 1. Given a search that finds issues, then each is one line with key, status in square brackets and summary, in Jira's order. At most 50 are printed; when Jira has more, one more line says so. A search that finds nothing says so and exits with 0.
- [x] 2. Given `move` with the name of a status the issue can go to (upper or lower case does not matter), then the issue moves there, and one line gives key, old and new status. An issue already in that status is left alone, and the line says so (exit 0). Given any other name, then it prints the statuses the issue can go to, changes nothing and exits with 1.
- [x] 3. Given `comment`, then the issue gets one comment with the file's text, read as UTF-8. Every line that is not only white space is a paragraph of its own. An `http` or `https` address in it is a link. It ends before white space, `<`, `>` or `"`. A `.`, `,`, `;`, `:`, `!`, `?`, `'` or a closing bracket without its opening one in the address, standing at its end, is not part of it. Every other character of such a line arrives as written. One line says that the comment was added.
- [x] 14. Given `assign` with a key and a person, then the script asks Jira once for the users who can be assigned to the issue: `user/assignable/search` with the issue key, the person as `query` and `maxResults=1000`. A user matches when the display name equals the person, upper or lower case not mattering. If none does, the script asks again with the person as `accountId`, and the user matches when the account id equals the person exactly. An error answer to that request is shown as in criterion 9, not as no match. Given exactly one match, the issue is assigned to that user with one `PUT` of the account id to the issue's assignee, and one line gives key and display name (`ABC-12 assigned to Lena Stove.`), exit 0. Given no match (Jira answers with no user to both requests), the login is checked as in criterion 6 first; then one line names the person and says why, changes nothing and exits with 1. Given more than one match, the one line names the person and gives the account ids of those users to choose from, changes nothing and exits with 1. Given an answer of 1000 users, that is refused before any matching: the one line says there are too many to decide and to give the account id instead, changes nothing and exits with 1. Jira may leave out a matching user from its answer, and the script cannot see that: the pull request says so. An empty or white-space person shows the usage line, which names `assign`, and exits with 2; other wrong usage is as in criterion 8.

### Login and safety
- [x] 4. Given `JIRA_SITE_URL`, then every request goes below that address, a path in it included. If it is missing, or not `https` (`http` only for this computer), the script says so, sends nothing and exits with 2. A redirect is not followed: it is an error as in criterion 9.
- [x] 5. Given `JIRA_EMAIL` and `JIRA_API_TOKEN`, then every request logs in with them. Given neither, then no login is sent, so that the network of a cloud session can add it. Given only one, then the script says which is missing, sends nothing and exits with 2.
- [x] 6. Given a login that Jira refuses, or a request that reaches Jira without one, then every command says that the login is missing or refused, and exits with 1. It never gives another reason instead, such as that nothing was found or that the issue does not exist.
- [x] 7. The token and the login are never printed. Control characters in text from Jira are not printed.

### Problems
- [x] 8. Given wrong usage (unknown command, missing or extra argument, a key that is not like `ABC-12`, a file that cannot be read or holds only white space), then it prints one line with the reason, sends nothing and exits with 2.
- [x] 9. Given an answer from Jira that is an error or cannot be understood, or no answer within 30 seconds, then it prints one line with the reason, with Jira's own message where it has one, and exits with 1. Success exits with 0.
- [x] 10. Given a host that the network of a cloud session does not allow, so that its proxy answers the connection with 403, then the one line names the host and says to save a network secret for it, and the exit code is 1. Any other failure of a proxy is a problem as in criterion 9.
- [x] 15. Given `JIRA_SECONDS_TO_ANSWER` set to a whole number from 1 to 3600, then criterion 9 waits that many seconds instead of 30. Unset or empty means 30: a test compiles the script's own code that gives the wait its seconds, and asks it for them, unset and empty, without waiting. Any other text is wrong usage as in criterion 8. The setting is there for the tests; a session does not set it.

### Use
- [x] 11. The handling-tickets skill says: in a cloud session, where `JIRA_SITE_URL` is set and the project's tracker is Jira (the owner's decision: the script is only for such projects), a session searches, moves, comments and assigns with the script, several commands in one shell call, and these do not count as tracker calls. On a PC, it says to use the tracker's own tools instead, and why. No other skill or agent file says otherwise.
- [x] 12. The wiki's setup page says how to set up the login for a cloud session only, and says why not on a PC. Cloud session: a network secret of type basic for the site's host, with the account's e-mail address and an API token, `JIRA_SITE_URL` as a variable of the environment, the other two variables unset. The token is typed only into the secret form, never into a chat, a command or a file of the repository. The page names no site.
- [ ] 13. In a cloud session with the network secret saved, the four commands work against a real Jira site. The pull request gives, for each command, the size of its output and of the connector's answer for the same job.
