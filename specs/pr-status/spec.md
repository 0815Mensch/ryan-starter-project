# pr-status

## Description
A session spends many calls to learn the state of the open pull requests. `dotnet run tools/pr-status/PrStatus.cs`, run inside a clone, prints it for the repository of `origin`, one line each. It reads with `gh api` and changes nothing.

## Acceptance criteria

### The line
- [x] 1. Given open pull requests, then one line each: number, "draft" if it is one, mergeable (yes, no, unknown), checks on the last commit (passed, failed, running, none), review (yes, old, no), proof (yes, old, no), title.

### Review and proof
- [x] 2. They are read from the pull request's conversation comments. A proof comment contains "Proof of testing". A review comment contains the word "review" and a table whose first column is headed "Criterion", "#" or "number". One comment can be both. Each is "yes" when such a comment names the last commit (its first 7 characters), "old" when there is one but none names it, else "no". Upper or lower case does not matter.
- [x] 3. Only comments by the owner, a member or a collaborator count: anyone can comment on a public repository.

### Title, problems and use
- [x] 4. A title is printed without control characters and cut at 80 characters.
- [x] 5. With no open pull request it says so. When `gh` or `git` fails, it prints one line with the reason and exits with 1.
- [x] 6. The reviewing-work skill says to use it, and that after a clean fix pass the review table comment is posted again, naming the new commit.
