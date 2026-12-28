# pr-status

## Description
A session spends many calls to learn the state of the open pull requests. `(cd tools/pr-status && dotnet run PrStatus.cs)`, run in the root of a clone, prints it for the repository of `origin`, one line each. Pull request numbers after `--` print only those. It reads with `gh api` and changes nothing.

## Acceptance criteria

### The line
- [x] 1. Given open pull requests, then one line each: number, "draft" if it is one, mergeable (yes, no, unknown), checks on the last commit (passed, failed, running, none), review (yes, old, no), proof (yes, old, no), title.

### Named pull requests
- [ ] 10. Given pull request numbers as arguments, then only those open pull requests, drafts included, get a line, in the order of the list and each once however often it is named. Nothing but the list is read about the others. Without numbers every one is printed, as before.
- [ ] 11. Given a number that is no open pull request (closed or unknown), then the output is one line saying so for each such number, followed by the lines of the other named ones, and it exits with 1. With no named one open, also when no pull request is open at all, those first lines are the whole output. A failed read still gives only the line of criterion 5.
- [ ] 12. Given an argument that is no positive whole number, then one line names every such argument, nothing is read and it exits with 1.

### Speed
- [x] 9. Given several open pull requests, then up to 8 are read at the same time. The lines, their order and the line for a failure are those of reading one after the other.

### Review and proof
- [x] 2. They are read from the pull request's conversation comments. A proof comment contains "Proof of testing". A review comment contains the word "review" and a table whose first column is headed "Criterion", "#" or "number". One comment can be both. Each is "yes" when such a comment names the last commit (its first 7 characters), "old" when there is one but none names it, else "no". Upper or lower case does not matter.
- [x] 3. Only comments by the owner, a member or a collaborator count: anyone can comment on a public repository.

### Title, problems and use
- [x] 4. A title is printed without control characters and cut at 80 characters.
- [ ] 5. With no open pull request and no numbers it says so. When `gh` or `git` fails, it prints one line with the reason and exits with 1.
- [x] 6. The reviewing-work skill says to use it, and that after a clean fix pass the review table comment is posted again, naming the new commit.

### Code shared by the tools
- [ ] 7. Finding the repository of `origin`, reading all pages of a GitHub list (with the page size and the length of a short commit), starting a program and reading its output, and reading a pull request's trusted comments (its review and Proof of testing comments and the commit they name, as in criteria 2 and 3), and taking pull request numbers as arguments (as in criteria 10 to 12) each exist once, in `tools/shared`. Both `pr-status` and `check-open-prs` use them, and the tests start programs with the same code. Both tools start from their folders and print and exit as before; the other tools under `tools/` build as before. `wait-job` keeps its own program start and output reading, as it writes the output to a log while the program runs.
- [x] 8. Given a change in `tools/shared`, when a tool that uses it does not carry the new hash, then a test fails and names the line to write.

## Design
- `tools/shared/PullRequestNumbers.cs`, used by both tools:
  - `int Run(string[] arguments, Func<List<int>, int> report)`: with an argument that is no positive whole number it prints `Not a pull request number: <them, comma separated>` and returns 1; else it returns what `report` returns for the numbers, each once.
  - `PullRequestChoice<T> Choose<T>(List<T> listed, List<int> numbers, Func<T, int> readNumber)`: `Chosen` is all of `listed` without numbers, else the named ones in the order of `listed`; `Missing` is the numbers not in it.
- Each tool chooses before it reads anything about a single pull request, from the list it would print without numbers: pr-status from all open ones, check-open-prs from the ready ones. Its own line for a missing number comes before the others: `#<n> is not an open pull request: not listed`, or in check-open-prs `#<n> is not an open ready pull request: not checked`.
- pr-status says `No open pull request in <repository>.` only without numbers.

## Slices
1. Both tools take pull request numbers - tests: criteria 7 and 10 to 12
