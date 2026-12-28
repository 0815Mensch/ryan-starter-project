# pr-status

## Description
A session spends many calls to learn the state of the open pull requests. `(cd tools/pr-status && dotnet run PrStatus.cs)`, run in the root of a clone, prints it for the repository of `origin`, one line each. Pull request numbers after `--` print only those. It reads with `gh api` and changes nothing.

## Acceptance criteria

### The line
- [x] 1. Given open pull requests, then one line each: number, "draft" if it is one, mergeable (yes, no, unknown), checks on the last commit (passed, failed, running, none), review (yes, old, no), proof (yes, old, no), title.

### Named pull requests
- [x] 10. Given pull request numbers as arguments, then only those open pull requests, drafts included, get a line, in the order of the list and each once however often it is named. Nothing but the list is read about the others. Without numbers every one is printed, as before.
- [x] 11. Given a number that is no open pull request (closed or unknown), then the output is one line saying so for each such number, followed by the lines of the other named ones, and it exits with 1. With no named one open, also when no pull request is open at all, those first lines are the whole output. A failed read still gives only the line of criterion 5.
- [x] 12. Given an argument that is no positive whole number, then one line names every such argument, nothing is read and it exits with 1.

### Speed
- [x] 9. Given several open pull requests, then up to 8 are read at the same time. The lines, their order and the line for a failure are those of reading one after the other.

### Review and proof
- [x] 2. They are read from the pull request's conversation comments. A proof comment contains "Proof of testing". A review comment contains the word "review" and a table whose first column is headed "Criterion", "#" or "number". One comment can be both. Each is "yes" when such a comment names the last commit (its first 7 characters), "old" when there is one but none names it, else "no". Upper or lower case does not matter.
- [x] 3. Only comments by the owner, a member or a collaborator count: anyone can comment on a public repository.

### Title, problems and use
- [x] 4. A title is printed without control characters and cut at 80 characters.
- [x] 5. With no open pull request and no numbers it says so. When `gh` or `git` fails, it prints one line with the reason and exits with 1.
- [x] 6. The reviewing-work skill says to use it, and that after a clean fix pass the review table comment is posted again, naming the new commit.

### Code shared by the tools
- [x] 7. Finding the repository of `origin`, reading all pages of a GitHub list (with the page size and the length of a short commit), starting a program and reading its output, reading a pull request's trusted comments (its review and Proof of testing comments and the commit they name, as in criteria 2 and 3), and taking pull request numbers as arguments (as in criteria 10 to 12) each exist once, in `tools/shared`. Both `pr-status` and `check-open-prs` use them, and the tests start programs with the same code. Both tools start from their folders and print and exit as before; the other tools under `tools/` build as before. `wait-job` keeps its own program start and output reading, as it writes the output to a log while the program runs.
- [x] 8. Given a change in `tools/shared`, when a tool that uses it does not carry the new hash, then a test fails and names the line to write.
